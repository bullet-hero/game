# Profile transfer - implementation plan

Date: 2026-10-02. Planned against gv 1.1.0.

**Goal:** Settings > Other gets a "Profile transfer" section that exports the player's profile to
one `.zip` and imports it back by Replace or Merge per category, with exactly one automatic backup
taken before anything is overwritten, applied live with no restart.

## Execution status (2026-10-02)

**Completed 2026-10-02: executed, tested in the Editor and checked by hand.** Every step landed.

What landed, beyond the steps as written:

- **Namespace is `BH.Services.Root.Services.ProfileTransfer`** (folder `Services/ProfileTransfer/`),
  not `...Profile`: a `Profile` namespace shadowed the profiler class `PanelCensusService` calls.
- **SAF transport staging is the one exception to "every temporary under `profile-backups/`"**:
  `Specifics.Android`'s `AndroidNativeStorage` stages a picked document through
  `temporaryCachePath/saf` on read and on write. The import reads that staged stream directly instead
  of copying it again into `incoming.zip`.
- **No disk-space pre-check.** `DriveInfo` on a path root answers for `/` on Android, not the data
  partition, which would refuse imports that fit. An `IOException` mid-import rolls back instead.
- **`Importing` reports no fraction** (several sweeps of different kinds); `Exporting` reports bytes.
- **The merge risk question is `DangerousActionView.AskAsync`**, asked between two loading sessions:
  the loading screen draws above every modal.
- Headless verification done: SDK `dotnet test` 2344/2344; `ProfileSwapTests` + `ProfileBackupStoreTests`
  9/9 under a scratch net8 project; every touched Unity assembly compiled with csc against the
  generated `.csproj` references (Unity MCP was down, so no in-Editor run yet).

In-Editor verification done (Unity MCP reached directly over HTTP):

- Forced refresh + compile: clean, no `error CS`; `Services.Shared.asmdef` kept the StandaloneFileBrowser
  reference.
- `Import Strings`: `files: 3, keys: 3432, added: 138` (46 keys x 3 locales - the 43 planned plus the
  three for the `Clear profile cache` button added after the plan).
- Pinpoint (the six new fixtures): 43/43. Pinpoint assemblies (`BH.SDK.Tests`, `Services.Root.Tests`,
  `Services.Shared.Tests`, `Services.GameEditor.Tests`, categories 1-4): 3478/3478.


## Context

A player who installed the independent (FREE) Android build cannot update through Google Play
(signature mismatch: upload key vs Play app signing key), and uninstalling on Android deletes
`persistentDataPath` - levels, statistics, settings, everything. Nothing in the game moves a profile
between installs or devices today: the only archive code packs one level / one collection, and file
pickers exist only inside the level editor. Goal: Settings > Other gains a "Profile transfer"
section - export the profile to one `.zip`, import it back by **Replace** or **Merge** per category,
with an automatic backup before anything is overwritten, all without a restart. Phones first, PC too.
iOS/WebGL: section hidden (no pickers there).

### Decisions taken with the author

| Question | Answer |
|---|---|
| Import modes | both, chosen in the modal: Replace and Merge |
| Categories (modal toggles) | Levels, Statistics, Settings, Library (`resources/` incl. collections) **on**; Editor autosaves (`backups/`), Error reports (`reports/`) **off** by default |
| Level conflict on Merge (same `LevelId`) | newer wins as a whole (export-time mtime from the manifest); modal warns a merge can lose data; loser survives in the auto backup |
| Auto backup | before every import that overwrites anything (Replace and Merge); exactly **one** kept, in `persistentDataPath/profile-backups/`; import modal has an extra toggle "also save the backup to a folder I pick" |
| Backup management | Settings: Restore / Save as... / Delete |
| Statistics merge | **max** per counter (idempotent: phone -> PC -> phone never inflates) |
| Settings from another platform class (mobile vs desktop) | keep local `Controls` + `Graphics`, take the rest from the archive |
| Library conflict on Merge | keep local, count it in the result |
| Where | export from anywhere Settings opens; import and restore **only from the main menu** (`ScopeManager.ActiveKey == "Menu"`), disabled elsewhere with a reason |
| Section name | "Profile transfer" / "Перенос профиля" (the existing "Profile" tab is statistics) |
| Temporary files | ALL of them (staging, incoming copy, journal, old/new trees) live under `profile-backups/` - one folder owns everything this feature writes |
| Merge confirmation | a separate risk-warning modal opens right before a Merge is applied, after the plan is computed |

