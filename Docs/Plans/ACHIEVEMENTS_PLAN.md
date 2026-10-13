# Achievements - implementation plan

Date: 2026-10-13. Planned against gv 1.1.x. **Not executed. The four decisions marked "confirmed"
below were made by the author on 2026-10-13; the catalog in "The first catalog" is a PROPOSAL the
author confirms or edits before step A1.**

**Goal:** every build has achievements - one catalog shipped inside the build, unlocked from the
player's own statistics, kept in `stats/achievements.json`, shown on a new screen opened from the
main menu, grouped; the `*_STEAM` builds mirror every unlock to Steam achievements and the
`ANDROID_GOOGLEPLAY` build to Play Games Services, and on those two the platform's record wins.

## Context

- Nothing exists yet. `GameStatistics.cs` carries a TODO saying achievements would be "a ninth
  group"; this plan does NOT do that (see "Storage" below) and removes the TODO and the matching
  entry in `Docs/TODO-TRIAGE.md` ("Achievements").
- Everything an achievement needs to know is already counted: `GameStatistics` (profile, screens,
  totals, streaks, avatar, editor, devices, tutorial) and each `LevelStatistics` (`Records` keyed by
  `RunProfile`, `Attempts`, `BestProgress`, `Editor`). **The first catalog uses existing fields
  only**, so no statistics model changes and no generation bump (Rule 11). An achievement that needs
  a counter that does not exist yet is a separate change with its own bump.
- Channels (`GameDistributionChannel`): `Independent` (the FREE builds), `Steam`, `GooglePlay`,
  `AppStore`, `RuStore`, `VkPlay`. Only Steam and Google Play get a platform mirror here; every other
  channel is local only, through the same code path as FREE.
- Integrations live in `Assets/Code/Specifics/` and reach down only through a static delegate owned
  by `Services.Shared` (`Docs/Architecture/SPECIFICS_LAYER.md`, `Assets/Code/Specifics/CLAUDE.md`).
- **Depends on `GOOGLE_PLAY_INTEGRATION_PLAN.md`** for Phase C only: that plan creates
  `Specifics.GooglePlay`, the gated `GooglePlay.androidlib` module and `PlayTaskListener`. Phases A
  and B do not wait for it.
