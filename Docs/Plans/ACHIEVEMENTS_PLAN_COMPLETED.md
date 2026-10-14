# Achievements - implementation plan

Date: 2026-10-13. Planned against gv 1.1.x. **Executed on 2026-10-14 - every executor step; what is left
is console work only the store accounts can do (see "Execution record" at the end). Every decision in the table below was
confirmed by the author on 2026-10-13. The catalog in "The first catalog" is the author's confirmed
list; thresholds and points may still be retuned in code at any time (not a bump).**

**Goal:** every build has achievements - a catalog written in C# and compiled into the build,
unlocked from the player's own statistics, kept in `stats/achievements.json`, shown grouped on a new
screen opened from the main menu; the `*_STEAM` builds mirror every unlock to Steam achievements and
the `ANDROID_GOOGLEPLAY` build to Play Games Services, and on those two the platform's record wins.

## Context

- Nothing exists yet. `GameStatistics.cs` carries a TODO saying achievements would be "a ninth
  group"; this plan does NOT do that (see "Storage") and removes the TODO and the matching entry in
  `Docs/TODO-TRIAGE.md` ("Achievements").
- Everything an achievement needs is already counted: `GameStatistics` (profile, screens, totals,
  streaks, avatar, editor, devices, tutorial) and each `LevelStatistics` (`Records` keyed by
  `RunProfile`, `Attempts`, `Editor`). **The first catalog reads existing fields only**, so no
  statistics model changes and no generation bump (Rule 11). An achievement that needs a counter that
  does not exist yet is a separate change with its own bump.
- Channels (`GameDistributionChannel`): `Independent` (the FREE builds), `Steam`, `GooglePlay`,
  `AppStore`, `RuStore`, `VkPlay`. Only Steam and Google Play get a platform mirror here; every other
  channel is local only, through the same code path as FREE.
- Integrations live in `Assets/Code/Specifics/` and reach down only through a static delegate owned
  by `Services.Shared` (`Docs/Architecture/SPECIFICS_LAYER.md`, `Assets/Code/Specifics/CLAUDE.md`).
- **Depends on `GOOGLE_PLAY_INTEGRATION_PLAN_COMPLETED.md`** for Phase C only: that plan creates
  `Specifics.GooglePlay`, the gated `GooglePlay.androidlib` module and `PlayTaskListener`. Phases A,
  B and D do not wait for it.
- **Interlocks with `STEAM_CLOUD_PLAN_COMPLETED.md`** (executed 2026-10-14): `stats/achievements.json`
  lies under `stats/`, which that plan syncs. The cloud plan landed first, so step A12 here adds the
  union rule.

### Decisions (confirmed by the author, 2026-10-13)