## Facts the design rests on (verified in code)

- Root is `Application.persistentDataPath` via `PathUtils` (`Assets/Code/Core/Utils/PathUtils.cs`); names in `Assets/Plugins/BH.SDK/Models/FileNames.cs`.
- On-disk data: `settings.json` (`UserSettings` V2), `stats/statistics.json` + `stats/<LevelId>.json` (`StatisticsStore`, atomic), `levels/<folder>/`, `resources/{themes,effects,shapes,prefabs}/`, `resources/collections/<guid>/`, `backups/<LevelId>/`, `reports/`.
- `ZipService` caps entry names at 100 bytes (`ArchivePolicy.MaxEntryNameBytes`, checked at `ZipService.cs:132`) - too short for profile paths, and a profile cannot rename (levels reference media by name).
- Zip entries are pinned to 1980 mtime and `LevelMeta` has no edit time -> "newer wins" must come from the manifest.
- `ZipService.UnpackAsync` has no entry filter; `ArchiveLimits` defaults (4096 entries / 1 GB) are too small for a profile.
- `DirectoryContentStore.ListAsync` walks its whole root -> one store per category root, never one at `persistentDataPath`.
- `FileSystemService` (pickers) is registered only in `EditorScope.cs:190` and needs `SFB`, which `Services.Shared` does not reference.
- Live settings apply: write `settings.json` + `GameData.PullSettings` (pattern: `GameSavesFlow.OverwriteAsync`); `SettingsView.PushAll` is private and must be re-run.
- `StatisticsStore.DiscardPendingAsync` is already "reload from disk"; missing: suspending the 30 s flush / `FlushBlocking` during a swap.
- Level list refresh: `_levelsCache.Clear(); await _levelsExplorer.Fetch(token)` (`LevelDeleteService.cs:99-102`); library: `CollectionsService.Fetch` + each library `Fetch` (`LibraryView.cs:381`).
- `GameSavesService` suppression gates only settings + statistics writes.
- Locales: en, ru, zh.

## Archive layout

```
profile.json                     manifest, ALWAYS first entry
settings.json                    Settings
stats/...                        Statistics
levels/<folder>/...              Levels (.gpg twins included)
resources/...                    Library (incl. collections/)
backups/...                      Editor autosaves
reports/...                      Error reports
```

Whitelist on pack AND unpack; anything else ignored. `profile-backups/` (which also holds every
temporary) is outside it by construction. Zip only, no password in v1; an encrypted zip / tar.gz / 7z is refused
with its own message.

**`ProfileManifest`** - a wholly new model, so per Rule 11 **not a bump** (precedent:
`ResourceCollection`). `[GenerateModel][RuleContainer][ModelGeneration(ModelDomains.ProfileManifest, <the named constant Current points at>)]`.
Keys: read `Docs/NAMING.md` first; single-instance -> full snake_case declared in `Names.cs`, reuse
existing names (`Names.LevelId`).

| Member | Notes |
|---|---|
| `CreatedUtc` | |
| `GameVersion` (gv) | only for the "update the game" message |
| `ModelGeneration` | exporting build's `ModelGenerations.Current` |
| `Platform` | host maps to mobile/desktop for the settings rule |
| `Categories` (`ProfileCategory` [Flags]: Levels 1, Statistics 2, Settings 4, Library 8, Backups 16, Reports 32) | stored, not derived: "exported but empty" differs from "not exported" |
| `Levels: List<ProfileLevelEntry>` (`LevelId`, `Folder`, `ModifiedUtc`) | nested `[GenerateModel]`, no generation |

New `FileNames` constants: `ProfileManifestFileName`, `ProfileBackupsDirectory = "profile-backups"`,
`ProfileStagingDirectory = "staging"` (a subfolder of `profile-backups/`), `ProfileBackupFileName`.


## Files

Created:

