# File IO: reading and writing levels and settings

`FileLoaderService` (every read and write of a document), `WriteDurability`, `LevelLoaderService` (a level
as a model) and `LevelBackupService` (`Docs/Issues/AUTOSAVE_HISTORY.md` owns backups). The measured load
numbers and the withdrawn read observer are in `Docs/Issues/LOADING_HISTORY.md` (sections 6, 7, 9).

## SDK boundary and planned backend use

The SDK's storage services work against `IContentStore`: directory, memory and archive-backed data
share the same API. New pure services use BCL `Task`/`ValueTask`; Unity-only conveniences belong above
the core in `UnityExtensions`. `UnityIntegration` is a dual-build shim included by the standalone
project, not a place to hide an unconditional engine dependency. The enforced build contract lives
in `Assets/Plugins/BH.SDK/Docs/STANDALONE_BUILD.md` and the storage/archive design in
`Assets/Plugins/BH.SDK/Docs/ARCHIVE.md`.

The 2026-08-24 plan to use this DLL on a backend with a database and tar.gz-only level submission
was a future consumer requirement, not an implemented game backend or a restriction on every current
client import. Do not infer that such a backend shipped from the existence of these abstractions or
from the separate BH.MCP server. Current archive choices and their later revisions are recorded in
`Docs/Issues/ARCHIVE_HISTORY.md`.

## Inspecting a level without switching the live editor

For a `level.blob`, use a scratch .NET console following the SDK's `Samples~/ConsoleSmoke` project:
reference the standalone SDK and its declared dependencies, deserialize with
`SerializationService.DeserializeEnvelope<Level>(bytes, SerializationType.Blob)`, then serialize
the envelope as JSON for inspection. Use the repository's current dependency declarations rather
than copying an old session's versions or DLL path. This reads another level without navigating the
author away from the one they have open; it does not write or migrate their file.

## Serialization runs on the thread pool

Serializing a level is the longest piece of pure managed work in the app, so it runs on the thread pool
(POCO models only - no Unity API, no `NativeCollection`, unlike `LevelStateBuilder.AddLevel`). Validation
and prefab expansion follow the same rule; log lines are written after the hop back to the main thread,
where the Editor's stack capture and `BHLogger` formatting belong.

- **One static `SerializerGate` lock.** `SerializationService.GetDataSerializer` caches one
  `IDataSerializer` per `SerializationType`, each over one shared `JsonSerializer`, which is not
  thread-safe; several callers run concurrently (the four library services fetch in batches,
  `RegistryManager` loads with `WhenAll`).
- **A plain `lock` inside the pool delegate, never a `SemaphoreSlim` held across an `await`.** A cancelled
  caller or a killed test run never reaches its `Release`, and a STATIC semaphore left taken deadlocks
  every serialization until the domain reloads. A `lock` is entered and left inside one synchronous
  delegate, so nothing strands; a contended call parks a pool thread, which is fine for rare contention.
- The serializer is resolved on the CALLING thread, never in the delegate: resolving writes the cache.
- A `SerializationReport` collector is opened inside the delegate, not by the caller: an ambient value
  set before an `await` does not come back when the continuation restores context. Null report = nobody
  asked, which is every ordinary read.
- A multi-megabyte `level.json` over `UnityWebRequest` (a shipped level) needs the player's fetch
  timeout (`GeneralSettings`): `WebRequestUtils` defaults to 3 s and a truncated read comes back as null,
  i.e. a level that is not there.
- `LoadEnvelopeUri` reads where there is no directory (Android StreamingAssets entries are zip
  entries: `File.Exists` is false, `Directory.GetFiles` throws). The FORMAT IS AN INPUT there (`index.json`
  states it), so no two-round-trip extension probe. There is no protected twin: a builtin level may not
  be encrypted and the baker refuses one that is.

## One write primitive

Every save goes through `WriteAtomic`; two guarantees side by side is how the weaker one gets picked for
something new.

