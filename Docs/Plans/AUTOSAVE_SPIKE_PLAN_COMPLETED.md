# Autosave: the frame it still freezes

**Status:** EXECUTED 2026-09-20. Item from
`Docs/Plans/FIXES_4_PLAN.md`, Hard bucket.

## Goal

One autosave costs ONE level snapshot on the main thread and ONE serialization on the pool, instead
of two of each — and the file-system tails it drags back onto the main thread stay on the pool.

## Context

`AutosaveService` already writes off the main thread, and the freeze the author still sees is not the
write. It is what the path does on either side of it:

1. `AutosaveService.Write` (`Assets/Code/Services/GameEditor/Services/AutosaveService.cs:141`) takes
   a full `Level.Copy()` on the main thread for the BACKUP.
2. `EditorService.SaveInternal` (`Assets/Code/Services/GameEditor/Services/EditorService.cs:529`),
   reached right after through `SaveQuietly`, refreshes the two hint sweeps and then takes a SECOND
   full `Level.Copy()` for the SAVE.
3. Both halves then serialize that level independently — the backup through
   `LevelBackupService.SaveBackup` → `FileLoaderService.SaveEnvelope[Protected]`, the save through
   `LevelLoaderService.SaveLevelProtected` → the same pair. Two walks, two full payload buffers, one
   after the other, for a model that did not change between them.
4. Every one of those writes resumes on the main thread and does file-system work there:
   `DeleteOtherFormats` (`FileLoaderService.cs:405` and `:520`) and `Prune`
   (`LevelBackupService.cs:85`).

Measured numbers, two sources, both in the repo already:

- Mono/Editor, from `EditorService.SaveInternal`'s own header (the author's measurement):
  snapshot 31 ms small / **124 ms large** (13.8 MB `level.json`), hint sweeps 11 + 23 ms, serialize
  2796 ms small / **9627 ms large** on the pool.
- .NET 8, headless over `TestLevels/BotCorpus` (this session, scratch bench over
  `Assets/Plugins/BulletHeroSDK/BH.SDK.csproj`; the ratio to Mono is ~4×):

  | level | level.json | objects | `Copy()` | alloc by `Copy()` | `GetPeakUsage` | `FontCharacterService.Apply` | serialize (json) |
  |---|---|---|---|---|---|---|---|
  | party | 0.7 MB | 822 | 5.0 ms | 4.6 MB | 0.1 ms | 0.1 ms | 23 ms |
  | maze | 0.9 MB | 914 | 7.0 ms | 5.6 MB | 0.1 ms | 0.1 ms | 28 ms |
  | quaternions | 2.1 MB | 1690 | 11.6 ms | 9.4 MB | 0.5 ms | 0.0 ms | 42 ms |
  | weathergirl | 1.8 MB | 1933 | 2.9 ms | 7.0 MB | 0.1 ms | 0.1 ms | 14 ms |
  | volcano | 12.6 MB | 12771 | 28.5 ms | 28.1 MB | 1.0 ms | 17.5 ms | 79 ms |

So one autosave of a large level currently costs ~280 ms of frozen main thread (124 + 34 + 124) and
~2 × 9.6 s of pool-side serialization allocating ~2 × the payload. Under Mono's stop-the-world
collector the second half is not free for the main thread either: the pool's allocation is what pays
for the collections that pause it, which is why the hitch is felt as a stutter through the whole
write rather than as one long frame.

**Already falsified, do not re-try:** keeping one retained snapshot for the session and refilling it
with `Pull` instead of allocating a `Copy`. `GameLevel.Pull` DOES merge `Objects` in place now
(`ModelUtils.PullDictionary`), so `EditorService`'s table saying it "re-copies `Objects` wholesale"
is stale — but measured, `Pull` still allocates 80–95 % of what `Copy` allocates (volcano: 22.5 MB
against 28.1 MB) because the nested collections under each object are copied wholesale, and it is not
faster (volcano 37 ms against 28 ms). The conclusion in that comment stands; only its reasoning has
to be corrected (step 6).

## Measured (before)

`Core.Tests.SaveCostTests`, Editor Mono, 2026-09-20, min of 3 passes per stage:

| level | level.json | objects | `Copy()` | heap kept | `GetPeakUsage` | `FontCharacters` | serialize | frozen window |
|---|---|---|---|---|---|---|---|---|
| party | 0.7 MB | 822 | 13 ms | 0.0 MB | 0 ms | 0 ms | 70 ms | **27 ms** |
| maze | 0.9 MB | 914 | 18 ms | 0.8 MB | 0 ms | 0 ms | 88 ms | **37 ms** |
| weathergirl | 1.8 MB | 1933 | 28 ms | 0.1 MB | 2 ms | 2 ms | 142 ms | **59 ms** |
| quaternions | 2.1 MB | 1690 | 31 ms | 1.0 MB | 1 ms | 0 ms | 191 ms | **62 ms** |
| volcano | 12.3 MB | 12771 | 121 ms | 12.1 MB | 8 ms | 16 ms | 931 ms | **265 ms** |

The frozen window is `2 × copy + peak + fonts`, i.e. what one autosave holds the main thread for
today. `copy` confirms the 124 ms in `SaveInternal`'s header on the same class of level (121 ms).
Serialization is an order of magnitude cheaper than that header's 9627 ms — that figure predates the
generated codecs — but it still runs TWICE per autosave and allocates the payload twice.

## Measured (after)

Same fixture, same machine, after the six steps. The per-STAGE numbers do not move - the work is the
same work - so what changed is how many of them an autosave runs:

| level | `Copy()` | frozen window, save | frozen window, autosave | serializations per autosave |
|---|---|---|---|---|
| party | 15 ms | 15 ms | 15 ms | 1 (was 2) |
| maze | 18 ms | 19 ms | 18 ms | 1 (was 2) |
| weathergirl | 22 ms | 24 ms | 22 ms | 1 (was 2) |
| quaternions | 30 ms | 30 ms | 30 ms | 1 (was 2) |
| volcano | 133 ms | 158 ms | **133 ms** (was 265) | 1 (was 2) |

So an autosave of the largest level holds the main thread for half as long and allocates the payload
once instead of twice - ~930 ms of pool time and ~12 MB of garbage per copy saved outright. A save
the author pressed is unchanged except that its two file-system tails no longer land mid-frame.

What did NOT change: the single remaining `Copy()`. See *Out of scope*.

### Deviations from the plan as written

- `SaveRequest` is a PUBLIC nested type of `EditorService`, not a private struct - the plan said both
  in the same sentence, and autosave has to hold one.
- `CaptureSave` is `TryCaptureSave(bool refreshHints, out SaveRequest)`: the original `SaveInternal`
  returned early when no level was open, and a capture has to be able to say so.
- The payload-taking level write is `LevelLoaderService.SaveLevelPayload` rather than a
  `SaveLevelProtected` overload - `byte[]` against `Level` is an ambiguous call from a `var`.
- Two documents carried claims this work falsified and were corrected:
  `Docs/Issues/LOADING_HISTORY.md` (the `Pull` bullet) and `Docs/Issues/AUTOSAVE_HISTORY.md` (a new
  section, which is where the measurements now live).

## Files

| File | Change |
|---|---|
| `Assets/Code/Services/GameEditor/Services/EditorService.cs` | split the frozen window off `SaveInternal` into a capture + a write half; expose both to autosave; correct the stale `Pull` note |
| `Assets/Code/Services/GameEditor/Services/AutosaveService.cs` | one snapshot for backup and save; hand the serialized payload to both |
| `Assets/Code/Core/Services/FileLoaderService.cs` | serialize-once / write-bytes API; `DeleteOtherFormats` onto the pool |
| `Assets/Code/Core/Services/LevelLoaderService.cs` | pass-through overloads taking a pre-serialized payload |
| `Assets/Code/Core/Services/LevelBackupService.cs` | `SaveBackup` overload taking a payload; `Prune` onto the pool |
| `Assets/Code/Core/Tests/SaveCostTests.cs` | **new** — the Mono-side measurement, before and after |

## Steps

### 1. Measure first, in Mono