- `Assets/Plugins/BH.SDK/Services/Profile/` - `ProfileLayout.cs`, `ProfileArchiveWriter.cs`,
  `ProfileArchiveReader.cs` (+ `ProfilePeek`), `ProfileMergePlanner.cs`, `StatisticsMerge.cs`
  (+ `BestRunOrder`)
- `Assets/Plugins/BH.SDK/Models/` - `ProfileManifest`, `ProfileLevelEntry`, `ProfileCategory`
  (placed beside `ResourceCollection`, the precedent for a new domain)
- `Assets/Plugins/BH.SDK/Tests/Services/` - `ProfileArchiveTests.cs`, `ZipServiceFilterTests.cs`,
  `StatisticsMergeTests.cs`, `ProfileMergePlannerTests.cs`
- `Assets/Code/Services/Root/Services/ProfileTransfer/` - `ProfileStaging.cs`, `ProfileSwap.cs`,
  `ProfileBackupStore.cs`, `ProfileLocalIndex.cs`, `ProfileTransferService.cs`
- `Assets/Code/Services/Root/ViewsUnmanaged/` - `ProfileTransferView.cs`,
  `ProfileTransferWindowView.cs`
- `Assets/Code/Services/Root/Tests/` - `ProfileSwapTests.cs`, `ProfileBackupStoreTests.cs`
- `Assets/UI Toolkit/UXML/Root/ProfileTransferWindow.uxml`
- `DocsPublic/{en,ru,zh}/docs/1_game/14_profile-transfer.md`

Modified:

- `Assets/Plugins/BH.SDK/Services/Archive/ArchivePolicy.cs`, `ZipService.cs`, `TarGzService.cs`
- `Assets/Plugins/BH.SDK/Models/FileNames.cs`, `Names.cs`, `ModelDomains` (new domain)
- `Assets/Code/Services/GameEditor/Services/FileSystemService.cs` -> moved to
  `Assets/Code/Services/Shared/Storage/FileSystemService.cs`; its ~15 users get a `using`
- `Assets/Code/Services/GameEditor/EditorScope.cs`, `Assets/Code/Services/Root/RootScope.cs`,
  `Assets/Code/Services/Root/RootEntryPoint.cs`
- `Assets/Code/Services/Root/Services/StatisticsStore.cs`, `StatisticsService.cs`
- `Assets/Code/Services/Shared/Progress/LoadingStage.cs`, `LoadingScreenService.cs`
- `Assets/Code/Services/Root/Views/SettingsView.cs`
- `Assets/UI Toolkit/UXML/Root/Root.uxml`, `SettingsScreen.uxml` (and USS per
  `.claude/rules/ui-toolkit.md`)
- `DocsPublic/game/{en,ru,zh}.yaml` + the string table (via `localization-sync`)
- `DocsPublic/{en,ru,zh}/docs/1_game/4_settings.md`, `10_statistics.md`
- `Assets/Code/Architecture/Services/Services.Shared.asset` - **the author's edit**, see H0

## Steps

### SDK (`Assets/Plugins/BH.SDK`, submodule; pure BCL async, no UnityEngine, works on files and in memory)

