# Release 1.0.0 — preparation

**Status:** COMPLETED 2026-09-23 - Steps 1-7 executed and verified; Step 7 on the author's explicit
go-ahead. The version bump itself is still the author's. See "Execution record" at the end.

**Goal.** Everything 1.0.0 needs except the version bump itself is in the tree:
- a file from a newer build is refused rather than degraded;
- the game can run without writing its own saves (SuppressGameSaves);
- the SDK is proven to build and work as a standalone DLL and to pack as a NuGet package;
- after a separate go-ahead from the author, every forward-facing document says the game is
  released.

## Context

**1.0.0 is the release everywhere.** On Steam it is an alpha, but still a release: players get files
on disk that later builds must open. Later majors (2, 3, 4) are ordinary large updates. The full
Steam release comes at one of them. On every other channel the game is an offline game for now.

**The release closes Rule 11** (`CLAUDE.md`, `.claude/rules/sdk-format.md`). Until 1.0.0 a format
change is made in place. After it, every model change is a generation bump plus a snapshot plus a
migrator. The model itself is ready: `Docs/Issues/LEVEL_MODEL_ANALYSIS.md`, the pre-release model
checklist, is closed in every section (2026-09-20).

**This plan is written for an executor who was not in the conversation that produced it.** Every
decision below was made by the author on 2026-09-23 and is recorded as made. Do not reopen one. If a
step turns out to be wrong against the code, stop and say so (`Docs/Plans/README.md`, the
`execute-plan` skill).

### NOT part of this plan

| Item | Why |
|---|---|
| **The version bump itself** (`gv`, `sv`, `bundleVersionCode`, closing `CHANGELOG.md`) | The author does it separately, at the very end, with the `version-bump` skill. Background for when it happens: `sv` goes to 1.0.0 together with `gv`, but **without an API-stability promise yet** — the SDK moves with the game. `mg` stays 1 |
| Licensing Stages 1–4, publish gate, age rating, ToS/EULA, DMCA contact, notices | Publishing belongs to the next (multiplayer/integration) update and the author's server. 1.0.0 distributes through Steam Workshop. The licensing fields already exist in the model, so UI added later is not a format change |
| Steam Workshop folder resolver | Client-side. An update fixes it |
| Re-baking builtin levels, re-saving `BotCorpus` | No model change happened, so they load as they are |
| Editor field for `LevelMeta.LevelVersion` | The field exists; not a format question. Nothing raises it today, neither the editor nor the SDK |
| `UI_PANEL_COST_PLAN.md`, `VALIDATION_GENERATOR_PLAN.md`, `MULTIPLAYER_PLAN.md`, `LICENSING_ENFORCEMENT_PLAN.md` | None of them touches the on-disk format |
| Pushing to nuget.org, git tags, commits | The author's (Rule 2) |

Already done in the conversation that wrote this plan, listed so nobody redoes it:
- `PREFAB_PLACEMENT_TOOLS_PLAN`, `CAMERA_FIXED_TARGET_PLAN` and `FIXES_5_PLAN` are renamed
  `_COMPLETED`.
- Both TODOs in `LevelTrackEffects.cs` (`IFloat` speed, `Inverse`) and their `TODO-TRIAGE.md`
  entries are gone. `LevelTrack.Speed` stays `float`; a negative speed already reverses.
- `GlyphWarmProbeTests.cs` is out of the index.

## Order

Step 1 → 2 → 3 → 4 → 5 → 6. **Step 7 needs the author's explicit go-ahead before it starts**; ask
when 1–6 are done and verified. Steps 2 and 3 share the startup path (`RootEntryPoint`): do 2 first.

---

## Step 1. Fix `Docs/VERSION-BUMP.md`'s nested-domain table, which is stale

The table says a nested domain (`LevelSettings`, `GameLevel`, `AudioLevel`, `LevelResources`,
`LevelHints`, the four `*Events`, and embedded `ThemeData`/`EffectData`/`CompositeShape`/`Prefab`) is
**refused** by the generated codec and needs "nested-migration work done first".

