# Steam Cloud saves - implementation plan

Date: 2026-10-13. Planned against gv 1.1.x. Every decision in the table below was confirmed by the
author on 2026-10-13. **Executed and verified on 2026-10-14 - see "Execution status" at the end.**

**Goal:** in the three `*_STEAM` builds the player's progress, settings and own levels follow their
Steam account between machines (desktop PC, laptop, Steam Deck) with no button to press: every write
the game already makes is mirrored to Steam Cloud, and every launch reconciles with it without ever
losing a counter, a best run or a level.

## Context

Nothing in the game syncs today. The only way to move a profile is `PROFILE_TRANSFER` (Settings >
Other, a manual `.zip`), whose plan explicitly left Steam Cloud out
(`Docs/Plans/PROFILE_TRANSFER_PLAN_COMPLETED.md`, "Out of scope"). That feature already built most of
the hard half - what a profile IS (`ProfileLayout`, `ProfileCategory`), how two copies of statistics
merge without inflating (`StatisticsMerge`, max per counter, idempotent), how a newer level wins
(`ProfileMergePlanner`), and how a changed profile is applied live without a restart
(`ProfileSwap`, `GameData.PullSettings`, `StatisticsStore.DiscardPendingAsync`). This plan reuses it;
the new code is the transport and the bookkeeping.

The game already saves on its own - this is the "autosave" half and it does not change:

| Document | When it is written today |
|---|---|
| `settings.json` | debounced on every change (`FileLoaderService.DebounceSave`), flushed on quit |
| `stats/statistics.json`, `stats/<LevelId>.json` | every `StatisticsRules.FlushSeconds`, at session end, `FlushBlocking` on quit |
| `levels/<folder>/` | explicit save and the editor's autosave (`AutosaveService` -> `SaveQuietly`) |
| `backups/<LevelId>/` | the editor's autosave |

### Mechanism: the Steam Cloud API, not Steam Auto-Cloud

Steam offers two mechanisms. **Auto-Cloud** is configuration only (Steamworks lists folders, the
client copies them before launch and after exit). **The API** (`ISteamRemoteStorage`, Facepunch's
`SteamRemoteStorage`: `FileWrite`, `FileRead`, `FileExists`, `FileDelete`, `FileTimestamp`,
`Files`, `QuotaRemainingBytes`, `IsCloudEnabledForAccount`, `IsCloudEnabledForApp` - all present in
the vendored `Assets/Plugins/Facepunch.Steamworks/*.dll`) is code. Auto-Cloud is rejected for four
reasons, each enough on its own:

1. **Its conflict answer is "pick one side".** Two machines that both played offline get Steam's
   dialog, and whichever side loses loses its statistics. `StatisticsMerge` exists precisely so that
   never happens.
2. **`settings.json` is one file holding machine-bound sections** (`Graphics`: resolution, window
   mode; `Controls`: devices). Auto-Cloud would carry a desktop's 1440p window onto a Steam Deck.
3. **Rule 11.** A file from a newer build must be refused, never overwritten and never degraded.
   Auto-Cloud copies blindly in both directions; the API lets the game decide per file.
4. **`GameSavesService` must gate the cloud too** (`--suppress-game-saves`, the manual switch, newer
   files). Auto-Cloud runs outside the process and cannot be told.

### Decisions (confirmed by the author, 2026-10-13)