- **S1 `Services/Archive/ArchivePolicy`**: instance `MaxNameBytes` (default = `MaxEntryNameBytes`) + `Fits(string)`; `ZipService` uses it; `TarGzService` throws if `MaxNameBytes > MaxEntryNameBytes`. Static defaults untouched -> level archives stay byte-identical.
- **S2 `ZipService`**: `UnpackAsync` overload with `Func<string,bool> include` (skipped entries still name/type/duplicate-checked, never inflated); `ListEntries(Stream, ArchiveLimits)` -> name, declared size, encrypted flag from the central directory.
- **S3 `Services/Profile/ProfileLayout`**: category <-> root mapping from `FileNames`, `CategoryOf(path)` (null outside whitelist), pack order.
- **S4 `ProfileArchiveWriter.PackAsync(roots per category: IContentStore, manifest, settingsBytes, Stream, IProgress<long>, ct)`**: manifest via `ArchiveEntrySource.FromBytes`, rest via `FromStore`; profile policy `MaxNameBytes = 1024`.
- **S5 `ProfileArchiveReader`** (refusals are values, like `LevelArchiveReader`): `PeekAsync` -> `ProfilePeek { Result: Ok/NotAZip/NotAProfile/Encrypted/NewerGeneration/Damaged, Manifest, per-category counts, DeclaredTotalBytes, DeclaredMaxEntryBytes }`; `UnpackAsync(stream, staging store, selected categories, peek, ct)` with limits derived from the peek (entries <= 262144, total <= declared, hard ceiling) so nothing inflates past what the directory claimed.
- **S6 `ProfileMergePlanner.PlanLevels`**: keyed by `LevelId`; Added / Replaced (incoming newer) / KeptLocal (local newer or tie); folder-name collision with a different `LevelId` -> `<LevelId>` or `<LevelId>-<n>`.
- **S7 `StatisticsMerge`** (`Merge(LevelStatistics, LevelStatistics)`, `Merge(GameStatistics, GameStatistics)`, writes into local instance):
  - counters (`TotalRealSeconds`, `SessionCount`, `Attempts`, `Clears`, `Deaths`, `Hits`, `Dashes`, `CheckpointRestarts`, `Quits`, global totals, screens, devices, avatar, editor, tutorial completions, `AppLaunches`, `TotalAppSeconds`, `LongestClearStreak`): **max**
  - First* dates: min of non-default; Last* dates: max
  - `LevelName`/`LevelVersion`, `CurrentClearStreak`, `LastPlayedLevelId`: side with later `LastPlayedUtc`
  - `BestFrame`+`BestProgress`: pair from the higher `BestFrame`
  - `Records`: union by `RunProfile`, same key -> `BestRunOrder` (Frame desc, Hits asc, LivesLeft desc, Dashes asc, earlier TimeUtc), inserted via `SetRecord` so `MaxRecordProfiles` eviction holds; cross-reference comment at `Services.Shared/Statistics/StatisticsMath.IsBetter` + a test that both orders agree
  - `Difficulty`: same `BucketFrameDuration` -> max per bucket, `DeathsByCheckpoint` union with max; different -> whole group from the later side
  - `DistinctLevelsPlayed/Cleared`, `MostPlayed*`: recomputed from merged per-level files (max with stored values)

### Host (Unity)