- **Atomic against a process that dies.** Bytes land under `<name>.<8 hex>.tmp` and the rename either
  happened or not. The random tag makes a second writer harmless: the loser's bytes are overwritten whole
  (last-writer-wins, never a mixture). One slot per document is the CALLER's contract
  (`BusyGateService` for level paths).
- **Durable against power loss only when asked** (`WriteDurability`): the rename only reorders
  metadata, so the new name can point at bytes the drive never took. The choice is by how expensive the
  document is to lose, not by size. `Flushed`: a level, its metadata, every backup, the last statistics
  write of a session. `Buffered`: `settings.json` (rewritten on every slider drag) and the 30 s statistics
  tick. Even so, `settings.json` gets atomicity: a crash mid-write used to leave a truncated file that
  reads back as no settings.
- **An orphaned temporary is swept on read, never read back**: on its own nothing says whether it was
  finished. The one exception is below - a temporary with an aside under its tag. The sweep must not run
  while that document is being written (the one-writer contract again).
- **Commit has two tiers.** `File.Replace` is atomic and is what desktop takes; on Android app-private
  storage it is untested, and on FAT32 / a network path it can throw. The fallback runs only where
  Replace refused, logs it, and is three renames: the document to `<name>.<tag>.old` (the temporary's
  own tag), the temporary to the document, then the aside deleted. Not atomic, but RECOVERABLE: the
  aside exists only once the temporary is complete, so the next read (`RecoverInterruptedCommits`,
  before the sweep) finishes a commit cut between the renames - no document plus aside plus temporary
  promotes the temporary; no document plus aside alone puts the aside back; an aside beside a document
  is a finished commit's leftover and is deleted. A failed second rename puts the document back at
  once. Delete-then-move is not an alternative: its gap leaves only the temporary, which nothing
  marks as finished, so the sweep deletes the only copy. `File.Move(src, dst, overwrite)` (rename(2) / `MoveFileEx`) would be
  atomic but is .NET Core 3.0+; Unity compiles against .NET Standard 2.1 where it does not exist -
  revisit when the runtime moves.
- `SaveBlocking` exists ONLY for `Application.quitting` (an awaited write never resumes once the
  domain or process goes), and writes through a temporary like the rest.
- A debounced write is a promise the process may not live to keep (Android may kill a backgrounded app
  without another frame). The newest pending write is remembered; `FlushPendingBlocking` writes it on
  focus loss or quit (`PendingSaveFlushService`, Services.Root) and marks it, so the debounce that
  scheduled it skips its own write. `DebounceSave` uses one process-wide shared
  `CancellationTokenSource`, so overlapping debounced saves collapse into one write.
- **`SuppressGameSaves` is gated here** for settings, because every settings write converges on this
  method (the boot seed via `Save`, the seven screens via `DebounceSave`). Core cannot see
  `GameSavesService`, so that service pushes its answer DOWN into a flag
  (`FileLoaderService.GameSavesSuppressed`, which gates `settings.json` inside `Save`). Statistics
  flushes read the same flag; level operations go through other methods and are not gated.

## A newer file goes up unswallowed