| Question | Decision |
|---|---|
| What syncs | Statistics (`stats/`), settings (`settings.json` minus `Graphics` and `Controls`), the tutorial flag (inside settings), own levels (`levels/`), the device library (`resources/`, incl. `collections/`) |
| What never syncs | `backups/` (editor autosaves, large, machine history), `reports/`, `recordings`, `local.json`, `mcp/`, the ffmpeg `tools/`, `profile-backups/`, `PlayerPrefs`. Workshop subscriptions are not in `persistentDataPath` at all - Steam re-downloads them |
| Settings on pull | `Graphics` and `Controls` always stay local (`Controls` confirmed: it describes the devices attached to THIS machine); `Keybindings`, `Audio`, `Interface` (language), `General`, `GameEditor`, `TutorialCompleted` come from the newer side |
| Statistics conflict | always merge (`StatisticsMerge`), result written to both sides. `stats/achievements.json` (`ACHIEVEMENTS_PLAN_COMPLETED.md`) is NOT a statistics file: it merges as a union of ids, earliest `UnlockedUtc` wins |
| Level conflict (both sides changed since the last sync) | newer `ModifiedUtc` wins as a whole; the loser is kept as an ordinary editor backup in `backups/<LevelId>/` (`LevelBackupService`), and the player gets one log line |
| Level deleted on one machine | deleted everywhere, through a tombstone in the cloud manifest; the deleted copy is kept as a backup the first time another machine applies the deletion |
| On/off switch in the game | **none** - Steam's own per-game "Steam Cloud" checkbox is the switch (`IsCloudEnabledForApp`), the same reasoning as Discord (`STEAM_INTEGRATION.md`): a bool in `UserSettings` is a generation bump |
| UI | one status row in Settings > Other, Steam builds only: on / off in Steam / unavailable, plus the time of the last sync. **No "Sync now" button** (confirmed): reconcile at launch, mirror on every write and the final push on quit leave nothing for it to do |
| Phasing | **one release carries both phases** (confirmed). Phase A (settings + statistics) and Phase B (levels + library) remain separate step groups only so each is verified before the next is built on it; Phase A is not shipped on its own, and no build between them is published |
| Platforms | the seam is store-agnostic (`ICloudStore`); Steam is the first and only implementation in this plan |

## Facts the design rests on (verified in code)

- Steam is initialized ONE frame after the root container is built
  (`RootEntryPoint.InitializeSteam`, `Assets/Code/Services/Root/RootEntryPoint.cs`), AFTER
  `LoadSettings` and `_statistics.LoadAsync`. So the cloud cannot be read before the first load; the
  reconcile runs after it and applies live, the way profile import does.
- `SteamRuntime` subscribes `Shutdown` to `Application.quitting` in `SubsystemRegistration`, so it
  runs FIRST among the quitting handlers - before `StatisticsStore.FlushBlocking` and the settings
  flush (`Docs/Architecture/APP_QUIT.md`). A cloud push hung on `Application.quitting` would find the
  client already down.
- Steam's API writes go to the client's local cache synchronously; the upload happens in the
  background and after the process exits. `FileRead` at launch reads what the client downloaded
  before it started the game.
- Reaching down from `Specifics` is a static delegate owned by `Services.Shared`, installed on
  `BeforeSceneLoad`, reset on `SubsystemRegistration` (`Docs/Architecture/SPECIFICS_LAYER.md`).
- `GameSavesService.Suppressed` already gates settings and statistics writes;
  `FileLoaderService.GameSavesSuppressed` is the flag Core reads.
- `local.json` (`LocalSettingsService`, `Docs/Architecture/LOCAL_SETTINGS.md`) is machine-local, no
  SDK model, no generation, sections per feature - the right home for the per-machine sync state.
- `ProfileManifest` is the precedent for a wholly new SDK model (new `ModelDomains` entry, no bump).

## Design

### The seam

`Services.Shared/Cloud/` (new folder, existing assembly):

- `ICloudStore` - `bool IsAvailable`, `IReadOnlyList<CloudFileInfo> List()`,
  `byte[] Read(string name)`, `bool Write(string name, byte[] bytes)`, `bool Delete(string name)`,
  `long QuotaRemainingBytes`. Synchronous on purpose: the Steam calls are, and the push on quit must
  be.
- `CloudFileInfo` - `Name`, `Size`, `ModifiedUtc`.
- `CloudStoreProvider` - `public static ICloudStore Store;` the seam. Null = no cloud in this build.
- `CloudPaths` - the ONE mapping between a `persistentDataPath`-relative path and a cloud name
  (forward slashes, lowercase-insensitive comparison), plus the whitelist built on `ProfileLayout`'s
  categories. Pure, tested.
- `CloudSyncState` - the per-machine record kept in `local.json` section `cloud`: for every synced
  name, the SHA-256 of the bytes both sides last agreed on. Lets every decision be three-way
  (base / local / cloud) instead of guessing from clocks.