| Question | Decision |
|---|---|
| Where the list comes from | **One catalog compiled into the build** (C#), each entry optionally limited to some channels. The screen shows exactly this build's catalog; an unlock in the file whose id this build does not know is neither shown nor deleted |
| Local vs platform | **On Steam / Google Play the platform's record has priority over the local file**: an achievement the platform has unlocked is unlocked locally with the platform's date; a local unlock the platform lacks is dropped and re-derived (step B4), which pushes it back if its condition still holds |
| Which levels count | **Any level except the player's own.** "Own" = `LevelStatistics.Editor.HasValue` (opened in the editor on this device). Bundled levels (`StreamingAssets/levels/`) and Workshop/imported levels count |
| Which runs count | A **fair** run: `Bot == None`, `!NoCollision`, `SpeedCenti >= 100`, `LifeCount != 0` (Zen is immortal). Editor runs set no record already (`GameStatisticsService.MayRecord`). Checkpoints are allowed unless the achievement says otherwise. The source is `Records` - a record is a run that counted |
| Tamper protection | **None in the file: an achievement is DERIVED from statistics.** The file only remembers WHEN each one unlocked. Adding an id by hand unlocks nothing the next evaluation would not; on Steam/GP the platform is the authority anyway |
| Retroactive | **Yes.** The first evaluation after the update runs the catalog over the existing statistics; the unlock date is the moment of that evaluation |
| Catalog storage | **C#** (`AchievementCatalog`, static). Compile-checked metrics and groups (enums), no SDK model, no runtime parsing, editable as text (Rule 1). The universal JSON form is an OUTPUT of the export tool (D1), for the site and outside tools |
| Icons | **A ScriptableObject `AchievementIconSet`: a list of `(Id, Sprite)` pairs** - plain Unity references. The sprites live in one Sprite Atlas. The catalog never names a file |
| Relocking | Never, locally. "Clear statistics" (Settings > Other) keeps the unlocks |
| Progress on the platforms | Unlock only. Progress bars are drawn by our own screen from the metric; no Steam stats, no GP incremental achievements (both duplicate a counter the game already owns and need console setup per entry) |
| Unlock notification | Steam's overlay and Play Games show their own banner. Our own toast is shown only where no platform mirror is active (FREE, RuStore, VK Play, App Store, and Steam/GP when the platform is unavailable) |
| Points | Each entry carries `Points` for Play Games (required there, multiples of 5, total at most 1000); Steam ignores them; our screen does not show them |

### Storage of the player's data

- **`stats/achievements.json`** - a wholly new SDK model, `AchievementsRecord`, its own
  `ModelDomains` entry. **Not a bump** (Rule 11, second paragraph; precedent `ProfileManifest`): it
  intersects no existing model. Holds `Unlocked: List<AchievementUnlock>` (`Id` string,
  `UnlockedUtc`). Nothing else - progress is derived, never stored. Keys per `Docs/NAMING.md`
  (single-instance document: full snake_case in `Names.cs`).
- Rejected: a ninth `GameStatistics` group - a bump for no gain, and `StatisticsMerge`'s "max per
  counter" does not describe "a set of ids".
- `StatisticsStore.ListStoredLevels` already skips the file (its name is not a Guid); the orphan
  sweep and `ClearAllAsync` are checked in step A6.

### The catalog in code

`Assets/Code/Services/Shared/Achievements/`:

```csharp
public enum AchievementGroup : byte { FirstSteps, Clears, Mastery, Persistence, Avatar, Creator, Secret }

public enum AchievementMetric : byte { FairClears, FlawlessClears, /* ... the table below */ }

public sealed class AchievementDefinition
{
    public string Id { get; }                 // [a-z0-9_], never renamed once shipped; IS the Steam API name
    public AchievementGroup Group { get; }
    public AchievementMetric Metric { get; }
    public long Threshold { get; }
    public bool Hidden { get; }
    public GameDistributionChannel[] Channels { get; } // null = every channel
    public string GooglePlayId { get; }        // the CgkI... id from Play Console; null = not mirrored
    public int Points { get; }
}

public static class AchievementCatalog
{
    public static readonly IReadOnlyList<AchievementDefinition> All = new AchievementDefinition[] { ... };
}
```

- Group order on screen = `AchievementGroup` declaration order; order inside a group = order in
  `All`. No separate order field.
- Text is not in the catalog: string keys `achievement_<id>`, `achievement_<id>_desc`,
  `achievement_group_<group snake_case>` through the ordinary string pipeline.
- Changing a threshold, points or adding an entry is an ordinary code change, never a bump. Renaming
  or removing a shipped `Id` is forbidden (Steam and Play key by it, players' files hold it).

### Icons

- Source art: `Assets/Art/Sprites/Achievements/<id>.png`, 512x512, transparent background, imported
  as Sprite (Single). Plus `hidden.png` (the "secret" icon).
- `Assets/Art/Sprites/Achievements/Achievements.spriteatlasv2` - one Sprite Atlas over that folder,
  so the whole screen draws from one texture.
- `AchievementIconSet : ScriptableObject` (`Services.Shared/Achievements/`):
  `[Serializable] struct Entry { string Id; Sprite Icon; }`, `List<Entry> _entries`,
  `Sprite _hidden`; `bool TryGet(string id, out Sprite icon)` over a dictionary built on first use.
  Asset: `Assets/Settings/Achievements/AchievementIcons.asset`.
- Referenced from `RootScope` (`[SerializeField] AchievementIconSet _achievementIcons`, registered
  as an instance), used by the screen and the toast through `Background.FromSprite`.
- A test (A5) loads the asset through `AssetDatabase` and checks every catalog id has exactly one
  entry with a non-null sprite and no entry names an unknown id.

### Metrics

`AchievementMetrics.Evaluate(AchievementMetric, AchievementFacts) -> long` - pure functions over
`AchievementFacts` (a snapshot built from `GameStatistics` plus one `LevelFacts` per stored level).
Adding a metric is code in this one switch plus a test.

| Metric | Value |
|---|---|
| `FairClears` | levels, not own, with a fair record at `Progress >= 1` |
| `FlawlessClears` | ... whose fair record has `Hits == 0` |
| `OneLifeClears` | ... with a fair record under `LifeCount == 1 && !UseCheckpoints` |
| `FastClears` | ... with a fair record under `SpeedCenti >= 150` |
| `ZenClears` | levels, not own, cleared under `LifeCount == 0` (no other fairness filter relaxed) |
| `OwnClears` | levels that ARE own, with a fair record at `Progress >= 1` (the author testing from the menu) |
| `NearMisses` | levels, not own, never cleared fairly, with a fair record at `Progress >= 0.99` |
| `StubbornClear` | the most `Attempts` any fairly cleared, not own, level has |
| `LevelAttemptsMax` | the most `Attempts` on any not own level |
| `TotalDeaths`, `LongestClearStreak`, `TotalDashes`, `DistanceMoved` | the `GameStatistics` fields of those names |
| `GameHours`, `EditorHours` | `Screens.GameSeconds` / `EditorSeconds`, whole hours |
| `DevicesUsed` | count of `Devices.*Seconds >= 60` |
| `TutorialCompletions`, `LevelsCreated`, `LevelsDeleted`, `ObjectsCreated`, `OperationsExecuted` | the `GameStatistics` fields of those names (`Tutorial.Completions`, `Editor.*`) |
| `LevelSavesMax` | the most `Editor.Saves` (explicit saves, autosaves excluded) on any one level |
| `LevelEditHoursMax` | the most `Editor.TotalEditSeconds` on any one level, whole hours |

`LevelFacts` holds only `LevelId`, `IsOwn`, `Attempts`, `Editor.Saves`, `Editor.TotalEditSeconds` and
the per-profile record summaries the metrics read - never a whole `LevelStatistics`, so the scan
does not pin every level in memory.

## The first catalog

No entry has `Channels` set (every entry on every channel). Points sum to 1000.

| Group | Id | Metric >= threshold | Hidden | Points |
|---|---|---|---|---|
| FirstSteps | `tutorial_done` | `TutorialCompletions` 1 | | 10 |
| FirstSteps | `first_clear` | `FairClears` 1 | | 10 |
| FirstSteps | `two_devices` | `DevicesUsed` 2 | | 10 |
| Clears | `clears_5` | `FairClears` 5 | | 15 |
| Clears | `clears_25` | `FairClears` 25 | | 30 |
| Clears | `clears_100` | `FairClears` 100 | | 60 |
| Clears | `clears_250` | `FairClears` 250 | | 70 |
| Mastery | `flawless_1` | `FlawlessClears` 1 | | 25 |
| Mastery | `flawless_10` | `FlawlessClears` 10 | | 50 |
| Mastery | `one_life_1` | `OneLifeClears` 1 | | 25 |
| Mastery | `one_life_10` | `OneLifeClears` 10 | | 50 |
| Mastery | `fast_clear` | `FastClears` 1 | | 30 |
| Persistence | `deaths_100` | `TotalDeaths` 100 | | 5 |
| Persistence | `deaths_1000` | `TotalDeaths` 1000 | | 15 |
| Persistence | `deaths_10000` | `TotalDeaths` 10000 | | 30 |
| Persistence | `stubborn` | `StubbornClear` 50 | | 25 |
| Persistence | `streak_5` | `LongestClearStreak` 5 | | 15 |
| Persistence | `streak_20` | `LongestClearStreak` 20 | | 40 |
| Persistence | `hours_10` | `GameHours` 10 | | 15 |
| Persistence | `hours_100` | `GameHours` 100 | | 40 |
| Avatar | `dashes_1000` | `TotalDashes` 1000 | | 10 |
| Avatar | `dashes_10000` | `TotalDashes` 10000 | | 25 |
| Avatar | `distance` | `DistanceMoved` - the author sets the value after measuring a typical level's distance; until then the entry is written with the threshold `0` and A5's test fails on it | | 15 |
| Creator | `first_level` | `LevelsCreated` 1 | | 10 |
| Creator | `author_test` | `OwnClears` 1 | | 15 |
| Creator | `levels_10` | `LevelsCreated` 10 | | 20 |
| Creator | `levels_50` | `LevelsCreated` 50 | | 40 |
| Creator | `objects_1000` | `ObjectsCreated` 1000 | | 15 |
| Creator | `objects_10000` | `ObjectsCreated` 10000 | | 35 |
| Creator | `operations_1000` | `OperationsExecuted` 1000 | | 10 |
| Creator | `operations_10000` | `OperationsExecuted` 10000 | | 30 |
| Creator | `polisher` | `LevelSavesMax` 50 | | 20 |
| Creator | `level_marathon` | `LevelEditHoursMax` 10 | | 30 |
| Creator | `editor_hours_10` | `EditorHours` 10 | | 20 |
| Creator | `editor_hours_50` | `EditorHours` 50 | | 40 |
| Secret | `so_close` | `NearMisses` 1 | yes | 30 |
| Secret | `zen_clear` | `ZenClears` 1 | yes | 15 |
| Secret | `obsessed` | `LevelAttemptsMax` 500 | yes | 35 |
| Secret | `perfectionist` | `LevelsDeleted` 10 | yes | 15 |

Ideas that need a NEW counter (each a bump of `GameStatistics`, kept out of this plan): publish a
level to the Workshop, play a Workshop level, use every theme, clear a level made by a friend.

## Who does what

- **The author creates the assets** (`.claude/rules/unity-assets.md`: creating an asset needs
  permission): the sprites, the Sprite Atlas, `AchievementIcons.asset`, and wires it into the scene's
  `RootScope`. Alternatively the author grants the executor permission to do it through `unity-mcp`
  (step A2 says which); without either, the executor writes all code and stops before A2's asset part.
- **The author fills the icon set** by running `Tools/Achievements/Fill Icon Set` (A2) - running a
  menu item is an editor mutation (`.claude/rules/mcp-usage.md`).
- **The author configures Steamworks (B5) and Play Console + `GooglePlay.androidlib` (C1).**

## Files

Created:

- SDK (`Assets/Plugins/BH.SDK/Models/Achievements/`): `AchievementsRecord.cs`, `AchievementUnlock.cs`;
  test `Assets/Plugins/BH.SDK/Tests/Models/AchievementsRecordTests.cs`
- `Assets/Code/Services/Shared/Achievements/` - `AchievementGroup.cs`, `AchievementMetric.cs`,
  `AchievementDefinition.cs`, `AchievementCatalog.cs`, `AchievementIconSet.cs`, `AchievementFacts.cs`,
  `LevelFacts.cs`, `AchievementMetrics.cs`, `AchievementEvaluator.cs`, `AchievementCatalogFilter.cs`,
  `AchievementReconcile.cs`, `IAchievementPlatform.cs`, `RemoteAchievement.cs`,
  `AchievementPlatformProvider.cs`, `CLAUDE.md` (the `new-claude-md` skill)
- `Assets/Code/Services/Shared/Tests/Achievements/` - `AchievementCatalogTests.cs`,
  `AchievementIconSetTests.cs`, `AchievementMetricsTests.cs`, `AchievementEvaluatorTests.cs`,
  `AchievementCatalogFilterTests.cs`, `AchievementReconcileTests.cs`, `FakeAchievementPlatform.cs`
  (with the folder's `Metadata.cs` if `Tests/` has none at that level - `.claude/rules/tests.md`)
- `Assets/Code/Services/Root/Services/AchievementsService.cs`
- `Assets/Code/Services/Root/ViewsUnmanaged/AchievementToastView.cs`
- `Assets/Code/Services/Menu/Views/AchievementsView.cs`, `AchievementRowFactory.cs`
- `Assets/UI Toolkit/UXML/Menu/AchievementsScreen.uxml`, `AchievementsStyle.uss`,
  `AchievementRow.uxml` (`.claude/rules/ui-toolkit.md` loads with them)
- `Assets/Code/Services/Editor/Achievements/AchievementIconSetFiller.cs` (A2),
  `AchievementStoreExport.cs` (D1)
- `Assets/Code/Specifics/Steam/Achievements/` - `SteamAchievementPlatform.cs`,
  `SteamAchievementsInstaller.cs`
- `Assets/Code/Specifics/GooglePlay/Achievements/` - `PlayAchievementPlatform.cs`,
  `PlayAchievementsInstaller.cs` (Phase C)
- `Docs/Architecture/ACHIEVEMENTS.md`
- DocsPublic: an achievements page under `DocsPublic/<lang>/docs/1_game/` in every language present
  (`DocsPublic/CLAUDE.md` decides its number and any `values.yaml` rows)
- By the author (or by the executor with permission): `Assets/Art/Sprites/Achievements/*.png`,
  `Achievements.spriteatlasv2`, `Assets/Settings/Achievements/AchievementIcons.asset`

Modified:

- `Assets/Plugins/BH.SDK/Models/Names.cs`, `ModelDomains`, `FileNames.cs` (`AchievementsFileName`)
- `Assets/Plugins/BH.SDK/Models/Statistics/GameStatistics.cs` - drop the TODO
- `Assets/Code/Services/Root/Services/StatisticsService.cs` - `RunSubmitted` after `SubmitRun`
- `Assets/Code/Services/Root/Services/StatisticsStore.cs` - `Flushed` after a successful flush
- `Assets/Code/Services/Root/RootScope.cs` (+ the scene's `RootScope` reference, by the author),
  `RootEntryPoint.cs`
- `Assets/Code/Services/Root/Services/ProfileTransfer/ProfileTransferService.cs` - union merge
- `Assets/Code/Services/Menu/MenuScope.cs`, `Assets/UI Toolkit/UXML/Menu/StartMenuScreen.uxml`
- the string table + every `DocsPublic/game/<lang>.yaml` (`localization-sync`)
- `Docs/TODO-TRIAGE.md`, `Assets/Code/Specifics/CLAUDE.md`, `Docs/Architecture/SPECIFICS_LAYER.md`,
  `Docs/Architecture/MENU_SCREEN.md`, `Assets/Code/Services/Menu/CLAUDE.md`,
  `Assets/Code/Services/Shared/CLAUDE.md` (folder index row), root `CLAUDE.md` (one map row)
- By the author, Phase C: `Assets/Plugins/Android/GooglePlay.androidlib/build.gradle`,
  `AndroidManifest.xml`, `res/values/games-ids.xml`

## Steps

### Phase A - the local system (every build; FREE is complete after it)

A1. SDK: read `Docs/NAMING.md` first. `AchievementsRecord`, `AchievementUnlock`, one new
`ModelDomains` entry, `FileNames.AchievementsFileName = "achievements.json"`.
`AchievementsRecordTests`: round trip; an unknown id survives a round trip. Run `roslyn-rebuild`.

A2. Icons:
- Code (written after A3, since the filler reads `AchievementCatalog`): `AchievementIconSet`, and
  `AchievementIconSetFiller` - menu item `Tools/Achievements/Fill Icon Set`: for every
  `AchievementCatalog.All` id, finds the sprite named `<id>` under `Assets/Art/Sprites/Achievements/`,
  adds or updates its entry, removes entries whose id is not in the catalog, sets `_hidden` from
  `hidden`, logs every id that has no sprite. Marks the asset dirty and saves it.
- Assets (author, or the executor with explicit permission): until the art exists, one placeholder
  PNG copied as `<id>.png` for every id and as `hidden.png`; the Sprite Atlas over the folder; the
  `AchievementIcons.asset`; the `RootScope` reference; then run the filler.
- Check the project's sprite packer mode (`EditorSettings.spritePackerMode`, read-only through MCP
  or `ProjectSettings/EditorSettings.asset`): if atlases are not packed in builds, STOP and ask the
  author - changing it is a project setting.

A3. `AchievementGroup`, `AchievementMetric`, `AchievementDefinition`, `AchievementCatalog` with the
table above. `AchievementCatalogTests`: ids unique and `[a-z0-9_]{1,64}`, every `Threshold > 0`,
`Points` multiples of 5 summing to at most 1000, at most 200 entries (Play Games' limit), every
`Metric` handled by `AchievementMetrics` (no default branch hit), every id has the
`achievement_<id>` and `achievement_<id>_desc` keys and every group its `achievement_group_*` key in
the English table. `AchievementIconSetTests` (EditMode, `AssetDatabase`): the asset's entries match
the catalog one to one, every sprite non-null, `_hidden` non-null.

A4. `AchievementFacts`, `LevelFacts`, `AchievementMetrics` + `AchievementMetricsTests`: one test per
metric, plus the fairness filter case by case (bot, no-collision, speed 99, Zen, own level each
exclude; checkpoints do not).

A5. `AchievementEvaluator` - pure: `(definitions, facts, record, now) -> newly unlocked ids` and
`Progress(definition, facts) -> (value, threshold)`. Never removes an unlock. Tests: threshold
boundary, idempotence (a second pass unlocks nothing). `AchievementCatalogFilter` (channel filter
over `BuildSpecifications.GetDistributionChannel()`, grouping and order) + tests.

A6. `AchievementsService` (`Services.Root`, registered in `RootScope`):
- Load `stats/achievements.json` (missing = empty); the catalog = `AchievementCatalogFilter` over
  `AchievementCatalog.All`.
- Build `AchievementFacts`: `GameStatistics` from `StatisticsStore.Global`; `LevelFacts` by reading
  every `StatisticsStore.ListStoredLevels()` file ONCE, off the main thread, without caching them in
  the store (use the store's deserializer). Keep the table current from `RunSubmitted` (re-read only
  that level) and from editor saves (the level's file is re-read on `Flushed` if it was marked
  dirty).
- Evaluate at launch (the retroactive pass), after every `RunSubmitted` and after every `Flushed`
  (catches time and dash counters within `StatisticsRules.FlushSeconds`).
- New unlocks: written with `SaveAtomic` like the statistics, raised on `Unlocked` (UniRx `Subject`),
  handed to the platform (Phase B/C).
- Gate: nothing written while `GameSavesService.Suppressed`.
- Check `LevelCacheCleanupService`'s orphan sweep and `StatisticsStore.ClearAllAsync` leave
  `achievements.json` alone; fix whichever does not.

A7. `StatisticsService` gains `IObservable<LevelId> RunSubmitted` (end of `SubmitRun`);
`StatisticsStore` gains `IObservable<Unit> Flushed`. Dispose both `Subject`s with the rest.

A8. Profile transfer: `ProfileTransferService` merges `achievements.json` as a union by id, earliest
`UnlockedUtc` wins - not through `StatisticsMerge` (branch where it recognizes
`FileNames.StatisticsFileName`). Test beside the existing profile merge tests.

A9. The screen: `AchievementsView` in `Services.Menu`, opened by a new "Achievements" button in
`StartMenuScreen.uxml` (between Levels and Settings; icon: an existing vector sprite or the author's).
Header: `unlocked / total` for this build. One section per group with its own `n / m`. Each row: icon
(locked: same sprite, USS opacity and grey tint), name, description, a progress bar while locked
(`value / threshold`), the unlock date when unlocked. A hidden locked row shows the hidden sprite and
the `achievement_hidden` / `achievement_hidden_desc` strings, no progress. Back closes it
(`SubscribeCancelWindow`, as the other menu screens). Reads only `AchievementsService` and
`AchievementIconSet` - opens no level file.

A10. `AchievementToastView` (unmanaged, root-registered like the other app-wide toasts): icon + name,
on `Unlocked` when `AchievementPlatformProvider.Platform` is null or not available. Several queue.

A11. Strings: `achievement_<id>`, `achievement_<id>_desc` per entry, `achievement_group_<group>`, the
screen's labels, `achievement_hidden(_desc)`, `achievement_unlocked_toast` - every shipped language
through `localization-sync` (read `Assets/Addressables/CLAUDE.md` first). Russian and English written
here; the other languages follow the procedure their localization plans used.

A12. Steam Cloud interlock: if `STEAM_CLOUD_PLAN*.md` is still active, nothing to do (its A4/A7/A8
carry the union rule). If it is `_COMPLETED`, add the union rule to `CloudSyncPlanner` /
`CloudSyncService` with case (f) in `CloudSyncServiceTests`.

A13. Docs: `Docs/Architecture/ACHIEVEMENTS.md` (the decisions table, the fairness rule, why derived,
why not a statistics group, why C# plus an icon set, the platform priority rule, the never-rename
rule); the `CLAUDE.md` of `Services/Shared/Achievements/`; map rows in the root `CLAUDE.md`,
`Services/Shared/CLAUDE.md` and `MENU_SCREEN.md`; drop the TODO in `GameStatistics.cs` and its
`TODO-TRIAGE.md` entry; the DocsPublic page (what counts as a fair clear, own levels do not count,
where the file is) in every language.

### Phase B - Steam

B1. Seam in `Services.Shared/Achievements/`: `IAchievementPlatform` - `bool IsAvailable`,
`UniTask<IReadOnlyList<RemoteAchievement>> LoadAsync(CancellationToken)` (`RemoteAchievement`: `Id`
as the catalog id, `Unlocked`, `UnlockedUtc`), `void Unlock(AchievementDefinition definition)`;
`AchievementPlatformProvider.Platform` static, null = no platform. The platform maps the definition
to its own id (Steam: `Id`; Play: `GooglePlayId`) and back.

B2. `SteamAchievementPlatform` over Facepunch `SteamUserStats` (`Achievements`, `Achievement.State`,
`UnlockTime`, `Trigger()`, `StoreStats()`); `IsAvailable` = `SteamRuntime.IsRunning`. Check by
reflection on the vendored `Facepunch.Steamworks` dll whether current stats must be requested before
`Achievements` is valid; if yes, request once after `InitializeSteam`. `SteamAchievementsInstaller`:
`BeforeSceneLoad` sets the provider, `SubsystemRegistration` resets it. Compile-check
`Specifics.Steam` with the recipe in `STEAM_INTEGRATION.md`.

B3. `AchievementReconcile` - pure: `(definitions, local record, remote list) -> (record to keep, ids
to push)`: remote-unlocked -> local unlocked with the remote date; local-only -> dropped from the
record (the following evaluation re-derives it and pushes it if its condition holds); catalog ids
absent on the platform stay local-only and are logged once (an id not created in Steamworks). Tests
over `FakeAchievementPlatform` for each case, idempotence included.

B4. `AchievementsService`: after `InitializeSteam` (and after the cloud reconcile, if that plan has
landed): `LoadAsync` -> `AchievementReconcile` -> evaluate -> push every derived unlock the platform
lacks. Afterwards every new unlock is pushed at once. An unavailable platform makes the service
behave as FREE for the session.

B5. **Author, in Steamworks** (Stats & Achievements): one achievement per catalog entry, API name =
`Id`, Hidden as in the catalog, icons and localized names from D1. Publish.

### Phase C - Google Play (after `GOOGLE_PLAY_INTEGRATION_PLAN_COMPLETED.md` is completed)

C1. **Author**: Play Console > Play Games Services: create the game project, link the app, create the
achievements (D1's export), give the executor each generated id for `GooglePlayId`. In
`GooglePlay.androidlib`: `com.google.android.gms:play-services-games-v2` in `build.gradle`,
`res/values/games-ids.xml` with `game_services_project_id`, and the
`com.google.android.gms.games.APP_ID` meta-data in `AndroidManifest.xml`. The executor checks these
exist and stops if they do not.

C2. `GooglePlayId` filled in `AchievementCatalog`. `PlayAchievementPlatform` over JNI, the way the
Play plan reaches review/update: initialize `PlayGamesSdk` once,
`PlayGames.getGamesSignInClient(activity).isAuthenticated()` decides `IsAvailable`,
`getAchievementsClient(activity).load(false)` for `LoadAsync` (`STATE_UNLOCKED`,
`getLastUpdatedTimestamp`), `unlock(id)` for `Unlock`. Results through `PlayTaskListener`. R8 keeps in
the module's consumer rules. Installer as in B2, gated with the rest of `Specifics.GooglePlay`.

C3. No new service code: B4 already reconciles and pushes for any provider. An entry with no
`GooglePlayId` stays local-only on Play.

### Phase D - store export

D1. `Tools/Achievements/Export Store Kit` (Editor menu, `Services.Editor`), writes to a folder the
author picks, outside `Assets/`. It reads each icon's SOURCE file (`AssetDatabase.GetAssetPath` of the
sprite's texture, the PNG bytes, `Texture2D.LoadImage`) - never the atlas and never an import-setting
change:
- Steam: `steam/<id>.png` and `steam/<id>_locked.png` (256x256, the locked one desaturated) and
  `steam/achievements_loc.vdf` (every shipped language from the string table, Steamworks'
  localization upload format).
- Play: `play/<id>.png` (512x512) and a CSV of id/name/description/points per language.
- Site and tools: `catalog.json` - every entry's id, group, metric, threshold, hidden, points and the
  texts per language. An export, not a player file: no SDK model, no generation; its shape is
  documented in `ACHIEVEMENTS.md`.
The executor checks in Play Console's help whether achievements import from a file is offered; if
not, the CSV is a reference for manual entry and `ACHIEVEMENTS.md` says so.

## Verification

- Every step: Pinpoint mode of `Docs/TESTING.md` over the tests it created. After A8 and B3:
  Pinpoint assemblies (`Services.Shared.Tests`, `Services.Root.Tests`, `BH.SDK.Tests`). Report real
  numbers.
- After B2 and C2: the throwaway-csproj compile check, zero errors.
- A6 scan cost: log the launch scan's time once on the author's own profile and record it in
  `ACHIEVEMENTS.md`; above one second on a phone means the scan moves behind the menu's first frame,
  not that the design changes.
- By hand, the author:
  1. FREE (or the Editor): launch on an existing profile -> menu > Achievements lists the catalog
     grouped, with what the statistics already justify unlocked retroactively (toasts for them),
     dates set, icons from the atlas (Frame Debugger: one texture for all row icons).
  2. Clear an own level fairly from the menu -> `fair_clears` does not move, `author_test` unlocks.
     Clear a bundled level with a bot -> nothing. Clear it fairly -> `FairClears` progress moves by
     one.
  3. Delete `stats/achievements.json`, relaunch -> everything derivable comes back.
  4. Steam (`WIN_STEAM_Release`, a test account): achievements appear in the Steam overlay; reset one
     with `achievement_clear <appid> <id>` in the Steam console (`steam://open/console`) -> next
     launch the local row relocks and immediately unlocks again (condition still holds).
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

## Execution record (2026-10-14)

**Landed.** A1-A13, B1-B4, C2-C3, D1. Assets created through `unity-mcp` with the author's permission:
placeholder sprites (`Assets/Art/Sprites/Achievements/*.png`), `Achievements.spriteatlasv2`,
`Assets/Settings/Achievements/AchievementIcons.asset` (filled by `Tools/Achievements/Fill Icon Set`,
39 of 39) and the `_achievementIcons` reference on `RootScope` in `Assets/Scenes/Game.unity`. The
sprite packer is `SpriteAtlasV2Build`, so A2's stop did not apply. The Steam stats need no request:
Facepunch's `RequestCurrentStats` is obsolete, `SteamAchievementPlatform` waits for `StatsRecieved`.

**Phase C.** C1's module half was done by the executor at the author's request: `play-services-games-v2`
21.0.0, the `APP_ID` meta-data, `res/values/games-ids.xml` and the R8 keeps in `GooglePlay.androidlib`.
The Play Games SDK starts itself on launch (`PlayGamesInitProvider`, read from the AAR's manifest) and
needs a real `APP_ID`, so `build.gradle` links it only once `games-ids.xml` carries a numeric project
id - empty today, which keeps every Play build as it was. `PlayAchievementPlatform` is also unavailable
while no entry has a `GooglePlayId`. Compile-checked with a throwaway csproj (`UNITY_ANDROID`,
`BH_BUILD_GOOGLEPLAY`): zero errors.

**Measured on 2026-10-14** (`ACHIEVEMENTS.md`, "Measurements"): the launch scan, 48 files in 511 ms in
the Editor, after the first screen boots; the `distance` threshold set to 100 000 from the author's
profile. A Play-mode run unlocked 16 of 39 retroactively, and Steam (client running) listed none - so
nothing was pushed.

**Left for the store accounts** - not code, and not doable from the repository:

- **B5**: Steamworks > Stats & Achievements, one entry per catalog id (the API name is the id), icons
  from `Tools/Achievements/Export Store Kit`, then the per-language `loc_<language>.vdf` it writes from
  Steamworks' own English export (Steam numbers the tokens itself, measured from stat 2 with gaps), then
  Publish.
- **C1's console half**: Play Console > Play Games Services - create the project, link the app, import
  the `play/` folder of the store kit as a zip, then paste the project id into `games-ids.xml` and each
  generated id into `AchievementCatalog` (`googlePlayId:`).
The step-by-step for both consoles is `Docs/ACHIEVEMENTS-STORE-SETUP.md`.

**Icons** (2026-10-14, at the author's request): the placeholders were replaced by real ones drawn by
`Helpers/Achievements/icons.py` (an opaque square per group, one glyph, tier pips - no alpha, which
Steam does not take), imported at 256 px and packed into one 2048 page with rotation and tight
packing off.

**Corrections absorbed while executing** (none changes what is built):

- String keys follow the enforced grammar: `menu_achievements_<id, kebab>_name` / `_desc`,
  `menu_achievements_group_<group>`, `menu_achievements_hidden_name` / `_desc`,
  `root_achievements_unlocked-toast` (`AchievementKeys`), not `achievement_<id>`.
- `AchievementCatalog.cs` is skipped by `LocalizationKeyAudit` and `LocalizationCoverageTests`: ids such
  as `editor_hours_10` read as keys to them.
- `StatisticsStore.Flushed` carries the level ids it wrote (`IReadOnlyList<LevelId>`), and
  `StatisticsService` gained `Reloaded` (after a cloud pull, an import, a clear or a delete), so the
  service re-reads instead of writing a stale record over a merged file.
- `IAchievementPlatform.LoadAsync` takes the catalog, so a platform can map ids back.
- A12's union rule lives in `CloudSyncEngine` (the planner already says Merge for every `stats/` file).
- The union merge is `StatisticsMerge.Merge(AchievementsRecord, AchievementsRecord)` in the SDK, used by
  the profile import and the cloud; its tests sit in `StatisticsMergeTests`.
- Rows are built by `AchievementRowFactory` in C# - no `AchievementRow.uxml` (the menu has no asset
  slot for a row template; `CreditRowFactory` is the precedent).
- The menu button sits right before Settings and uses `BadgeRecord.svg`.
- D1: Play Console does import a zip, so `play/` holds its import files rather than a reference CSV; Play
  forbids commas in names and descriptions, so the 11 values that had one were rewritten.
- The public page is `docs/1_game/15_achievements.md`, with one `values.yaml` row
  (`achievements.fair-min-speed`).