The code says otherwise. `ReadEnveloped`
(`Assets/Plugins/BulletHeroSDK/Serialization/Json/IJsonModel.cs:103`) migrates a nested generation
that resolves, through the snapshot's own generated codec (`ReadOtherGeneration`, ~:171-191).
`VERSIONING.md` says the same ("A snapshot carries `[GenerateModel]` now, which is what made the
nested half possible"). Every nested domain carries its own `[ModelGeneration]` and its own `g`.

- **First, confirm it with tests.** Run `BH.SDK.Tests.EnvelopeShapeTests`,
  `VersionedTypeRegistryTests` and `BlobCodecTests`, and check that the `Versions/V0` scaffold
  (`LevelSettingsV0`, `GameLevelV0`, ...) exercises a NESTED migration end to end in JSON **and** in
  blob. If either half is uncovered, stop and report instead of writing the sentence.
- Then replace the Root/Nested table and the paragraph under it: both migrate. The only difference is
  which reader does it (`VersionedEnvelopeConverter` for a root, `ReadEnveloped` or the blob root for
  a nested one).

## Step 2. A newer file is REFUSED — one rule replaces forward compatibility

From 1.0.0 on:

1. **Every model change is a bump.** That covers a shape change, an added member (at the end or
   not) and a new enum variant (`ObjectType`, `FloatType`, `VectorType`, a licence form). No case is
   free.
2. **Generations come from ONE global counter.** A bump takes `ModelGenerations.Current + 1` for the
   domain that moves, never "the next free number for that domain". This keeps the single `mg` in the
   Settings version line meaningful. It also makes `LevelMeta.MinGeneration` vs
   `LevelGenerations.Required()` an exact test. With per-domain numbering, a file whose domain B moved
   to 2 would pass that check against a build whose domain A is already at 2, and fail only on read.
3. **A file carrying a generation HIGHER than this build's latest for that domain is not read.** No
   degrading, no skipped root, no defaults. The load is refused, and the player is told to update.

An OLDER generation still migrates. A gap in the ladder (older, with no snapshot) keeps today's
degrade-and-report; it cannot arise under rule 1 and is left alone.

The two `.blob` rules in `VERSIONING.md` and `sdk-format.md` go away:
- "a variant bumps" is now part of rule 1;
- "append-only" protected an older build reading a newer file, and that read no longer happens.
  Declaring a new member last stays as hygiene only, because it keeps a snapshot a prefix of the live
  class.

### 2a. SDK — `NewerGenerationException`

The SDK is a future server DLL: BCL only, no `UnityEngine` (`.claude/rules/sdk-format.md`).

- New `Versions/NewerGenerationException.cs`: `public sealed class NewerGenerationException :
  Exception` with `Domain` (string), `FileGeneration` (int) and `BuildGeneration` (int), and a
  message naming all three.
- One helper, `VersionedTypeRegistry.ThrowIfNewer(string domain, int generation)`. It compares
  against `GetLatestAttribute(domain).Generation` and throws when the file's generation is higher.
- Call it at every read site that sees a generation, BEFORE any fallback:
  - `Serialization/Converters/VersionedEnvelopeConverter.cs`, in `ReadPayload` before `Resolve`
    (~:184);
  - `Serialization/Json/IJsonModel.cs`, in `ReadEnveloped` at the `generation != expectedGeneration`
    branch (~:130);
  - `Serialization/Blob/BlobEnvelopes.cs`, the first line of `OtherGeneration` (~:71);
  - `Serializers/BaseNewtonsoftDataSerializer.cs`, in `ReadGeneration` (~:86-110), for the top level.
- `BlobDataSerializer.DeserializeEnvelope` (~:65-88) returns the BUILD's generation, not the file's.
  The root read inside it throws first, so it needs no change, but nothing may rely on its return
  value for this.
- `VersionedTypeRegistry.Resolve` (~:103-118) keeps its fallback only for an unknown OLDER
  generation.
- `LevelArchiveGenerator` (~:98/163/188) must let the exception out unwrapped, not fold it into an
  `InteropReport`.
- **Delete** `BlobCodecTests.AFutureBuildAppendedMembers_AreSkippedToTheDeclaredEnd` and the
  `ShortContent` branch in `BlobEnvelopes.Finish`. Also delete `SubstitutionKind.ShortContent` if
  nothing else reports it. After that, content shorter than its declared length is damage, the same
  as content that is longer.
- Tests that pin today's degrade-on-newer become refusal tests, keeping their fixture
  (`MockData.FabricatedGeneration = Current + 1000`):
  - `JsonParityTests.AnUnknownGeneration_DegradesTheSameWayThroughBothStacks` → both stacks throw
    with the same `Domain`/`FileGeneration`;
  - `EnvelopeShapeTests.ANestedDomainAtAnUnknownGeneration_DegradesAndIsReported` → a newer nested
    domain throws;
  - `BlobCodecTests.ARootFromTheFuture_IsSkippedAndItsSiblingsSurvive` → throws;
  - `VersionedTypeRegistryTests.Resolve_FallsBackToTodaysShapeAndSaysSo` → kept for an OLDER unknown
    generation, plus new `ThrowIfNewer` cases.

  Rename them to say what they now check. Every new test carries the three attributes
  (`.claude/rules/tests.md`).
- `dotnet test Tests/BH.SDK.Tests.csproj` runs the SDK suite with no Unity.

### 2b. Client — who catches it and what each path does

**`FileLoaderService` must stop swallowing it.** Every funnel turns any exception into
`default`/`Damaged` today:
- `Load<T>` ~:78
- `LoadEnvelope` ~:310
- `LoadEnvelopeUri` ~:355
- `LoadEnvelopeProtected` ~:475
- `DeserializePayload` ~:610

Let `NewerGenerationException` through with `catch (Exception e) when (e is not
NewerGenerationException)`. `LoadEnvelopeProtected` maps it to a new `ProtectedLoadResult.Newer = 6`
(`Core/Models/ProtectedEnvelope.cs`) instead.

| Path | Today | After |
|---|---|---|
| Level browser scan (`LevelLoaderService` ~:111/117 via `LevelsCache.cs` ~:108) | a newer `metadata.json` is silently not listed | **listed, with no data from it**: the card shows only the LevelId (the folder name; folders are named by `PathUtils.GetLevelDirectoryInfo(levelId)`) and a line saying the level is from a newer version of the game. `NewerThanThisBuild` is true for it. Clicking it opens `UpdateRequiredView` (2c) with the level-specific explanation. There is nothing else to do with it |
| Level browser, metadata readable but `min_generation` newer | "Newer version" label only (`LevelBrowserView.cs` ~:384) | the same card as the row above: LevelId plus the line, and a click opens the modal |
| Menu → Play (`Services/Menu/Views/LevelView.cs` ~:430) | goes straight to `Load("Game")` | if `info.NewerThanThisBuild`: modal, stay in the menu |
| Game load (`GameEntryPoint.cs` ~:81 → `LevelLoaderService.LoadLevel` ~:180) | a newer level loads degraded or empty; no null check before `SetLevel` ~:85 | backstop: catch → back to the menu → modal. Add the missing null check |
| Editor open (`EditorLevelsView.ConfirmNewerVersion` ~:173) | asks "may open incorrectly", then opens | refuse with the modal, no ask. `EditorService.LoadLevelProtected` ~:212 → `ProtectedLoadResult.Newer` → modal |
| Copy builtin (`LevelCopyService.cs` ~:79) | logs, returns default | modal |
| Archive import (`LevelArchiveService.cs` ~:238/247) | `InteropReport.Failed` | catch → modal instead of the interop report |
| Clipboard paste (`ClipboardView.cs` ~:216) | "not ours" result | modal |
| Theme / Effect / Shape / Prefab libraries (`*LibraryService.cs` ~:75-85) | null → silent skip | **older and current are shown, newer are not**: skip plus a `BHLogger` line, no modal |
| `settings.json`, `GameStatistics` | replaced by a default that the next save writes over the file | Step 3 |
| `LevelStatistics` (`StatisticsStore.cs` ~:96) | replaced by a fresh one that the next flush writes over | **no mode switch**, only a yellow warning on the level's statistics (`LevelView.cs` ~:206-221): the statistics are from a newer version and will be overwritten when the level is played. While Step 3's mode is on, nothing is overwritten; the warning says so. While it is off, the refused file is overwritten silently on the next flush, as intended |

### 2c. `UpdateRequiredView` and the link

- New `UpdateRequiredView` in `Services/Shared/ViewsUnmanaged/`, registered in `RootScope.cs` beside
  `DangerousActionView` (~:544), so the menu, game and editor share it. It shows a message, a
  "Download" button and a close button. `DangerousActionView` cannot be reused: its button labels are
  fixed in the markup.
- The message varies by caller: a level, the clipboard, an archive. One view, several string keys.
- The link is `https://bullethero.space/{lang}/download`, **the same on every build and channel,
  Steam included**. The site's download page holds every channel's link.
  - Put it in a new `Services/Shared/Build/SiteLinks.cs`. Take the base from
    `Assets/Settings/Build/CommunityLink_website.asset` (`_url: https://bullethero.space/`) if that
    is reachable without a new dependency; otherwise the constant holds the whole base.
  - `{lang}` is `LocalizationService.Current` (`Core/Services/LocalizationService.cs:24`) normalised
    to a shipped UI language. Today those are `en` and `ru` only; anything else (`uk`, `pt`,
    `zh-Hans`, ...) falls back to `en`.
  - Open it through one guarded helper that allows `https://` only, like `SettingsView.cs` ~:419-427.
    Do not add another raw `Application.OpenURL`.

### 2d. Docs for Step 2

The format rule itself:
- `VERSION-BUMP.md` → "After release": step 1 becomes "take `ModelGenerations.Current + 1`". Add
  "every change bumps, variants and appended members included".
- `VERSIONING.md`: "A known generation migrates, an unknown one degrades" becomes "an older one
  migrates, a newer one is refused", and it lists the `NewerGenerationException` sites. Remove the
  two-`.blob`-rules section.
- `.claude/rules/sdk-format.md`: drop "Two rules `.blob` takes on", and replace it with the
  three-point rule above.
- The header of `LevelMeta.MinGeneration`: it is now a gate, not a warning.

Records:
- `Docs/Issues/FORWARD_COMPATIBILITY_HISTORY.md`: append a dated closing note that the degrade path
  was replaced by refusal and why. Do not rewrite the body.
- Record the new behaviour in the `Assets/Code/Services/Shared/CLAUDE.md` / `Core/CLAUDE.md` subfolder
  entries that describe loading.

## Step 3. SuppressGameSaves

A global mode in which the game **writes none of its own saves**:
- **Blocked:** `settings.json`, global statistics (`GameStatistics`) and per-level statistics
  (`LevelStatistics`).
- **Still written:** everything the player does with levels (save, save-as, export, library
  save/delete, copy, delete, import) and the error-report "Save" button.
- **Deliberately NOT gated:** editor autosave (`AutosaveService`) and level backups
  (`LevelBackupService`). They keep their own switch (3e).

### 3a. The state

- A new service in `Services/Shared`, registered in `RootScope.cs`: `GameSavesService`, or a name
  that matches its neighbours.
  - `bool Suppressed`, plus an `IObservable<bool>` through the UniRx `Subject` pattern (root
    `CLAUDE.md` → Conventions).
  - Why it is on, as flags: `LaunchArgument`, `NewerFiles` (settings or global statistics refused as
    newer), `Manual`.
- **It is NOT in `settings.json` and never persisted.** It reflects this process only. Every launch
  starts off, unless the launch argument or newer files turn it on.
- **Gate at the three funnels, nowhere else:**
  - the `settings.json` save path, which is every caller of `FileLoaderService.Save` for
    `FileNames.SettingsFileName` (`SettingsView.cs` ~:614, `WindowSizeRecorder.cs` ~:168,
    `FullscreenToggleService.cs` ~:141, `EditorSettingsView.cs` ~:177, `ExpansionMaskView.cs` ~:135,
    `InspectorShapeView.cs` ~:362, `RootEntryPoint.cs` ~:132). Gate where they converge, e.g. the
    debounced settings save ~:712, not at seven call sites;
  - `StatisticsStore.FlushAsync` (~:188) and `FlushBlocking` (~:220).

  In-memory changes still apply: a setting changed while suppressed takes effect for the session.
- **Player-initiated statistics deletes** (`StatisticsStore.DeleteLevelAsync`/`DeleteLevelsAsync`/
  `ClearAllAsync` ~:275-306, from the Other tab and the level-delete dialog) are the player's own
  action, so they are NOT blocked.

### 3b. Entering it

1. **Launch argument `--suppress-game-saves`** (a flag, no value). Parse it like `--autosave`:
   - `LaunchArgsParser.cs` (~:95, ~:170, ~:327), `LaunchArgs.cs` (~:50/83),
     `LaunchArgsService.cs` ~:37;
   - the Unity Editor side, `LaunchArgsScriptable.cs` / `LaunchArgsEditorResolver.cs`.

   Like `--autosave`, it is exempt from the "run options apply to `--game` only" rule. Document it in
   `Docs/LAUNCH-ARGUMENTS.md` (table, combinations, the exemption paragraph).
2. **Newer files at startup.** `RootEntryPoint` (~:117-132) loads `settings.json`, and the statistics
   store loads `GameStatistics` (`StatisticsStore.cs` ~:69).
   - If either throws `NewerGenerationException`, the mode turns on (`NewerFiles`) and the game runs
     on defaults in memory.
   - **Nothing is written over the newer file.** `RootEntryPoint`'s seed-and-save of a default at
     ~:132 must not run in this case.
   - Then the startup modal (3c) appears, **on every launch while the condition holds**.
3. **Manually**, with the settings toggle (3d).

`LevelStatistics` being newer does NOT turn the mode on (Step 2b, last row).

### 3c. The startup modal

It appears when settings or global statistics are newer. It has two actions:
- **"Keep saves suppressed"** — the default and the focused button. The mode stays on.
- **"Overwrite data"** — styled `.btn-dangerous1` (`Assets/UI Toolkit/USS/Style.uss:456`).
  - It writes defaults to `settings.json` and to the global statistics file, then turns the mode
    off. The session continues on defaults.
  - Newer `LevelStatistics` files are left untouched. With the mode off, each one is overwritten
    silently the next time the game saves that level's statistics.
  - **Hidden when the launch argument is present.** The mode cannot be turned off in that case, so
    offering to leave it would be a lie.

The modal is a new view registered in `RootScope`, or `UpdateRequiredView` extended with an optional
danger action. Choose whichever keeps the markup honest (labels bound to the strings, not fixed), and
keep the "Download" button (2c) in it as well.

### 3d. Settings UI

- **Settings → Other tab** (`Assets/UI Toolkit/UXML/Root/SettingsScreen.uxml` ~:1312; view
  `Services/Root/Views/SettingsView.cs`; tab enum `Services/Shared/UI/SettingsTab.cs`, `Other = 8`):
  - A new row, the toggle "Suppress game saves (anonymous mode)" plus a `HintWindowButton`
    (`class="hint-btn--window"`, a new `hint_*` key) whose modal explains how the mode works. The
    toggle reads and writes the service state (3a), not `UserSettings`.
  - **With the launch argument**, the toggle is on and disabled. Its hint says the launch argument
    set it, and that only a restart without the argument turns it off.
  - **Turning it off while settings or global statistics are newer** opens the startup modal (3c)
    instead. Without confirming "Overwrite data" the mode stays on.
  - **Turning it off otherwise**: current settings are written immediately. Statistics accumulated
    while suppressed are **discarded** — reload `GameStatistics` and cached `LevelStatistics` from
    disk, or drop the pending writes. What was played anonymously never reaches the disk.
  - Turning it on stops the three funnels from the next write on.
- **Settings header** (`settings-header`, SettingsScreen.uxml ~:13-90, beside `settings-title` or the
  `version` label ~:24):
  - a crossed-out save icon, visible only while the mode is on, with a tooltip
    (`TooltipRouter`/`TooltipView`, not `VisualElement.tooltip`, which is not drawn at runtime);
  - **create the icon**: `Assets/Art/Sprites/Vector/Save Off.svg`, derived from `Save.svg` (guid
    `516e4069e2fb7354c8fbffc403366dc6`) in the same Material Symbols style (`viewBox="0 -960 960
    960"`, white fill), with the slash drawn as in `CollisionOff.svg` / `Hand Off.svg`;
  - import it like its siblings (`svgType: 3`). A fresh `icon-image` reads back null until the `.svg`
    itself is force-reimported;
  - `.claude/rules/unity-assets.md` governs the `.meta`.

### 3e. The autosave toggle shows its launch override

- The autosave on/off toggle (`game-editor-autosave`, SettingsScreen.uxml ~:807-812) **stays where
  it is, in the Game Editor tab** (the author's call). It stays a normal setting in `settings.json`
  (`EditorSavingsSettings.Autosave`). While suppressed, like any setting, a change lives in memory
  for the session.
- **With `--autosave` given**, the toggle shows the forced value, is disabled, and its hint says the
  launch argument set it — the same treatment as the suppress toggle. Today the override is applied
  silently at `AutosaveService.cs:134` and the checkbox still shows the user's own value.
- Autosave and backups are not affected by SuppressGameSaves.

### 3f. Tests

EditMode, in the assemblies that own the code; the three attributes on each:
- a newer `settings.json` and a newer global statistics file on disk are **byte-identical** after
  the session's save paths have run (a setting changed, a level submitted, the quit flush);
- "Overwrite data" writes defaults to both, leaves a newer `LevelStatistics` untouched, and turns the
  mode off;
- the three funnels write nothing while suppressed and write again after the mode is turned off;
- turning the mode off discards statistics accumulated while it was on;
- `LaunchArgsParser`: `--suppress-game-saves` alone, combined with each screen argument, and never
  written back to settings.

### 3g. Docs for Step 3

- A section in `Assets/Code/Services/Shared/CLAUDE.md` or `Services/Root/CLAUDE.md`, wherever the
  service lands: what is gated, what is deliberately not, and why the state is not persisted.
- `Docs/LAUNCH-ARGUMENTS.md` (3b).

## Step 4. Strings

- Every new player-facing string, `en` and `ru`: the update modal and its per-caller messages, the
  newer-level card line, the yellow statistics warning, the startup modal, both toggles, both hints,
  the header icon tooltip.
- Read `Assets/Addressables/CLAUDE.md` first; move them with the `localization-sync` skill.
- Write the text in the author's voice with the `kostya-churakov-style` skill.
- The hint for the suppress toggle explains four things in plain words:
  - what is not saved;
  - what still is (level work, autosave);
  - that it lasts until the game is closed;
  - how the launch argument and newer files turn it on.

## Step 5. The SDK as a standalone DLL, and a NuGet package

The author will publish the DLL as a release form, and on NuGet if possible. This step proves both
work. It publishes nothing.

1. **Build.** `dotnet build -c Release Assets/Plugins/BulletHeroSDK/BH.SDK.csproj` produces
   `BH.SDK.dll` under `bin~`. Zero errors; report the warning count.
2. **A console smoke app**, in a tilde folder so Unity never imports it:
   `Assets/Plugins/BulletHeroSDK/Samples~/ConsoleSmoke/` (a `net8.0` console `.csproj` + `Program.cs`).
   - It references the **built DLL** (a `<Reference HintPath=...>`, or the local `.nupkg` from item
     3), NOT the `.csproj`. The point is to prove the artifact, not the sources.
   - It takes a level folder path as an argument. It loads `level.json` + `metadata.json`, prints the
     level name, object count and generation, round-trips the level through JSON and through blob,
     and exits non-zero on any mismatch.
   - It runs against one builtin or `TestLevels` level. Record the command and its output in the
     SDK's `README.md`.
   - **Also check the refusal from Step 2**: feed it a level whose `"g"` is raised by one; it must
     report `NewerGenerationException` and exit non-zero, not crash.
3. **Pack metadata** in `BH.SDK.csproj` (keep `<Version>` as is — the bump is separate):
   - `PackageId`: use `BulletHero.SDK` unless the author says otherwise — check on nuget.org that
     the id is free and report it;
   - `Authors` = `vertoker`, `Description`, `PackageLicenseExpression` = `MIT` (the repo's `LICENSE`),
     `RepositoryUrl` = `https://github.com/vertoker/bullet-hero-sdk`, `PackageReadmeFile` = `README.md`
     (packed), `PackageTags`;
   - `GenerateDocumentationFile` → `true`, so the XML docs ship with the package. Suppress `CS1591` if
     the missing-doc warnings flood the build, and say so.
   - `dotnet pack -c Release` produces a `.nupkg` whose only dependency is `Newtonsoft.Json`. Check
     that with `dotnet nuget` / unzip.
   - `Directory.Build.props` redirects output to `bin~`/`obj~`; keep it so.
4. **Do not push** to nuget.org. The author does it.
5. Record in `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md` → `sv`: 1.0.0 does **not** promise API
   stability yet, because the SDK moves with the game. Semver majors will mean breaking changes once
   the author says so.

## Step 6. Loose ends

- `Docs/Plans/FIXES_5_PLAN_COMPLETED.md`: the status line still says the three Hard items are open.
  The author closed them. Say so.
- `Docs/TODO-TRIAGE.md` → "Platform verification", and `Assets/Plugins/BulletHeroSDK/TODO.md` →
  "Level packages": remove the BouncyCastle item. The author verified it on a device.

## Step 7. Mark the game as released — ONLY after the author's explicit go-ahead

**Ask first, and wait.** This step turns every forward-facing document from "unreleased" to
"released", and from then on no session may change the format in place.

- **Rule 11** (`CLAUDE.md`): rewrite, do not delete. The number is cited across `Docs/`. It becomes
  "the format was free until 1.0.0; since then every model change is a bump with a migrator, and a
  newer file is refused", pointing at `VERSION-BUMP.md`.
- **Every file that states the pre-release rule as current.** Find them with
  `grep -rliE "rule 11|before release|until release|pre-release|until the game ships|no migrations"`:
  - `CLAUDE.md`;
  - `.claude/rules/sdk-format.md`;
  - `.claude/skills/version-bump/SKILL.md` (the `mg` bullet), `.claude/skills/execute-plan/SKILL.md`,
    `.claude/skills/changelog/SKILL.md`;
  - `Docs/VERSION-BUMP.md` ("Before release: DO NOT raise it" shrinks to one historical line);
  - `Docs/Plans/README.md` (its last paragraph: "a step proposing a migrator is a step to delete");
  - `Docs/NAMING.md`, `Docs/Architecture/TEXTURE_LOADING.md`, `Docs/TODO-TRIAGE.md`;
  - `Assets/Plugins/BulletHeroSDK/Docs/VERSIONING.md` ("Before release — which is now");
  - `Assets/Plugins/BulletHeroSDK/Versions/README.md`;
  - `Assets/Plugins/BulletHeroSDK/{Models/Resources,Models/SettingGroups,Serialization,Utils}/CLAUDE.md`.
- **Everywhere else that says the game is unreleased.** Grep for "in development", "no players",
  "unreleased", "before the Steam alpha", "Steam alpha now", "pre-alpha", "post-alpha". The main
  places are `CLAUDE.md` (Rule 11's "The game is in development and has no players"),
  `Docs/LICENSING-STRATEGY.md` and `Docs/Plans/LICENSING_ENFORCEMENT_PLAN.md`, and the "post-alpha"
  buckets of `TODO-TRIAGE.md` (the label becomes "after 1.0.0", same contents).
- **Do not touch `Docs/Issues/*` bodies.** They face backwards, and "free before release" was true
  when each was written. Status lines that say "before release" may gain a dated note.
- The map row "What is still worth changing in the level format before v1" in `CLAUDE.md`: reword it
  as a closed record.

## Verification

- `dotnet test Assets/Plugins/BulletHeroSDK/Tests/BH.SDK.Tests.csproj`, then a Broad Unity run
  (`Docs/TESTING.md`) after Steps 2–3. Report the real numbers; nothing red that was not red before.
- Step 5: the build, pack and console-app outputs, quoted.
- After Step 7: the grep finds no forward-facing file outside `Docs/Issues/` that still says the
  format may change in place.
- **The author, by hand:**
  1. **Newer level.** In a level folder set `level.json` → `"g"` to 2 and `metadata.json` →
     `min_generation` to 2. The menu card shows only the LevelId and the newer-version line. Play
     opens the update modal instead of the game, and the editor refuses it with the same modal.
     "Download" opens `https://bullethero.space/ru/download` with the UI in Russian and `/en/` in
     English.
  2. **Newer settings.** Raise `settings.json`'s `"g"` and restart.
     - The startup modal appears and the header shows the crossed-out save icon.
     - Change a setting and quit: the file is byte-identical.
     - Restart: the modal appears again.
     - Choose "Overwrite data": `settings.json` and the global statistics are defaults, and the icon is
       gone.
  3. **Launch argument.** Launch with `--suppress-game-saves`. The Other-tab toggle is on and
     disabled. The startup modal, if the files are newer, has no "Overwrite" button. Play a level:
     no statistics file changes.
  4. **Manual toggle.** Toggle the mode on manually and play a level, then toggle it off: the
     attempts played while on are not in the statistics.
  5. **Autosave override.** With `--autosave off`, the autosave toggle in the Game Editor tab shows
     off, disabled.
  6. **Newer level statistics.** Raise the `"g"` of one level's statistics file: the yellow warning
     appears on that level's screen.

## Out of scope

- Writing any migrator. Nothing moves at 1.0.0.
- The version bump, `CHANGELOG.md`, tags, commits, the NuGet push — all the author's.
- Everything in "NOT part of this plan" above.

## Execution record (2026-09-23)

Every step landed. Where the code disagreed with the plan, this is what was done:

- **Step 1** stopped on its own condition: the `.blob` half of a NESTED migration was covered by no
  test (`AV0Level_MigratesThroughTheBlobAsItDoesThroughJson` migrates only the `Level` root, since
  `LevelV0` types its nested domains as today's classes). On the author's answer a test was added -
  `BlobCodecTests.AV0NestedDomainInsideATodaysLevel_MigratesThroughTheBlob` splices a real
  `LevelSettingsV0` envelope into a level of today - and it passed before the table was rewritten.
- **Step 2a** - `JsonModels.ReadEnveloped` calls `ThrowIfNewer` right after the generation is read,
  not only at the `generation != expectedGeneration` branch, so a document carrying `v` before `g`
  is refused too (the reflective converter already behaved so). `LevelArchiveGenerator`'s
  `EstimateTyped` still swallows every exception and answers `Zero`: an estimate that threw would take
  the create-level form down, and the run itself refuses the file. Its `Create` and metadata read let
  the exception out as planned.
- **Step 2b** - a folder whose `metadata.json` is newer is listed through `LevelMetaInfo.OfNewerFile`
  (a placeholder `LevelMeta` holding only the id from the folder name, `NewerFile = true`).
  `LevelLoaderService.LoadLevel` rethrows a `ProtectedLoadResult.Newer` (the exception rides in
  `ProtectedEnvelope.Refusal`). The editor's old "may open incorrectly" confirmation and its
  `DangerousActionView` dependency are gone; its key `editor_level_newer-version` is now an orphan
  entry in the table, left for `Audit Orphan Entries` rather than deleted.
- **Step 3** - the state is `Services.Shared`'s `GameSavesService`; leaving the mode (Overwrite,
  discard, the manual toggle) is `Services.Root`'s `GameSavesFlow`, which can reach the statistics
  store. `settings.json` is gated in `FileLoaderService.Save` through a flag the service pushes down
  (Core cannot see Services.Shared). The startup question is `UpdateRequiredView.AskNewerSavesAsync`
  on the same window; every label is filled from C# (`runtime-text`), like `StorageConsentView`.
  "Its hint says the launch argument set it" is a TOOLTIP on the disabled toggle, for both toggles -
  `TooltipRouter` draws a tooltip on a disabled element.
- **Step 3d icon** - `CollisionOff.svg` and `Hand Off.svg` carry no slash to copy, so `Save Off.svg`
  draws its own: a diagonal bar with a clip-path gap, Material style. Its `.meta` was generated by
  Unity and one field changed by hand, `svgType: 0 -> 3`, to match `Save.svg`.
- **Step 4** - 18 keys, written straight into the table and exported (the export was byte-identical
  to `Strings.csv` beforehand), then pushed to the sheet: `diff` ends in three `none`. Table 3098 -> 3116.
- **Step 5** - `BulletHero.SDK` was free on nuget.org (flat container 404, search 0 hits). **The
  package has THREE dependencies, not one**: `Newtonsoft.Json`, `BouncyCastle.Cryptography` and
  `SharpZipLib`, which the SDK really uses for level packages - not something a pack setting can
  remove. `CS1591` is suppressed (about 2300 lines); three real cref warnings remain (`ABOptions.cs`,
  `ABOpacityHitGate.cs` x2). `Samples~/` had to be excluded from `BH.SDK.csproj`'s `**\*.cs`, or the
  sample's own sources and obj~ compiled into the library.

Verification, measured:

- `dotnet test Tests/BH.SDK.Tests.csproj`: 2211 passed, 0 failed. `Roslyn/Tests~`: 46 passed.
- Unity Pinpoint (the new fixtures and the localization locks): 103/103.
- Unity Broad (11 EditMode assemblies, categories 1-4): 7207 run, 7 failed, none from this work -
  `BH.Shared.Tests.FrameUtilsTests` x6 (assembly not touched, file unchanged since its commit) and
  `BuildProfileAuditTests.EveryAndroidProfile_CarriesItsVariantsSymbolLevel` (the Android build
  profile, red in a run that predates this session's compile as well).
- `dotnet build -c Release`: 0 errors, 3 warnings. `dotnet pack`: `BulletHero.SDK.0.15.0.nupkg`.
  ConsoleSmoke output is recorded in the SDK's `README.md`, including the refusal (exit 4).
- The Step 7 grep finds no forward-facing file outside `Docs/Issues/` that says the format may change
  in place; what it still matches is history ("before 1.0.0") or the new rule itself.