- `CloudSyncPlanner` - pure: given the three hashes and the two timestamps per name, returns
  `Pull`, `Push`, `Merge`, `Conflict` or `Nothing`. No IO, tested exhaustively.

`Specifics.Steam/Cloud/` (new folder, existing assembly):

- `SteamCloudStore : ICloudStore` over `SteamRemoteStorage`. `IsAvailable` =
  `SteamRuntime.IsRunning && IsCloudEnabledForAccount && IsCloudEnabledForApp`.
- `SteamCloudInstaller` - `BeforeSceneLoad` sets `CloudStoreProvider.Store`; `SubsystemRegistration`
  resets it to null.
- `SteamRuntime` gains `public static event Action BeforeShutdown`, invoked at the top of `Shutdown`
  while the client is still valid. The cloud service hangs its final push there.

### The service

`Services.Root/Services/Cloud/CloudSyncService.cs` (registered in `RootScope`, only resolved into
anything when `CloudStoreProvider.Store != null`):

1. **Reconcile** - once, after `InitializeSteam`, inside the busy slot
   (`BusyGateService.TryEnter`) and with `StatisticsStore.SuspendWrites()` held: list both sides,
   plan every name, apply. Statistics merge in memory and are written back to disk and cloud;
   settings pulled are applied live (`GameData.PullSettings`, keeping the local `Graphics` and
   `Controls`); a changed statistics set is reloaded (`StatisticsStore.DiscardPendingAsync`).
2. **Mirror** - `FileLoaderService` gains one event, `DocumentWritten(BasePathType, string path)`,
   raised after every successful `WriteAtomic` (the existing `SettingsWritten` stays as it is). The
   service adds whitelisted paths to a dirty set and pushes it every `StatisticsRules.FlushSeconds`
   (the same cadence the statistics already pay).
3. **Final push** - on `SteamRuntime.BeforeShutdown`: `StatisticsStore.FlushBlocking`, the settings
   debounce flush, then the dirty set. All three are idempotent with the `Application.quitting`
   handlers that run after.
4. **Gates** - nothing is pushed while `GameSavesService.Suppressed`; nothing at all while
   `!Store.IsAvailable`.
5. **Rule 11** - a cloud file whose envelope carries a generation newer than
   `ModelGenerations.Current` is neither pulled nor pushed over for the session, and the player gets
   one log line asking to update the game. The local file is untouched.

### Phase B additions