Add `Assets/Code/Core/Tests/SaveCostTests.cs`, modelled on `Assets/Code/Core/Tests/CorpusLoadCostTests.cs`
in every structural respect (corpus resolution through `BH_BOT_CORPUS` or `TestLevels/BotCorpus`, an
absent corpus writes a line and passes, min-of-3 passes, asserts nothing but "something was
measured"). One `[Test]` reporting per corpus level, on the main Editor thread:

- `Level.Copy()`,
- `LevelCapacityUtils.GetPeakUsage(level, _ => false)`,
- `FontCharacterService.Apply(level.Hints, level.Game)`,
- `SerializationService.SerializeEnvelope(level, SerializationType.Json)`.

Attributes per `.claude/rules/tests.md`: `[Author(Metadata.Author.Vertoker)]`,
`[Category(Metadata.Category.Self)]`, `[Category(Metadata.Category.Extreme)]` — Extreme because it is
a measurement over a 12 MB corpus and must stay out of routine runs. No new assembly: `Core.Tests`
exists and already owns the sibling fixture.

Run it, and **record the printed table in this file under a `## Measured (before)` heading.** Every
step below is judged against those numbers, not against the .NET ones in the table above.

### 2. One snapshot for both halves

In `EditorService`, split `SaveInternal` at the line that already says
`// ---- End of the frozen window.`:

- a `private readonly struct SaveRequest` (or a private nested class) holding exactly what the tail
  reads today: `Level Snapshot`, `LevelMeta Meta`, `DirectoryInfo LevelDirectory`,
  `SerializationType LevelFormat`, `SerializationType MetaFormat`, `char[] Passphrase`;
- `public SaveRequest CaptureSave(bool refreshHints)` — everything above that line, main thread,
  nothing awaited, the hint sweeps behind the flag;
- `private async UniTask WriteCaptured(SaveRequest request, bool quiet, CancellationToken token)` —
  everything below it, unchanged;
- `SaveInternal` becomes `CaptureSave(refreshHints: true)` + `WriteCaptured(..., quiet)`, so every
  existing caller behaves exactly as before;
- `public async UniTask<bool> SaveCaptured(SaveRequest request, CancellationToken token)` — the busy
  slot plus `WriteCaptured(request, quiet: true)`, i.e. what `SaveQuietly` does, for a request the
  caller already holds. Keep `SaveQuietly` as `SaveCaptured(CaptureSave(true))` if anything else
  still calls it; delete it if autosave was its only caller.

`AutosaveService.Write` then captures ONCE (`CaptureSave(refreshHints: false)`, see step 4), backs up
`request.Snapshot`, and passes the same `request` to `SaveCaptured`. The second `Copy()` disappears.

The header comments in both files carry the old two-snapshot story and must be rewritten with it:
`AutosaveService`'s "The snapshot is taken the same way `EditorService.SaveInternal` takes one", and
`EditorService`'s "SAVING WRITES A SNAPSHOT" block. The invariant to state in the new text is the one
this step buys: **the backup and the level file now hold byte-identical content, because they are one
snapshot** — which is a stronger version of the recovery story the autosave header already tells, not
a weaker one.

### 3. Serialize once, write twice

The backup and the level file are the same model in the same format, so they are the same payload.

- `FileLoaderService`: extract the two existing methods into
  `public UniTask<byte[]> SerializeEnvelopeBytes<TValue>(TValue value, SerializationType format, CancellationToken token)`
  (the `[ModelGeneration]` lookup plus the existing private `SerializePayload`) and
  `public UniTask WriteEnvelopeBytes(DirectoryInfo directory, string baseFileName, byte[] payload, SerializationType format, char[] passphrase, CancellationToken token)`
  (the encryption, the atomic write and the sweep). `SaveEnvelope` and `SaveEnvelopeProtected` keep
  their signatures and become those two in sequence — no existing caller changes.
- `LevelLoaderService`: an overload of `SaveLevelProtected` taking `byte[] payload` instead of
  `Level level`.
- `LevelBackupService`: an overload of `SaveBackup` taking `byte[] payload` instead of `Level level`.
  Everything else there (`ResolveFreeBaseName`, the rotation, the returned `FileInfo`) is unchanged.
- `AutosaveService.WriteAsync`: serialize the snapshot once, then hand the same `byte[]` to the
  backup and to `SaveCaptured`.

**The encryption is NOT shared**, and the reason has to be stated where it happens: `EncryptPayload`
binds the payload to the file name it is written under, so a protected level and its backup produce
different ciphertext from the same plaintext. The passphrase stretching therefore still runs twice on
a protected level, exactly as today.

`WriteCaptured` needs the payload threaded through it for this: give the request an optional
pre-serialized payload, or add the `byte[]` as a parameter beside it. Either is fine; the rule is
that a `null` payload means "serialize the snapshot yourself", which is what every non-autosave
caller does.

### 4. The hint sweeps leave the autosave path

`CaptureSave(refreshHints: false)` skips `LevelCapacityUtils.GetPeakUsage` and
`FontCharacterService.Apply`. A manual save, a format change and level creation keep them — they all
go through `SaveInternal`.

State the trade in the comment: the hints an autosave writes are the ones the last explicit save
computed, so a level that is only ever autosaved carries hints one save behind. They are advisory
(`LevelHints`), they cost one reallocation and one unwarmed glyph at load time, and `gen_font_cache`
is the on-demand rebuild. This is the same call `LevelBackupService` already makes for the backup
half, and the header there already says so.

### 5. Keep the file-system tails off the main thread

Every `await` in these paths resumes on the main thread, so the work after it runs there:

- `FileLoaderService.cs:405` and `:520`: `DeleteOtherFormats` — move inside the existing
  `UniTask.RunOnThreadPool` that already wraps `WriteAtomic`, so the probe and the delete happen
  beside the write rather than after it.
- `LevelBackupService.cs:85`: `Prune` — wrap in its own `UniTask.RunOnThreadPool`. Leave `:168`
  (`BackUpCurrentLevelFile`, on the restore path) alone: a restore is a modal the author is watching,
  and it is not on the autosave path at all.

Nothing in either touches a Unity API, so both are pure `System.IO` on a pool thread. `BHLogger` is
already called from pool threads elsewhere in this file.

### 6. Correct the stale measurement note

In `EditorService`, the "A FRESH COPY PER SAVE" block claims `GameLevel.Pull` re-copies `Objects`
wholesale and that the choice becomes worth revisiting once it merges in place. It merges in place
already. Rewrite the block to say what was actually measured (the table in **Context** above): `Pull`
allocates 80–95 % of what `Copy` does because the collections UNDER each object are still copied
wholesale, and it is not faster — so a retained session-long buffer would hold a second full level
graph and buy nothing. Keep it short; the numbers belong here, not there.

## Verification

- `dotnet build "Assets/Plugins/BulletHeroSDK/BH.SDK.csproj"` — the SDK is untouched by this plan, so
  this is only a guard against an accidental edit crossing the line.
- Unity, EditMode, Pinpoint assemblies (`Docs/TESTING.md`): `Core.Tests`, `GameEditor.Tests`,
  `Services.GameEditor.Tests`, minus `5_extreme`. Report the real numbers.
- `Core.Tests.SaveCostTests` alone, explicitly (it is `5_extreme` and will not be in the run above).
  Add the result under a `## Measured (after)` heading here. The expected shape: `Copy` unchanged per
  call, but ONE call per autosave instead of two, and the hint sweeps gone from that path.
- By hand, and this is the half the suite cannot answer:
  1. open `TestLevels/BotCorpus/maze` (0.9 MB) in the in-game editor, with the Profiler recording the
     main thread;
  2. move one object, wait out `AutosaveRate`;
  3. the console shows exactly ONE `editor_level_autosaved` line, `backups/<level id>/` gains one
     file, and `level.json`'s modified time moves;
  4. in the Profiler, the autosave frame holds ONE `Level.Copy` and no `GetPeakUsage` /
     `FontCharacterService`;
  5. repeat on `TestLevels/BotCorpus/volcano` (12.6 MB) — this is the level the item is about;
  6. repeat on a PROTECTED level: the backup is written as `backup_level_*.json.gpg`, `level.json.gpg`
     is updated, and `gpg -d` opens both;
  7. `Ctrl+S` still logs `editor_level_saved`, still refreshes the hints (check `level.json`'s
     `hints` block changes after adding a text object and saving manually, and does NOT change after
     an autosave alone).

## Out of scope

- **Making the snapshot itself cheaper.** After this plan a large level still pays one ~124 ms copy
  per autosave. If step 1's "after" numbers say that single copy is still a visible freeze, **stop
  and report it** — the next design is a time-sliced snapshot (copy N objects per frame, restart when
  `OperationBuffer.BufferUpdated` fires, fall back to a blocking copy after K missed cycles), and it
  is a separate plan with its own correctness argument about edits landing mid-copy. Do not improvise
  it here.
- **The serializer's own cost** (9.6 s of Mono pool time on the largest level). Halving the number of
  walks is this plan; speeding one walk up is not.
- **The autosave policy** — the rate, the rotation depth, what marks the level dirty, the sound
  (that one is a separate Easy item in `FIXES_4_PLAN.md`). Nothing here changes when an autosave
  happens, only what it costs.
- **The busy gate's shape.** The backup still takes no slot and the save still does.