Every funnel in `FileLoaderService` (`Load`, `LoadEnvelope`, `LoadEnvelopeUri`) turns an exception into
`default` EXCEPT `NewerGenerationException` (`catch ... when (e is not NewerGenerationException)`),
because a newer file is not a broken one and a `default` in its place is what the next save would write
over it. `LoadEnvelopeProtected` is the one that answers instead of throwing:
`ProtectedLoadResult.Newer`, with the exception kept in `ProtectedEnvelope.Refusal`.
`LevelLoaderService.LoadMetaInfo` turns a newer `metadata.json` into a STUB (`LevelMetaInfo.OfNewerFile`:
the LevelId from the folder name and nothing else, `NewerFile = true`), so the browser still lists the
folder; `LoadLevel` rethrows the refusal, since its callers (the game's load, a level copy) have no
result to branch on. What each screen then does is `Docs/Plans/RELEASE_1_0_0_PLAN_COMPLETED.md`,
Step 2b.

## One file per (directory, base name)

`DeleteOtherFormats` runs AFTER the write (a failed write must not take the only copy) and removes every
other format of the same base name. `PathUtils.FindDataFile` prefers `.json` unconditionally, so a stale
`level.json` next to a new `level.blob` would load forever. Every JSON mode shares `.json`, so switching
between them overwrites. **The encrypted twin is part of the rule**: removing a level's protection writes
`level.json` and would leave `level.json.gpg`, which the protected probe finds first and asks for a
passphrase the author just deleted. The sweep names FILES, so each format contributes two.
`LevelBackupService.DeleteOtherLevelFormats` applies the same rule one layer down. The sweep rides on the
pool thread, after the write; outside the lambda it would touch the disk mid-frame, four times per
autosave copy.

`SaveEnvelope` is what enforces it: after writing, it deletes the same base name under every *other*
`SerializationType`'s extension. Without that, converting a level to the binary format left `level.json`
beside `level.blob`, and every edit after the conversion went to a file nothing ever read again. Every
surviving mode has an extension of its own, so a conversion always deletes (when two modes shared one -
`Json` and the retired `JsonPretty` - the same code overwrote instead).

- **Which format a save uses is still the caller's argument** - `LevelMetaInfo.LevelFormat`/`MetaFormat`
  (what the files on disk *are*, resolved by extension at load, carried over by
  `WithLevelFormat`/`WithMetaFormat`) for a level, and `GameEditorSettings.Serialization.LevelMode`/
  `Serialization.ResourcesMode` (the author's per-device preference) for a new level and a library
  export respectively.
- The clipboard has no such setting: it carries TEXT, so a blob has no form to take there and there is
  only one JSON.
- `Utils/SerializationModeUtils` is the display/index half every mode dropdown maps through - its
  `Choices` order IS the mapping, since UI Toolkit dropdowns here bind by `index`.

## Level documents

- Only a LEVEL document is encrypted; themes, effects, shapes and prefabs are shared library files
  that a protected one would hide from the library listing. Metadata, cover and media stay readable so a
  browser draws the card and asks for the passphrase on open.
- **The encrypted twin wins when both exist** (something outside put a stale plain file back: restored
  backup, hand-copied folder, unpacked export). Preferring the plain one would open a protected level
  without asking. A wrong passphrase is a RESULT, not an exception (it is a sentence shown to a player).
  The passphrase is a parameter - the session cache lives in `Services.Root`'s `LevelProtectionService`.
- Serializing and writing are two calls because one payload can reach two files (autosave: `backups/`
  and the level's folder). Encryption is NOT shareable: `EncryptPayload` binds plaintext to the name it is
  written under, so the same level and passphrase give different bytes in the two places.
- **A level is written without its prefab copies** (`Thin()`): materialized children are rebuilt from
  pfid + ids + mod on read (`PrefabVirtualizationUtils`, `PREFAB_VIRTUALIZATION_HISTORY.md`), worth
  62-82% of four corpus levels' bytes. The type test lives in `FileLoaderService` because every envelope
  write funnels through it (editor save, Save As, protection change, copy, `LevelBackupService`, which
  never touches the loader). `Thin()` shares every instance it does not replace and modifies nothing.
- `LevelMeta.MinGeneration` is stamped in `LevelLoaderService.SaveMetaInfo`, the one method that writes
  `metadata.json`, so a caller cannot forget the claim (a file claiming nothing reads as "no objection"
  to an older build).
- **No level cache and no side-car of any kind.** A fast FORMAT (`.blob`) cannot disagree with the file
  because it is the file; a hook-based cache did, and a broken parse once survived restarts through it.
  Anything that changes how a level is READ needs a test comparing the result against the same read
  WITHOUT the change. `LevelCacheService` (the host half of the SDK's level pool),
  `PathUtils.GetLevelCacheDirectoryInfo` and the SDK's `FileNames.CacheDirectory` are deleted, and no
  `cache/` directory is created at runtime (`Docs/Issues/MODEL_CODEGEN_HISTORY.md`,
  `LOADING_HISTORY.md` §10). **Do not bring it back to make something faster** - that is the format's
  job now.

## LevelLoaderService

- `LoadMetaInfo` takes a `LevelLocation`: a shipped level has no folder. The logo is optional so a browser
  draws text before art (one image DECODE per level is the larger half of a scan); `LoadLogo` fills covers
  in after. The logo loads under the same `TextureLoadPlan` as other images, with the live
  `TexturesGraphicsSettings`. Protection is one file probe during the scan, so a card shows a lock
  without reading the level; a level with no folder comes back unprotected, which the baker enforces.
- **A folder with one of its two documents is still listed.** A level document with no readable
  metadata (missing or damaged alike) becomes a stub, `LevelMetaInfo.OfMissingMeta`: `MetaMissing`,
  a placeholder `Meta` named after the folder whose `LevelId` is the folder's Guid name (else
  `LevelId.Null`, which records no statistics) - never `new LevelMeta()`'s fresh id, or every scan
  would mint another. A metadata-only folder is a normal entry marked `LevelMissing`; the menu shows
  it and refuses Play. Only `EditorService.RepairLevelAsync` may write a stub: `LoadLevelAsync` refuses
  one, since an ordinary save would put the placeholder over a damaged file. The repair reads the
  level BEFORE writing (a newer or wrong-passphrase level leaves nothing behind), moves a damaged
  metadata file to `metadata.<fmt>.bak` (`LevelMetaRepair`), moves a cached passphrase to a newly
  minted id, and restores a missing level file from its newest backup or writes an empty level.
  A folder with neither document is not a level, as before.
- `LoadLevel` takes `LevelMetaInfo`, not a directory (the replacement for an overload is the point: the
  play-path caller used to pass a null directory for shipped levels; the signature change made that a
  compile error). A directory-based load reached with no directory reports instead of throwing.
- Load order: read, expand prefab placements, validate. Expansion precedes validation so the validator
  sweeps what will PLAY; a finding means part of the level is missing (dangling pfid, placement without an
  id table, refused on depth), so it logs a warning, not into the substitution list.
- **Validation is for authors and the caller says so**: it is a second reflective pass over the graph
  (2.2 s of volcano's 19 s load, measured) whose only play-path consumer is twenty console lines nothing
  acts on. The editor is where a level is repaired, and an imported level reaches an author through it.
  Report, do not refuse and do not repair: refusing breaks libraries over a format tightening; repairing
  rewrites content the author never asked to touch. **The `LevelValidation` enum beside the service is
  where that is said**: `LoadLevel` defaults to `Skip` (the player's path), `LoadLevelProtected` to
  `Report` (the editor's). On volcano it is ~850 ms of a ~3 s open. Anything claiming validation runs
  on every level read predates that enum.
- One `SerializationReport`, cleared per load: reads and writes of one level are never concurrent. A file
  from a newer build opens with pieces missing (defaults, inert stand-ins) that look exactly like authored
  data, so degradation is reported (`FORWARD_COMPATIBILITY_HISTORY.md`).
- Console logging is capped (`LogIssues`, `LogSubstitutions`): the Editor captures a stack trace per call,
  thousands of findings cost several hundred ms and bury the console. The cap is on the console only; the
  full list stays in `Validate`'s result and `LastSubstitutions`.

## LevelBackupService

The third of the family and the odd one out: it writes the editor's autosaves to
`backups/<level id>/backup_level_<timestamp>.<level's own format>`, **outside** the level's folder and
outside `levels/` entirely. A backup carries the level alone (no metadata, no resources), survives the
level being deleted, and is read back by nobody - restoring one is a copy plus a rename to `level.json`.
`Services.GameEditor`'s `AutosaveService` owns the policy (the timer, the dirty flag, the snapshot); this
owns the files. `Docs/Issues/AUTOSAVE_HISTORY.md` is the record.

- **A backup of a PROTECTED level is protected**, under that level's own passphrase, so it is
  `backup_level_<timestamp>.<format>.gpg` and `gpg -d` opens it. Through the plain path (until
  2026-09-02) an author who put a password on a level got exactly the content it was for accumulating in
  the clear beside it, on a timer.
- Restoring is still a byte copy, so an encrypted backup restores as `level.*.gpg` and a plain one as
  `level.*` - the level ends up protected or not according to the bytes, which is the only honest answer.
- Rotation is by COUNT (`GameEditorSettings.Savings.MaxAutosaveFiles`), applied after the write and
  best-effort, and it leans on the timestamp name sorting chronologically rather than on file times,
  which a copied folder loses.

## Paths and what a folder means

- **The player's statistics file is a sibling of `levels/` and `backups/`**, never inside a level folder:
  it describes the PLAYER, and a level folder is a portable document that gets zipped, shared and
  deleted. Progress that travelled with a level would arrive already won; progress kept inside one would
  die with it. It is named by the `LevelId`, like the folder and the backup: a title is edited,
  translated and duplicated, an id is not.
- **A level's documents are `level.*` and `metadata.*`, encrypted or not**, as opposed to the media they
  reference. Anything that copies a level's files leaves those two out: the documents are written from
  the MODEL at the destination (fresh id, new name, maybe another format), and copying the source's own
  would put the originals back.
- **"When was this level last edited" reads the level document**, not the folder (its timestamp moves
  when any file in it is touched, and on some filesystems not at all for a rewrite) and not
  `metadata.json` (also written by a rename and by `LevelDurationSyncService`, so it says "something
  changed"). A level with no folder behind it, one the game ships, answers `default`, which sorts last.
- **The encrypted probe is separate from `FindDataFile`** because only a LEVEL document may be encrypted;
  folding `.gpg` into it would offer eleven of twelve callers a state they can never be in. The INNER
  extension names the format (`level.json.gpg` is json, `level.blob.gpg` is blob), which is why the
  encrypted name keeps it. Which format wins when two exist is `SerializationTypeExtensions.ProbeOrder`'s
  answer alone: it used to be hand-written in three places, and a new format resolved to "no file" until
  all were found.

### Opening a folder in the OS file manager

`PathUtils.OpenFolder` goes through `Application.OpenURL` and **never `System.Diagnostics.Process`**. Two
versions used `Process` (`explorer.exe` with `UseShellExecute` on, then off) and both worked in the Editor
and failed in a shipped Windows build, whose own log read `Can't open folder ...: ApplicationName=
'C:/Windows/explorer.exe', CommandLine=..., Native error= Success`. A `Win32Exception` whose native error
is `Success` is Mono failing to map a CreateProcess failure at all, the shape `Process` has in an IL2CPP
player under the `NET_Standard_2_0` profile (the same profile that leaves `Microsoft.Win32.Registry`
unreachable); whether the shell is used or how the argument is quoted is downstream of that.

- **Windows takes the raw path and everyone else a `file://` URI.** Unity's Windows implementation hands
  the string to `ShellExecuteW(NULL, "open", ...)`, whose argument is a FILE, so a path with a space
  (every `persistentDataPath` here) needs no quoting. A `file://` URI would work only while nothing has
  taken the `file:` protocol over, and a browser opening the level folder is a failure nobody would
  attribute to this line. macOS passes the string to `NSURL URLWithString:`, which answers null for a bare
  POSIX path, so `Uri.AbsoluteUri` (which escapes correctly) is needed there.
- **It cannot throw**, since the folder is one the player could have reached themselves and a refused
  file manager must not surface as an unhandled exception from a UI callback. `Application.OpenURL`
  returns `void` and swallows a refusal, so the two checks in front of it are the only ones that speak.
- **`CanOpenFolder`** is Windows/Mac/Linux (+ Editor), the gate `FileSystemService.IsSupported` delegates
  to; it lives in `Core` so `Services.Shared` (`ErrorView`'s "Open Reports Folder") needs no upward reference.