- `CloudManifest` - a wholly new SDK model (domain `ModelDomains.CloudManifest`, NOT a bump, per
  Rule 11's second paragraph and the `ProfileManifest` precedent), stored in the cloud as
  `cloud.json`: `Levels: List<CloudLevelEntry>` (`LevelId`, `Folder`, `ModifiedUtc`, `Deleted`).
  Keys per `Docs/NAMING.md` (single-instance document: full snake_case in `Names.cs`, reuse
  `Names.LevelId`).
- A level syncs as a UNIT (every file of its folder), decided per `LevelId`, never per file - half a
  level is worse than an old level.
- A level larger than `QuotaRemainingBytes` is skipped, with one log line naming it; it stays local.
- Tombstones are never pruned (a `LevelId` and a date are a few dozen bytes).

## Files

Created:

- `Assets/Code/Services/Shared/Cloud/` - `ICloudStore.cs`, `CloudFileInfo.cs`,
  `CloudStoreProvider.cs`, `CloudPaths.cs`, `CloudSyncState.cs`, `CloudSyncPlanner.cs`
- `Assets/Code/Services/Shared/Tests/Cloud/` - `CloudPathsTests.cs`, `CloudSyncPlannerTests.cs`,
  `InMemoryCloudStore.cs` (test double)
- `Assets/Code/Services/Root/Services/Cloud/CloudSyncService.cs`
- `Assets/Code/Services/Root/Tests/CloudSyncServiceTests.cs` (over `InMemoryCloudStore` and a temp
  directory)
- `Assets/Code/Specifics/Steam/Cloud/` - `SteamCloudStore.cs`, `SteamCloudInstaller.cs`
- `Assets/Code/Services/Root/ViewsUnmanaged/CloudStatusView.cs` (the Settings > Other row)
- `Docs/Architecture/CLOUD_SAVES.md` (after Phase A lands: what syncs, the three-way rule, why not
  Auto-Cloud - the "Mechanism" section above moves there)
- Phase B: `Assets/Plugins/BH.SDK/Models/CloudManifest.cs`, `CloudLevelEntry.cs`,
  `Assets/Plugins/BH.SDK/Tests/Models/CloudManifestTests.cs`

Modified:

- `Assets/Code/Core/Services/FileLoaderService.cs` - `DocumentWritten`
- `Assets/Code/Specifics/Steam/SteamRuntime.cs` - `BeforeShutdown`
- `Assets/Code/Services/Root/RootEntryPoint.cs` - start the reconcile after `InitializeSteam`
- `Assets/Code/Services/Root/RootScope.cs` - register `CloudSyncService`
- the Settings > Other `.uxml` that hosts the profile transfer section (find it:
  `grep -rl "profile-transfer" Assets --include=*.uxml`) - the status row
- `DocsPublic/game/<lang>.yaml` for every shipped language + the string table (`localization-sync`
  skill; read `Assets/Addressables/CLAUDE.md` first)
- `Docs/Architecture/STEAM_INTEGRATION.md`, `Docs/Architecture/SPECIFICS_LAYER.md` (the new seam in
  Rule 1's list), `Assets/Code/Specifics/CLAUDE.md` (folder index)
- `DocsPublic/en/...` and `DocsPublic/ru/...` - the page that documents profile transfer gains a
  "Steam Cloud" section (`grep -rli "profile transfer" DocsPublic/en DocsPublic/ru`)
- Phase B: `Assets/Plugins/BH.SDK/Models/Names.cs`, `ModelDomains`

## Steps

### Phase 0 - spike and Steamworks

0.1. **Author, in Steamworks** (App Admin > Cloud): enable Steam Cloud, set the byte quota and the
file-count quota (proposal: 1 GB, 10 000 files - per-level statistics are one file each), leave the
Auto-Cloud root list EMPTY. Publish.

0.2. Throwaway spike in a Steam Debug build (`WIN_STEAM_Debug`), not committed: write
`a/b/test.json`, read it back, list `Files`, read `FileTimestamp`, delete it. Record in the plan's
execution status: whether a `/` in a name is accepted, whether names are case-sensitive, the
`FileTimestamp` unit. **If `/` is refused, stop and report** - `CloudPaths` then needs an escaping
scheme, which is a design change.

### Phase A - settings and statistics

A1. `CloudFileInfo`, `ICloudStore`, `CloudStoreProvider` (with the `SubsystemRegistration` reset
described in `SPECIFICS_LAYER.md`). Compiles; nothing uses it.

A2. `CloudPaths` + `CloudPathsTests`: `settings.json` and everything under `stats/` map in;
`backups/`, `reports/`, `local.json`, `mcp/`, `profile-backups/`, `levels/` (until Phase B) map out;
a name round-trips; `..` and absolute paths are refused.

A3. `CloudSyncState` (read/write through `LocalSettingsService`, section `cloud`).

A4. `CloudSyncPlanner` + `CloudSyncPlannerTests`, the full table: base=local=cloud -> Nothing;
local changed only -> Push; cloud changed only -> Pull; both changed, statistics -> Merge (`stats/achievements.json` -> Merge too, by union); both
changed, settings -> newer wins (Pull or Push); absent locally with no base -> Pull; absent in cloud
with no base -> Push; absent on one side WITH a base -> restore it from the side that has it (Push
or Pull). Phase A never deletes: a player cannot delete settings or statistics one file at a time,
and "Clear statistics" is a deliberate local act whose result the next flush pushes. Deletion is
Phase B's tombstones.

A5. `InMemoryCloudStore` (test double).

A6. `FileLoaderService.DocumentWritten`; raise it after a successful commit only.

A7. `CloudSyncService`: reconcile, mirror, final push, the gates, the Rule 11 refusal. Settings pull
keeps local `Graphics` and `Controls`. Statistics merge through `StatisticsMerge.Merge` for both the
per-level files and the global one (pass the merged per-level files, so the derived counts are
recomputed). If `ACHIEVEMENTS_PLAN_COMPLETED.md` has landed, `stats/achievements.json` merges by union of ids
(earliest `UnlockedUtc`), never through `StatisticsMerge`, and the achievements reconcile runs after
this one.

A8. `CloudSyncServiceTests`: two simulated machines over one `InMemoryCloudStore` - (a) machine A
plays, B launches -> B has A's counters; (b) both play offline, both sync -> counters equal the max on
both, a second round changes nothing (idempotence); (c) B's settings change language while A changed
resolution -> A takes the language, keeps its resolution; (d) a cloud `settings.json` with a newer
generation is neither applied nor overwritten; (e) suppressed saves push nothing; (f) if the
achievements file exists, different unlocks on A and B -> both have both.

A9. `SteamRuntime.BeforeShutdown`, `SteamCloudStore`, `SteamCloudInstaller`. Compile-check
`Specifics.Steam` with the recipe in `STEAM_INTEGRATION.md`.

A10. Wire the reconcile after `InitializeSteam` in `RootEntryPoint`; register the service in
`RootScope`.

A11. `CloudStatusView` + the `.uxml` row (hidden when `CloudStoreProvider.Store == null`) + the
strings in every shipped language through `localization-sync`.

A12. Docs: `CLOUD_SAVES.md`, the Steam and Specifics docs, the DocsPublic section in every language
present under `DocsPublic/`.

### Phase B - levels and library

Same release as Phase A: start B1 once A8 passes, and run the hand checks in Verification only after
B6, on the build that carries both. A12's docs are written once, covering both phases.

B1. `CloudManifest` / `CloudLevelEntry` in the SDK, read `Docs/NAMING.md` first; round-trip test;
`roslyn-rebuild` skill after the model is added.

B2. `CloudPaths`: `levels/` and `resources/` map in.

B3. `CloudSyncPlanner`: a level is one unit keyed by `LevelId`; tombstones; level conflict = newer
`ModifiedUtc` wins, loser handed back for backup. Tests for each.

B4. `CloudSyncService`: level units, the loser to `LevelBackupService`, quota skip, refresh the level
list after a pull (`_levelsCache.Clear(); await _levelsExplorer.Fetch(token)`, as
`LevelDeleteService` does) and the library (`CollectionsService.Fetch` + each library `Fetch`).
Deleting a level (`LevelDeleteService`) writes its tombstone.

B5. Tests: two machines, (a) a level made on A appears on B; (b) edited on both -> newer wins, older
is a backup on the machine that lost; (c) deleted on A -> gone on B, kept as B's backup; (d) a level
over quota stays local and is reported.

B6. Docs updated for levels.

## Verification

- Every step: the Pinpoint mode of `Docs/TESTING.md` over the fixtures it created; after A8 and
  after B5, Pinpoint assemblies (`Services.Shared.Tests`, `Services.Root.Tests`, `BH.SDK.Tests`).
  Report the real numbers.
- After A9: `Specifics.Steam` compiles under the throwaway csproj, zero errors.
- By hand, the author, two machines on one Steam account (or one PC + a Steam Deck), `*_STEAM_Release`:
  1. Machine A: play a level to 50%, change the language, quit. Machine B: launch -> Profile shows
     A's attempt, the language changed, B's resolution did not.
  2. Both offline (Steam offline mode), play different levels on each, go online, launch A then B
     -> Profile on both shows both levels' progress, totals are the max, not the sum.
  3. Uncheck "Keep games saves in the Steam Cloud" in the game's Steam properties -> the Settings
     row says off; nothing is written (`remote/` under `Steam/userdata/<id>/<appid>/` does not
     change).
  4. Phase B: create a level on A, quit; it appears on B. Edit it on both offline -> the newer
     survives, the other is in the editor's backups on the machine that lost.

## Out of scope

- Steam Auto-Cloud (rejected above), and any mix of Auto-Cloud with the API.
- Cloud saves on any non-Steam channel (Google Play Saved Games, iCloud, RuStore). The seam is ready
  for them; each is its own plan.
- Syncing editor autosaves (`backups/`) or undo history.
- Syncing Workshop subscriptions - Steam owns them.
- A "Sync now" button, a cloud browser, or per-level opt-out.
- Any change to `UserSettings` (no bump in this plan).
- Moving `Graphics`/`Controls` out of `settings.json` - would be a bump and a migration; keeping them
  local on pull is enough.

## Execution status

2026-10-14. Steps 0.1 (author, Steamworks) and A1-B6 are done; the subsystem is described in
`Docs/Architecture/CLOUD_SAVES.md`, which replaced this plan's "Mechanism" section as the record.

**Done after the first pass:**

1. **0.2 - the spike** ran on the author's `WIN_STEAM_Debug gv1.3.0` build (launched with `-force-d3d11`;
   the D3D12 start-up failure of a development build is `Docs/TROUBLESHOOTING.md`, "Builds"). `/` is
   accepted, names are case-insensitive, `FileTime` is UTC. Two limits the plan did not know: a zero-byte
   write is refused, and a name over `CloudPaths.MaxNameLength` is listed cut short. Both are handled and
   recorded in `CLOUD_SAVES.md`, "Steam's own limits". The spike file is deleted.
2. **A deleted statistics file no longer comes back** (the author chose the three-way delete on
   2026-10-14, replacing A4's "never deletes"): `ClearAllAsync` and `DeleteLevelAsync` delete files and
   flush nothing, so a statistics file this side recorded and lost is now deleted on the other side when
   that side did not change since (`CloudSyncAction.DeleteCloud`/`DeleteLocal`); a delete loses to new
   play. Settings and the library still never delete.

**Hand checks:** the author ran the checks in Verification on 2026-10-14 and reported every one
passing. Before them Steam Cloud had to be ticked in the game's own Steam properties: the account the
spike ran under reported `IsCloudEnabledForApp` false. Left for release: "developers only" OFF in
Steamworks (`CLOUD_SAVES.md`, "Steamworks").

**Absorbed corrections** (facts that differed from the plan; nothing changes what is built):

- `InitializeSteam` runs BEFORE `LoadSettings`, not after; it is awaited by `RootEntryPoint` right
  before the reconcile, which runs after both loads and after `Boot`.
- `DocumentWritten` is raised by `Save`, `SaveBlocking` and `SaveAtomic` (`WriteAtomic` is static).
  Level and library writes raise nothing, so they leave the machine at the final push
  (`CloudSyncEngine.PushAll`) and at the next reconcile.
- `InMemoryCloudStore` lives in `Services.Root.Tests` (its user); `Services.Root.Tests` does not
  reference `Services.Shared.Tests`. `CloudManifestTests` is at the SDK's flat `Tests/` root, the
  models at `Models/`. No Roslyn rebuild was needed: nothing under `Roslyn/` changed.
- The decisions are split out of the service so they test over a temp folder:
  `CloudSyncEngine` (files) and `CloudLevelSync` (levels); `StatisticsStore` cannot be pointed at one.
- `CloudSyncState` keeps TWO hashes per name (local, cloud): a pulled settings file is rewritten with
  this machine's `Graphics`/`Controls`, so the sides legitimately differ after a sync. Settings are
  hashed without those two sections, so a screen-only change never outranks another machine's newer
  language.
- `ICloudStore` gained `State` (the Settings row's three states) and `Closing` (the final push hook,
  `SteamRuntime.BeforeShutdown` behind it).
- `EditorService.Delete` records a tombstone too: it is the other way a level is deleted.
- Suppressed saves sync nothing in either direction, not only "push nothing": a pull is a write.

**Measured:** Pinpoint assemblies after A8 and after B5 (`Services.Shared.Tests`,
`Services.Root.Tests`, `BH.SDK.Tests`, plus `Core.Tests` and `Services.GameEditor.Tests`, whose code
changed): 5814/5814; `Shared.Tests` + `Services.Shared.Tests` + `Services.Root.Tests` after the
last edits: 2325/2325; the SDK headless: 2169/2169. `Specifics.Steam` under the throwaway csproj: zero
errors.

After the three-way statistics delete and the Steam limits (unity-mcp was down for that pass):
`Services.Shared`, and `Services.Root` with every cloud test, compile with zero errors under throwaway
csprojs over `Library/ScriptAssemblies`; the author ran the suite in the Editor and reported every test
passing (the run wrote no `TestResults.xml`, so no numbers are recorded here).