- **Interlocks with `STEAM_CLOUD_PLAN.md`** (not executed either): `stats/achievements.json` lies
  under `stats/`, which that plan syncs. Whichever plan runs second carries the step that makes the
  cloud merge the file by union (step A12 here; the cloud plan's A4/A7 already name it).

### Decisions

| Question | Decision |
|---|---|
| Where the list comes from (confirmed) | **One catalog shipped inside the build**, each entry optionally limited to some channels. The screen shows exactly this build's catalog; an unlock in the file whose id this build does not know is neither shown nor deleted |
| Local vs platform (confirmed) | **On Steam / Google Play the platform's record has priority over the local file**: an achievement the platform has unlocked is unlocked locally with the platform's date; a local unlock the platform lacks is dropped and re-derived (step B4), which pushes it back if its condition still holds |
| Which levels count (confirmed) | **Any level except the player's own.** "Own" = `LevelStatistics.Editor.HasValue` (opened in the editor on this device). Bundled levels (`StreamingAssets/levels/`) and Workshop/imported levels count |
| Which runs count | A **fair** run: `Bot == None`, `!NoCollision`, `SpeedCenti >= 100`, `LifeCount != 0` (Zen is immortal), and `MayRecord()` (an editor run sets no record already). Checkpoints are allowed unless the achievement says otherwise. The source is `Records` - a record is a run that counted |
| Tamper protection (confirmed) | **None in the file: an achievement is DERIVED from statistics.** The file only remembers WHEN each one unlocked. Editing it to add an id unlocks nothing the next evaluation would not; on Steam/GP the platform is the authority anyway |
| Retroactive (confirmed) | **Yes.** The first evaluation after the update runs the catalog over the existing statistics; the unlock date is the moment of that evaluation |
| Relocking | Never, locally. "Clear statistics" (Settings > Other) keeps the unlocks |
| Progress on the platforms | Unlock only. Progress bars are drawn by our own screen from the metric; no Steam stats, no GP incremental achievements (both would duplicate a counter the game already owns, and both need console setup per achievement) |
| Unlock notification | Steam's overlay and Play Games show their own banner. Our own toast is shown only where no platform mirror is active (FREE, RuStore, VK Play, App Store, and Steam/GP when the platform is unavailable) |
| Points | Catalog carries `points` for Play Games (required there, multiples of 5, total at most 1000); Steam ignores them; our screen does not show them |

### Storage

- **`stats/achievements.json`** - a wholly new SDK model, `AchievementsRecord`, its own
  `ModelDomains` entry. **Not a bump** (Rule 11, second paragraph; precedent `ProfileManifest`):
  it intersects no existing model. Holds `Unlocked: List<AchievementUnlock>` (`Id` string,
  `UnlockedUtc`). Nothing else - progress is derived, never stored.
- Rejected: a ninth `GameStatistics` group. It would be a bump of `GameStatistics` for no gain, and
  `StatisticsMerge`'s "max per counter" does not describe "a set of ids".
- `StatisticsStore.ListStoredLevels` skips the file already (its name is not a Guid); the orphan
  sweep and `ClearAllAsync` must be checked to do the same (step A6).

### The catalog format

The catalog is a folder, the same shape as a level - plain files, readable by the SDK, the future
site and third-party tools:

```
Assets/StreamingAssets/achievements/
  catalog.json          AchievementCatalog (SDK model, own ModelDomains entry, not a bump)
  icons/<id>.png        512x512 PNG, transparent background, one per achievement
```

`AchievementCatalog`: `Groups: List<AchievementGroup>` (`Id`, `Order`) and
`Achievements: List<AchievementDefinition>`:

| Member | Meaning |
|---|---|
| `Id` | snake_case, `[a-z0-9_]`, unique, **never renamed once shipped**. It IS the Steam API name |
| `Group` | an `AchievementGroup.Id` |
| `Order` | position inside the group |
| `Metric` | a name from `AchievementMetrics` (below) |
| `Threshold` | the value the metric must reach (`long`) |
| `Level` | optional `LevelId`, only for `level_cleared` |
| `Hidden` | shown as "secret" until unlocked |
| `Channels` | optional list of `GameDistributionChannel` names; empty = every channel |
| `GooglePlayId` | the `CgkI...` id Play Console generates; empty = not mirrored there |
| `Points` | Play Games points |

Text is NOT in the catalog: it goes through the ordinary string pipeline as
`achievement_<id>`, `achievement_<id>_desc`, `achievement_group_<group>` (the
`localization-sync` skill, every shipped language). Keys of the two SDK models follow
`Docs/NAMING.md` - both are single-instance documents, so full snake_case names in `Names.cs`.

Why StreamingAssets and not Addressables: no `.asset` edits (Rule 1), the folder is exactly what an
outside tool reads, and `BasePathType.StreamingAssets` is already a loader path (`PathUtils`), Android
included. Icons decode through the existing texture loading (`Docs/Architecture/TEXTURE_LOADING.md`).

### Metrics

`AchievementMetrics` - a closed set of named, pure functions over `AchievementFacts` (a snapshot
built from `GameStatistics` plus one `LevelFacts` per stored level). Adding a metric is code;
adding an achievement over an existing metric is data only.

| Metric | Value |
|---|---|
| `fair_clears` | levels, not own, with a fair record at `Progress >= 1` |
| `flawless_clears` | ... whose fair record has `Hits == 0` |
| `one_life_clears` | ... with a fair record under `LifeCount == 1 && !UseCheckpoints` |
| `fast_clears` | ... with a fair record under `SpeedCenti >= 150` |
| `zen_clears` | levels, not own, cleared under `LifeCount == 0` (no other fairness filter relaxed) |
| `level_cleared` | 1 if `Level` has a fair record at `Progress >= 1` (own-level rule does not apply: only bundled ids are used) |
| `near_misses` | levels, not own, never cleared fairly, with a fair record at `Progress >= 0.99` |
| `stubborn_clear` | the most `Attempts` any fairly cleared, not own, level has |
| `level_attempts_max` | the most `Attempts` on any not own level |
| `total_deaths`, `longest_clear_streak`, `total_dashes`, `distance_moved` | the `GameStatistics` fields of those names |
| `game_hours`, `editor_hours` | `Screens.GameSeconds` / `EditorSeconds`, whole hours |
| `devices_used` | count of `Devices.*Seconds >= 60` |
| `tutorial_completions`, `levels_created`, `objects_created`, `generators_run` | the fields of those names |

`LevelFacts` holds only `LevelId`, `IsOwn`, `Attempts` and the per-profile record summaries the
metrics read - never a whole `LevelStatistics`, so the scan does not pin every level in memory.

## The first catalog (PROPOSAL - the author confirms or edits)

Numbers are data in `catalog.json`; retuning one later is not a bump. Ids not listed in `Channels`
are on every channel. Points sum to 1000.

| Group | Id | Metric >= threshold | Hidden | Points |
|---|---|---|---|---|
| first_steps | `tutorial_done` | `tutorial_completions` 1 | | 10 |
| first_steps | `first_clear` | `fair_clears` 1 | | 10 |
| first_steps | `demo_clear` | `level_cleared` 1, Level = the `new-zero-demo` id | | 20 |
| first_steps | `two_devices` | `devices_used` 2 | | 10 |
| clears | `clears_5` | `fair_clears` 5 | | 20 |
| clears | `clears_25` | `fair_clears` 25 | | 40 |
| clears | `clears_100` | `fair_clears` 100 | | 80 |
| clears | `clears_250` | `fair_clears` 250 | | 120 |
| mastery | `flawless_1` | `flawless_clears` 1 | | 30 |
| mastery | `flawless_10` | `flawless_clears` 10 | | 70 |
| mastery | `one_life_1` | `one_life_clears` 1 | | 30 |
| mastery | `one_life_10` | `one_life_clears` 10 | | 70 |
| mastery | `fast_clear` | `fast_clears` 1 | | 40 |
| persistence | `deaths_100` | `total_deaths` 100 | | 10 |
| persistence | `deaths_1000` | `total_deaths` 1000 | | 20 |
| persistence | `deaths_10000` | `total_deaths` 10000 | | 40 |
| persistence | `stubborn` | `stubborn_clear` 50 | | 30 |
| persistence | `streak_5` | `longest_clear_streak` 5 | | 20 |
| persistence | `streak_20` | `longest_clear_streak` 20 | | 50 |
| persistence | `hours_10` | `game_hours` 10 | | 20 |
| persistence | `hours_100` | `game_hours` 100 | | 50 |
| avatar | `dashes_1000` | `total_dashes` 1000 | | 10 |
| avatar | `dashes_10000` | `total_dashes` 10000 | | 30 |
| avatar | `distance` | `distance_moved` (author sets the value after measuring a typical level's distance) | | 20 |
| creator | `first_level` | `levels_created` 1 | | 10 |
| creator | `levels_10` | `levels_created` 10 | | 30 |
| creator | `objects_1000` | `objects_created` 1000 | | 30 |
| creator | `generators_10` | `generators_run` 10 | | 20 |
| creator | `editor_hours_10` | `editor_hours` 10 | | 40 |
| secret | `so_close` | `near_misses` 1 | yes | 40 |
| secret | `zen_clear` | `zen_clears` 1 | yes | 20 |
| secret | `obsessed` | `level_attempts_max` 500 | yes | 50 |

Ideas that need a NEW counter (each a bump of `GameStatistics`, kept out of this plan): publish a
level to the Workshop, play a Workshop level, use every theme, clear a level made by a friend.

## Files

Created:

- SDK (`Assets/Plugins/BH.SDK/Models/Achievements/`): `AchievementCatalog.cs`,
  `AchievementGroup.cs`, `AchievementDefinition.cs`, `AchievementsRecord.cs`,
  `AchievementUnlock.cs`; tests `Assets/Plugins/BH.SDK/Tests/Models/AchievementModelsTests.cs`
- `Assets/StreamingAssets/achievements/catalog.json`, `icons/*.png` (icons: the author's art, step A2)
- `Assets/Code/Services/Shared/Achievements/` - `AchievementFacts.cs`, `LevelFacts.cs`,
  `AchievementMetrics.cs`, `AchievementEvaluator.cs`, `AchievementCatalogFilter.cs`,
  `AchievementReconcile.cs`, `IAchievementPlatform.cs`, `AchievementPlatformProvider.cs`,
  `CLAUDE.md` (the `new-claude-md` skill)
- `Assets/Code/Services/Shared/Tests/Achievements/` - `AchievementMetricsTests.cs`,
  `AchievementEvaluatorTests.cs`, `AchievementCatalogFilterTests.cs`, `AchievementReconcileTests.cs`,
  `AchievementCatalogFileTests.cs` (the shipped `catalog.json` itself), `FakeAchievementPlatform.cs`
- `Assets/Code/Services/Root/Services/AchievementsService.cs`
- `Assets/Code/Services/Root/ViewsUnmanaged/AchievementToastView.cs`
- `Assets/Code/Services/Menu/Views/AchievementsView.cs`, `AchievementRowFactory.cs`
- `Assets/UI Toolkit/UXML/Menu/AchievementsScreen.uxml`, `AchievementsStyle.uss`,
  `AchievementRow.uxml` (`.claude/rules/ui-toolkit.md` loads with them)
- `Assets/Code/Specifics/Steam/Achievements/` - `SteamAchievementPlatform.cs`,
  `SteamAchievementsInstaller.cs`
- `Assets/Code/Specifics/GooglePlay/Achievements/` - `PlayAchievementPlatform.cs`,
  `PlayAchievementsInstaller.cs` (Phase C)
- `Assets/Code/Services/Editor/Achievements/AchievementStoreExport.cs` - the menu item of step D1
- `Docs/Architecture/ACHIEVEMENTS.md`
- DocsPublic: an achievements page under `DocsPublic/<lang>/docs/1_game/` in every language present
  (`DocsPublic/CLAUDE.md` decides its number and the `values.yaml` rows)

Modified:

- `Assets/Plugins/BH.SDK/Models/Names.cs`, `ModelDomains`, `FileNames.cs` (`AchievementsFileName`)
- `Assets/Plugins/BH.SDK/Models/Statistics/GameStatistics.cs` - drop the TODO
- `Assets/Code/Services/Root/Services/StatisticsService.cs` - one event after `SubmitRun`
- `Assets/Code/Services/Root/Services/StatisticsStore.cs` - one event after a successful flush
- `Assets/Code/Services/Root/RootScope.cs`, `RootEntryPoint.cs`
- `Assets/Code/Services/Root/Services/ProfileTransfer/ProfileTransferService.cs` - union merge
- `Assets/Code/Services/Menu/MenuScope.cs`, `Assets/UI Toolkit/UXML/Menu/StartMenuScreen.uxml`
- `Assets/Code/Specifics/Steam/SteamRuntime.cs` only if B2 finds the stats need an explicit request
- the string table + every `DocsPublic/game/<lang>.yaml` (`localization-sync`)
- `Docs/TODO-TRIAGE.md`, `Assets/Code/Specifics/CLAUDE.md`, `Docs/Architecture/SPECIFICS_LAYER.md`,
  `Docs/Architecture/MENU_SCREEN.md`, `Assets/Code/Services/Menu/CLAUDE.md`, root `CLAUDE.md` (one map
  row), `Docs/Plans/STEAM_CLOUD_PLAN.md` or the cloud code (A12)
- By the author, Phase C: `Assets/Plugins/Android/GooglePlay.androidlib/build.gradle`,
  `AndroidManifest.xml`, `res/values/games-ids.xml`

## Steps

### Phase A - the local system (every build; FREE is complete after it)

A1. **Author confirms the catalog table** above (or edits it). The executor does not start A2 without
it.

A2. SDK models: read `Docs/NAMING.md` first. `AchievementCatalog`, `AchievementGroup`,
`AchievementDefinition`, `AchievementsRecord`, `AchievementUnlock`; two new `ModelDomains` entries;
`FileNames.AchievementsFileName = "achievements.json"`. `AchievementModelsTests`: round trip of each,
an unknown id survives a round trip. Run `roslyn-rebuild` after adding the models. Then `catalog.json`
from A1's table; icons: the author supplies `icons/<id>.png` - until then one placeholder PNG copied
under every id (the test in A5 checks every id has a file, not what it looks like).

A3. `AchievementFacts`, `LevelFacts`, `AchievementMetrics` + `AchievementMetricsTests`: one test per
metric, plus the fairness filter case by case (bot, no-collision, speed 99, Zen, own level each
exclude; checkpoints do not) and an editor-run statistics file contributes nothing.

A4. `AchievementEvaluator` - pure: `(catalog, facts, record, now) -> newly unlocked ids` and
`progress(id) -> (value, threshold)`. Never removes an unlock. Tests: threshold boundary, an unknown
metric name is reported once and skipped (never throws), idempotence (a second pass unlocks
nothing).

A5. `AchievementCatalogFilter` (channel filter, ordering by group `Order` then `Order`) +
`AchievementCatalogFileTests` over the SHIPPED `catalog.json`: ids unique and `[a-z0-9_]`, every
`Group` exists, every `Metric` is known, every id has `icons/<id>.png`, every id has the three string
keys in the English table, `Points` multiples of 5 summing to at most 1000, at most 200 entries
(Play Games' limit), `level_cleared` entries name a `LevelId` present in
`StreamingAssets/levels/index.json`.

A6. `AchievementsService` (`Services.Root`, registered in `RootScope`):
- Load `stats/achievements.json` (missing = empty) and the catalog (filtered for
  `BuildSpecifications.GetDistributionChannel()`).
- Build `AchievementFacts`: `GameStatistics` from `StatisticsStore.Global`; `LevelFacts` by reading
  every `StatisticsStore.ListStoredLevels()` file ONCE, off the main thread, without caching them in
  the store (use the store's deserializer). Then keep the `LevelFacts` table current from the
  `SubmitRun` event (re-read only that level).
- Evaluate at launch (this is the retroactive pass), after every `SubmitRun`, and after every
  statistics flush (catches the time and dash counters within `StatisticsRules.FlushSeconds`).
- New unlocks: written with `SaveAtomic` like the statistics, raise `Unlocked` (UniRx `Subject`),
  hand to the platform (Phase B/C).
- Gates: nothing written while `GameSavesService.Suppressed`.
- Check `LevelCacheCleanupService`'s orphan sweep and `StatisticsStore.ClearAllAsync` leave
  `achievements.json` alone; fix whichever does not.

A7. `StatisticsService` gains `IObservable<LevelId> RunSubmitted` (raised at the end of `SubmitRun`);
`StatisticsStore` gains `IObservable<Unit> Flushed`. Dispose both `Subject`s with the rest.

A8. Profile transfer: `ProfileTransferService` merges `achievements.json` as a union by id, earliest
`UnlockedUtc` wins - not through `StatisticsMerge` (the file name check at
`ProfileTransferService.cs` that recognizes `FileNames.StatisticsFileName` is where it branches).
Test beside the existing profile merge tests.

A9. The screen: `AchievementsView` in `Services.Menu`, opened by a new "Achievements" button in
`StartMenuScreen.uxml` (between Levels and Settings; icon: an existing vector sprite or the author's).
Layout: header with `unlocked / total` for this build; one section per group with its own
`n / m`; each row - icon (locked: the same icon at reduced opacity and desaturated through USS
`-unity-background-image-tint-color`), name, description, a progress bar while locked
(`value / threshold`, hidden for `Hidden`), the unlock date when unlocked. A hidden locked row shows
the `achievement_hidden` / `achievement_hidden_desc` strings and no icon. Back closes it
(`SubscribeCancelWindow`, as the other menu screens). Reads only `AchievementsService` - opens no
level file.

A10. `AchievementToastView` (unmanaged, root-registered like the other app-wide toasts): icon + name,
shown on `Unlocked` when `AchievementPlatformProvider.Platform` is null or not available. Several at
once queue.

A11. Strings: `achievement_<id>`, `achievement_<id>_desc` for every catalog entry,
`achievement_group_<group>`, the screen's own labels, `achievement_hidden(_desc)`,
`achievement_unlocked_toast` - every shipped language, through `localization-sync` (read
`Assets/Addressables/CLAUDE.md` first). Russian and English written here; the other languages follow
the procedure their localization plans used.

A12. Steam Cloud interlock: if `STEAM_CLOUD_PLAN.md` is still active, check its A4/A7 name
`stats/achievements.json` as a union merge (they do, as of this plan) and do nothing else. If it is
`_COMPLETED`, add the union rule to `CloudSyncPlanner`/`CloudSyncService` with a test case in
`CloudSyncServiceTests` (two machines, different unlocks -> both have both).

A13. Docs: `Docs/Architecture/ACHIEVEMENTS.md` (decisions table, the fairness rule, why derived,
why not a statistics group, the catalog format, the platform priority rule); the `CLAUDE.md` of
`Services/Shared/Achievements/`; map rows in the root `CLAUDE.md` and `Docs/Architecture/MENU_SCREEN.md`;
drop the TODO in `GameStatistics.cs` and its `TODO-TRIAGE.md` entry; DocsPublic page (what counts as
a fair clear, that own levels do not count, where the file is) in every language.

### Phase B - Steam

B1. Seam in `Services.Shared/Achievements/`: `IAchievementPlatform` - `bool IsAvailable`,
`UniTask<IReadOnlyList<RemoteAchievement>> LoadAsync(CancellationToken)` (`Id`, `Unlocked`,
`UnlockedUtc`), `void Unlock(AchievementDefinition definition)`; `AchievementPlatformProvider.Platform`
static, null = no platform. The platform maps the definition to its own id (Steam: `Id`; Play:
`GooglePlayId`).

B2. `SteamAchievementPlatform` over Facepunch `SteamUserStats` (`Achievements`, `Achievement.State`,
`UnlockTime`, `Trigger()`, `StoreStats()`); `IsAvailable` = `SteamRuntime.IsRunning`. Check by
reflection on the vendored `Facepunch.Steamworks` dll whether current stats must be requested before
`Achievements` is valid; if yes, request once after `InitializeSteam`. `SteamAchievementsInstaller`:
`BeforeSceneLoad` sets the provider, `SubsystemRegistration` resets it. Compile-check `Specifics.Steam`
with the recipe in `STEAM_INTEGRATION.md`.

B3. `AchievementReconcile` - pure: `(catalog, local record, remote list) -> (record to keep, ids to
push)`: remote-unlocked -> local unlocked with the remote date; local-only -> dropped from the record
(the following evaluation re-derives it and pushes it if its condition holds); catalog ids absent on
the platform are left local-only and reported once (an id not created in Steamworks). Tests over
`FakeAchievementPlatform` for each case, idempotence included.

B4. `AchievementsService`: after `InitializeSteam` (and after the cloud reconcile, if that plan has
landed), `LoadAsync` -> `AchievementReconcile` -> evaluate -> push every derived unlock the platform
lacks. Afterwards every new unlock is pushed at once. An unavailable platform makes the service
behave as FREE for the session.

B5. **Author, in Steamworks** (Stats & Achievements): one achievement per catalog entry whose
`Channels` allow Steam, API name = `Id`, icons from D1, names and descriptions from D1's VDF. Publish.

### Phase C - Google Play (after `GOOGLE_PLAY_INTEGRATION_PLAN.md` is completed)

C1. **Author**: Play Console > Play Games Services: create the game project, link the app, create
the achievements (D1's export), copy each generated id into `GooglePlayId` in `catalog.json`. In
`GooglePlay.androidlib`: add `com.google.android.gms:play-services-games-v2` to `build.gradle`,
`res/values/games-ids.xml` with `game_services_project_id`, and in `AndroidManifest.xml` the
`com.google.android.gms.games.APP_ID` meta-data pointing at it. The executor checks these exist and
stops if they do not.

C2. `PlayAchievementPlatform` over JNI, the same way the Play plan reaches review/update: initialize
`PlayGamesSdk` once, `PlayGames.getGamesSignInClient(activity).isAuthenticated()` decides
`IsAvailable`, `getAchievementsClient(activity).load(false)` for `LoadAsync` (state
`STATE_UNLOCKED`, `getLastUpdatedTimestamp`), `unlock(id)` for `Unlock`. Results through
`PlayTaskListener`. Keep rules for R8 in the module's consumer rules. Installer as in B2, gated with
the rest of `Specifics.GooglePlay`.

C3. No new service code: B4 already does reconcile and push for any provider. An entry with an empty
`GooglePlayId` is local-only on Play.

### Phase D - store export (helps B5 and C1)

D1. `Tools/Achievements/Export Store Kit` (Editor menu, `Services.Editor`): writes to a folder outside
`Assets/` - Steam: `steam/<id>.png` and `steam/<id>_locked.png` (256x256, the locked one desaturated)
and `steam/achievements_loc.vdf` (every shipped language from the string table, Steamworks'
localization upload format); Play: `play/<id>.png` (512x512) and a CSV of id/name/description/points
per language. The executor checks in Play Console whether achievements import from a file is still
offered; if not, the CSV is a reference for manual entry and the plan's status line says so.

## Verification

- Every step: Pinpoint mode of `Docs/TESTING.md` over the tests it created. After A8, B3: Pinpoint
  assemblies (`Services.Shared.Tests`, `Services.Root.Tests`, `BH.SDK.Tests`). Report real numbers.
- After B2 and C2: the throwaway-csproj compile check, zero errors.
- A6 scan cost: log the time of the launch scan once on the author's own profile and record it in
  `ACHIEVEMENTS.md`; above one second on a phone means the scan moves behind the first frame of the
  menu, not that the design changes.
- By hand, the author:
  1. FREE (or the Editor): launch on an existing profile -> menu > Achievements lists the catalog
     grouped, with `first_clear` etc. already unlocked retroactively and toasts for them; dates set.
  2. Clear an own level fairly -> `fair_clears` does not move. Clear the demo level with a bot ->
     nothing. Clear it fairly -> `demo_clear` toast, row unlocked.
  3. Delete `stats/achievements.json`, relaunch -> everything derivable comes back.
  4. Steam (`WIN_STEAM_Release`, a test account): achievements appear in the Steam overlay; reset
     them with `achievement_clear <appid> <id>` in the Steam console (`steam://open/console`) ->
     next launch the local row relocks and immediately unlocks again (condition still holds).
  5. Google Play (internal testing track): unlock -> Play Games banner; the Play Games profile lists
     it.

## Out of scope

- New statistics counters for new kinds of achievements (each is a `GameStatistics` bump).
- Steam stats, GP incremental achievements, leaderboards.
- Game Center (App Store), RuStore and VK Play platform mirrors - the seam is ready, each is its own
  plan.
- Achievements authored by levels (a level granting its own achievement).
- Cryptographic protection of any file.
- An in-game setting to hide achievements or toasts (a bool in `UserSettings` is a bump).