- **H0 Move `FileSystemService`** `Services/GameEditor/Services/` -> `Services/Shared/Storage/` (namespace `BH.Services.Shared.Storage`), register in `RootScope.Configure`, delete `EditorScope.cs:190` registration (child scope resolves from parent). Blast radius = `using` changes in ~15 editor files + comment/doc mentions (`PathUtils.cs`, `PickedLocationStores.cs`, `SafNative.cs`, `SafMimeTypes.cs`, `Services/GameEditor/Services/CLAUDE.md`, `Services/Shared/Storage/CLAUDE.md`, `Docs/Architecture/ANDROID_STORAGE.md`). **Blocks on the author**: add the StandaloneFileBrowser parent (guid `90c8b3ae2c30ea948b201a8af77c3a66`) to `Assets/Code/Architecture/Services/Services.Shared.asset` and regenerate (asset + asmdef reference = author's). Ask, continue SDK work meanwhile.
- **H1 `Shared/Progress/LoadingStage`**: `Exporting`, `Importing` (+ `LoggedStages`, keys `root_loading_exporting/importing`), byte-fraction progress.
- **H2 Statistics**: `StatisticsStore.SuspendWrites() -> IDisposable` (flush/FlushBlocking no-op while suspended, dirty kept); `StatisticsService.ReloadAfterImportAsync()` = `DiscardPendingAsync` + badge update.
- **H3 `Services/Root/Services/ProfileTransfer/`** (all registered in `RootScope`):
  - `ProfileStaging`: `persistentData/profile-backups/staging/{new,old,incoming.zip,journal}` - every temporary of this feature lives under `profile-backups/`, never `temporaryCachePath` (same volume as live data -> atomic `Directory.Move`; one folder to inspect or wipe); plain-text `from|to` journal; `RecoverIfInterrupted()` called in `RootEntryPoint` **before** `LoadSettings`.
  - `ProfileSwap.Apply(moves)`: live -> `old/`, `new/` -> live, journal before each step, rollback in reverse on exception, delete `old/` + journal on success.
  - `ProfileBackupStore`: one `profile-backups/profile-backup.zip` (write `.tmp` then replace); `Info`, `Delete`, `SaveAsAsync(location)` via `PickedLocationStores`, `OpenRead`.
  - `ProfileLocalIndex`: scan `levels/*` -> `LevelId`, folder, `PathUtils.GetLevelModifiedUtc`.
  - `ProfileTransferService` (own `SerializationService`, like `CollectionsService`):
    - `IsSupported => CanSaveFile && CanPickFile`; `CanImportHere => ActiveKey == "Menu"`.
    - Gating: Settings/Statistics import disabled while `GameSavesService` suppresses; export of them disabled while newer files exist on disk.
    - **Export**: picker first (`bullet-hero-profile-<yyyy-MM-dd>.zip`) -> `BusyGateService.TryEnter` (synchronous) -> `Begin(Exporting)` -> flush statistics -> manifest -> pack on thread pool into `PickedLocationStores.OpenWriteStream` -> outcome (written bytes/files/skipped unaddressable names).
    - **Pick+peek**: SAF uri copied to `incoming.zip`, desktop path opened directly, then `PeekAsync`.
    - **Import(peek, categories, mode, saveBackupToFolder)**: optional backup-folder picker first (cancel aborts) -> busy slot -> `Begin(Importing)` -> best-effort disk check -> unpack selected to `new/` -> validate (settings + every stats file deserialize, newer refuses whole import; level `MinGeneration` vs `LevelGenerations.Required()`) -> **Merge only: compute the plan (S6 + library conflicts) and open the risk modal** - `DangerousActionView` with the numbers (levels added / replaced by newer / kept local, library files kept local, statistics merged by max) and the warning that a replaced level's local version survives only in the one auto backup, which the next import overwrites; Cancel deletes staging and changes nothing; the busy slot stays held while it is open (the modal is part of the operation) -> `SuspendWrites` -> **auto backup** of touched categories from live disk (+ copy to picked folder) -> build final trees (Replace: as unpacked; Merge: S6 levels, S7 stats over a copy of local `stats/`, library/backups/reports add-missing-keep-local) -> `ProfileSwap.Apply` -> restore each placed level's mtime from the manifest -> settings: cross-platform rule (keep local `Controls`+`Graphics` when platform class differs), save + `PullSettings` -> `ReloadAfterImportAsync` -> levels cache clear + fetch, clear `LevelProtectionService` -> collections + libraries fetch -> `Imported` subject -> staging cleanup in `finally`.
    - **RestoreBackupAsync**: Replace import of the internal backup with its manifest's categories; the pre-restore state becomes the new backup (restore is undoable).
- **H4 Views** (`Services/Root/ViewsUnmanaged/`, `CacheCleanupView` pattern, `runtime-text`):
  - `ProfileTransferView` in Settings > Other after cache cleanup: Export, Import, backup line (date/size or none), Restore / Save as / Delete; `BusyButtonView` + `IsBusy` check before each `AsyncRunner`; import/restore disabled outside the menu with a reason; Restore/Delete confirm via `DangerousActionView`; `SettingsView` re-runs `PushAll` on `Imported`.
  - `ProfileTransferWindowView : View, IInitializable` (shape of `Shared/ViewsUnmanaged/LevelDeleteView`): six category toggles (absent/gated disabled with reason), Replace/Merge segment (import), per-mode warning (Merge: conflicts may lose data, loser kept in backup), size/count line, "also save backup to a folder" toggle, Confirm/Cancel; `AskAsync -> ProfileTransferChoice?`.
  - UXML: new `Assets/UI Toolkit/UXML/Root/ProfileTransferWindow.uxml` (`safe-area-bleed nav-layer`), instanced in `Root.uxml` after `LevelDeleteWindow`; panel block in `SettingsScreen.uxml`. Read `.claude/rules/ui-toolkit.md` before placing any USS; reuse `btn1`, `btn-dangerous1`, `toggle1`, `text1`. No `--` in UXML comments.
  - Register in `RootScope.ConfigureSharedUI`.
- **H5 Localization** (read `Assets/Addressables/CLAUDE.md`, then `localization-sync` skill): `settings_profile-transfer_*` keys (title, export, import, six categories, modes + warnings, backup-to-folder, backup info/none/restore/save-as/delete + confirms, results with placeholders, refusals: newer/not-profile/encrypted/damaged/failed, menu-only, suppressed), `root_loading_*`, hint `hint_settings_profile-transfer` with "More:" link. en/ru/zh.
- **H6 DocsPublic** (en/ru/zh, its own `CLAUDE.md`): new `docs/1_game/14_profile-transfer.md` (categories, Replace vs Merge, merge rules in brief, the one backup, Android vs PC, iOS unsupported, the FREE <-> Google Play reinstall case); update Other row in `4_settings.md`; one line in `10_statistics.md`.

## Order

S1 -> S2 -> S3/S4/S5 -> S6/S7 + SDK tests -> ask author for H0 asset edit -> H1 -> H2 -> H3 -> H4 -> H5 -> H6.

## Tests (`[Author]` + two `[Category]` on each, per `.claude/rules/tests.md`)

- SDK (`Assets/Plugins/BH.SDK/Tests/Services/`, runs headless via `dotnet test` and in Unity):
  - `ProfileArchiveTests` (MemoryContentStore): manifest first; category filter pack/unpack; >100-byte name packs under profile policy, still throws under default; tar refuses raised cap; no manifest -> NotAProfile; envelope at `Current+1` -> NewerGeneration; over-declared inflation refused; deterministic bytes; non-whitelisted entries ignored.
  - `ZipServiceFilterTests`: skip without inflate, duplicates still refused, `ListEntries` sizes.
  - `StatisticsMergeTests`: `Merge(a, copy(a)) == a`; commutative counters; record union + better run; eviction cap; bucket length mismatch; dates with default = unset; `BestRunOrder` agrees with `StatisticsMath.IsBetter`.
  - `ProfileMergePlannerTests`: newer wins, tie keeps local, add, folder collision rename.
- Unity `Services.Root.Tests`: `ProfileSwapTests` (swap, rollback on injected failure, journal recovery after simulated crash), `ProfileBackupStoreTests` (one backup survives).
- Run: Pinpoint, then Pinpoint assemblies (`Docs/TESTING.md`); refresh + wait for domain reload first.

## Manual verification (author)

- **PC, main menu > Settings > Other > Profile transfer**: export everything -> zip opens in Explorer, `profile.json` first. Merge the same zip back -> no statistic changes (idempotent), result says 0 added / 0 replaced. Delete a level, Replace Levels -> it returns, list refreshes without restart. Change volume, import Settings -> applies live. Restore backup -> previous state back; Delete backup -> line says none.
- Open Settings from game pause -> Import/Restore disabled with the menu-only reason; Export works.
- Merge a zip with a conflicting level -> risk modal lists added/replaced/kept counts; Cancel -> nothing changed, `profile-backups/staging/` gone.
- Kill the process mid-import (debugger break in `ProfileSwap`) -> next launch recovers, profile intact, `profile-backups/staging/` gone; nothing written to `temporaryCachePath`.
- **Android (FREE build)**: export via SAF to Downloads; uninstall; install from Google Play; import -> levels, stats, settings back, Controls/Graphics stay mobile; also-save-backup-to-folder writes a second zip through SAF.

## Risks

- Import needs ~3x touched size temporarily (staging, backup, old); declared size shown + checked best effort.
- SAF import copies the whole zip to `incoming.zip` before peeking.
- Journal recovery adds a boot step before settings load: keep tiny, log it.
- ContentPath-invalid names are skipped on export and reported, not fatal.

## Out of scope

- Password / encryption of the profile archive (zip AES and `.gpg` exist in the SDK; v1 writes
  plain zip so Explorer opens it).
- iOS and WebGL (no pickers there; the section hides itself).
- Cloud sync, Steam Cloud, any profile identity - merge stays `max`, never a delta.
- Share sheet / `ACTION_SEND` on Android - files leave through the SAF save picker only.
- Built-in (StreamingAssets) and Steam Workshop levels and collections - not in
  `persistentDataPath`, untouched by construction.
- Keeping more than one internal backup, or a setting for how many.
- Import or restore from the game's pause menu or the level editor.
- A CHANGELOG entry (written at release time by the `changelog` skill).
