# Achievements: derived from statistics, mirrored to the store

The catalog is C# (`Services.Shared/Achievements/AchievementCatalog`), compiled into the build. The
decisions are pure and live beside it - the metrics (`AchievementMetrics` over `AchievementFacts` /
`LevelFacts`), the evaluator, the channel filter and the platform reconcile - so they run in the
ordinary EditMode lane. `Services.Root`'s `AchievementsService` owns WHEN; `Services.Menu`'s
`AchievementsView` draws the screen; `Services.Root`'s `AchievementToastView` announces an unlock where
no platform does. The platform mirrors are `Specifics.Steam/Achievements/SteamAchievementPlatform` and
`Specifics.GooglePlay/Achievements/PlayAchievementPlatform`.
The plan that built it is `Docs/Plans/ACHIEVEMENTS_PLAN*.md`; the player's side is
`DocsPublic/<lang>/docs/1_game/15_achievements.md`.

**In short.** An achievement is never stored as a fact, only DERIVED from the player's statistics.
`stats/achievements.json` remembers when each one unlocked and nothing else.

## Decisions

| Question | Answer |
|---|---|
| Where the list comes from | One catalog compiled into the build, each entry optionally limited to some channels (`AchievementDefinition.Channels`). The screen shows exactly this build's catalog; an id in the file this build does not know is neither shown nor deleted |
| Local vs platform | On a platform mirror the platform's record wins: its unlock is taken with its date, a local unlock it lacks is dropped and re-derived (pushed back if its condition still holds) |
| Which levels count | Any level except the player's own. "Own" is `LevelStatistics.Editor.HasValue` - opened in the editor on this device. Bundled and Workshop levels count |
| Which runs count | A fair run - see below. The source is `LevelStatistics.Records`: a record is a run that counted, and an editor run sets none |
| Tamper protection | None in the file, on purpose: the file holds dates, not unlocks. An id added by hand unlocks nothing the next evaluation would not; on a platform the platform is the authority |
| Retroactive | Yes. The first evaluation after an update runs the catalog over the existing statistics; the unlock date is that moment |
| Relocking | Never, locally. Settings > Other > clear statistics keeps `achievements.json` (`StatisticsStore.ClearAllAsync` skips it) |
| Progress on platforms | Unlock only - no Steam stats, no Play incremental achievements. The game's own screen draws progress from the metric |
| Notification | A platform mirror shows its own banner; `AchievementToastView` shows one only while `AchievementsService.MirrorActive` is false |
| Points | Play Games only: a multiple of five, between 5 and 200 per entry, at most 1000 in total. Steam ignores them, the screen does not show them |

## A fair run

`LevelFacts.IsFair`: no bot, collisions on, speed at least `LevelFacts.FairMinSpeedCenti`, and mortal
(`LifeCount != 0`). Checkpoints are allowed. Zen (`IsFairZen`) relaxes mortality and nothing else,
and counts only for the metric that asks for it (`ZenClears`). A clear is a fair record at progress
one. `NearMisses` reads the best fair progress of a level never cleared fairly.

## Why derived, and why not a statistics group

`GameStatistics` once carried a note that achievements would be "a ninth group". They are not: a set
of ids is not a counter, so `StatisticsMerge`'s max per counter does not describe it, and a new group
is a generation bump for no gain. `AchievementsRecord` is a wholly new SDK domain instead - intersecting
no existing model, so not a bump (root `AGENTS.md`, Rule 11). It merges as a union of ids, the
earlier date winning (`StatisticsMerge.Merge(AchievementsRecord, AchievementsRecord)`), in the profile
import (`ProfileTransferService`) and in Steam Cloud (`CloudSyncEngine`) alike.

Deriving rather than storing is what makes the file harmless: a lost, damaged or hand-edited file
comes back to exactly what the statistics justify on the next evaluation, dated then.

## When it evaluates

`AchievementsService.StartAsync` runs once, from `RootEntryPoint`, after the statistics are loaded,
Steam is initialized and the cloud reconcile is done - so the facts are what the cloud left and the
platform is known before the first evaluation (a mirrored unlock never also shows the toast). It reads
the record, then every per-level statistics file ONCE, off the main thread with its own
`SerializationService`, keeping a `LevelFacts` per level rather than the file.

After that: on `StatisticsService.RunSubmitted` (that level is refreshed from the store's memory), on
`StatisticsService.Flushed` (the written levels are refreshed; a global-only flush still evaluates, which
is where time and dash counters arrive, within `StatisticsRules.FlushSeconds`), and on
`StatisticsService.Reloaded` - statistics read back after a cloud pull, a profile import or a clear -
where the record and every level are read again.

The write is `SaveAtomic`, one writer at a time, skipped while `GameSavesService.Suppressed` or when the
file on disk is from a newer build (`NewerGenerationException`: refused, never overwritten). It does
not take the busy slot: like the statistics it is a background write nobody pressed a button for, and
a refused slot plays the error sound. A pending write is written blocking on `Application.quitting`.

## Platforms

`IAchievementPlatform` (`Services.Shared/Achievements/`) is the seam, installed into
`AchievementPlatformProvider.Platform` by a `Specifics.*` installer. The platform maps a catalog entry
to its own id and back: Steam's API name IS `AchievementDefinition.Id`, Play's id is
`AchievementDefinition.GooglePlayId` (an entry without one stays local on Play).

At start: `LoadAsync` -> `AchievementReconcile.Reconcile` -> evaluate -> push every unlock the platform
lists as locked (`AchievementReconcile.ToPush`). An entry the platform does not list at all was never
created on it: it stays local only and is logged once. Afterwards each new unlock is pushed at once. A
platform that is unavailable, or whose load fails, leaves the session behaving as a build without one.

On Steam the client fetches the user's stats itself after `Init` - Facepunch's `RequestCurrentStats` is
obsolete - so `SteamAchievementPlatform.LoadAsync` waits for `SteamUserStats.StatsRecieved`, pumped by
`SteamRuntime`. `Achievement.Trigger()` stores the stats at once.

On Google Play, `PlayAchievementPlatform` is JNI over Play Games Services v2: `PlayGamesSdk.initialize`
once, `GamesSignInClient.isAuthenticated` before a load (a player not signed in makes the load fail and
the session runs without a mirror), `AchievementsClient.load` / `unlock`, results through
`PlayTaskListener`. **The library is linked only once `GooglePlay.androidlib/res/values/games-ids.xml`
carries the Play Console project id** - `build.gradle` reads it: the SDK starts itself on launch
(`PlayGamesInitProvider`) and must find a real `APP_ID`, so an empty id keeps it out of the build
entirely. The platform is also unavailable until at least one catalog entry has a `GooglePlayId`, and
an entry without one stays local. Turning it on is therefore two edits after the Play Console import:
the project id into `games-ids.xml`, each generated id into `AchievementCatalog`.

Game Center, RuStore and VK Play have no mirror; they take the same seam.

## Ids and texts

- **An `Id` is never renamed or removed once shipped** - Steam keys by it, Play by its id, players'
  files hold it. A threshold, the points or a new entry is an ordinary code change, never a bump.
- **Texts are derived keys** (`AchievementKeys`): `menu_achievements_<id, kebab>_name` / `_desc`,
  `menu_achievements_group_<group, kebab>`, plus the screen's own. An id's underscores become hyphens
  because the key grammar keeps one segment per word group. `AchievementCatalogTests` checks every
  derived key exists in English.
- **The catalog file is skipped by the localization key scans** (`LocalizationKeyAudit.IsSkipped` and
  its copy in `LocalizationCoverageTests`): ids like `editor_hours_10` look like keys and are not.
- **A Play name or description holds no ASCII comma** - Play's import has no quoting. The export drops
  one and reports it; the texts are written without them.

## Icons

`AchievementIconSet` (`Assets/Settings/Achievements/AchievementIcons.asset`) is a list of `(Id,
Sprite)` pairs plus the secret icon, registered at the root. `Tools/Achievements/Fill Icon Set` rebuilds
it from `Assets/Art/Sprites/Achievements/<id>.png` and `hidden.png`, which one Sprite Atlas
(`Achievements.spriteatlasv2`) packs - the project packs atlases in builds (`SpriteAtlasV2Build`), so in
the Editor each sprite still draws from its own texture. `AchievementIconSetTests` pins the set against
the catalog one to one.

- **The icons are drawn by `Helpers/Achievements/icons.py`**: an opaque square in the group's colour,
  one white glyph, pips for the tier. **No alpha channel anywhere** - Steam takes none - so the square
  is the whole icon, imported with alpha source None and a full-rect mesh; the glyph stays inside the
  inscribed circle, since Play masks an icon to one. A new entry is a line in its `ICONS` table; rerun
  it, reimport, Fill Icon Set. The store kit writes RGB too.
- **The sources are 512 px, the import is capped at 256** - the screen draws 96 px, and 40 sprites at
  256 fit one 2048 page. The store kit reads the 512 px SOURCE, so the cap costs the stores nothing.
- **No rotation and no tight packing in the atlas** - UI Toolkit draws a sprite's rect.
- **The icons carry their own colours**: no tint unlocked; a locked row is the same sprite tinted grey
  and dimmed by `AchievementsStyle.uss`. A locked row's value is a label above a thin bar, never the
  bar's title - a title drawn over the fill is unreadable once the fill reaches it.

## The store kit

The consoles' side - what to create, in which order, and how the ids come back into the project - is
`Docs/ACHIEVEMENTS-STORE-SETUP.md`.

`Tools/Achievements/Export Store Kit` writes, into a folder outside `Assets/`, from each sprite's SOURCE
png (never the atlas, no import setting touched):

- `steam/<id>.png` and `steam/<id>_locked.png` (`AchievementStoreExport.SteamIconSize`, the locked one
  desaturated) and `steam/loc_<language>.vdf`, one per Steam language, in the shape Steamworks itself
  exports. **The tokens are read, never derived**: Steamworks numbers them itself
  (`NEW_ACHIEVEMENT_<stat>_<bit>`, measured 2026-10-14: starting at stat 2, with gaps where an entry was
  deleted), so the export takes Steamworks' own English file and matches each token to a catalog entry
  by English name (`SteamAchievementTokens`). Without that file no localization is written. `es` (neutral
  Spanish) fills both `spanish` and `latam`; `pt` is Brazilian and fills `brazilian` only.
- `play/` - the Play Console's import files: `AchievementsMetadata.csv`, `AchievementsLocalizations.csv`
  (every language but the default English; `es` as both `es-ES` and `es-419`), `AchievementsIconsMappings.csv` and `<id>.png`
  (`AchievementStoreExport.PlayIconSize`). No header rows; the English name is the key on every row.
  Zip the folder's files (no subfolder) and upload it under Play Games Services > Achievements > Import.
- `catalog.json` - for the site and outside tools: per entry `id`, `group`, `metric`, `threshold`,
  `hidden`, `points`, and `name` / `description` as objects keyed by language code. An export, not a
  player file: no SDK model, no generation.

## Measurements

The launch scan logs `Achievements: N level files scanned in M ms` once. Measured 2026-10-14, the
author's profile in the Editor (desktop): 48 level files in 511 ms. It never delays the menu - it runs
from `RootEntryPoint.StartLateAsync`, after the first screen booted - so a slower phone only delays the
first unlocks, and the design stays.

`distance` (`AchievementMetric.DistanceMoved`) is sized from the same profile on the same day: 418 975
world units over 522 attempts, about 800 a run and about 34 000 an hour of play. The threshold is about
125 runs, between `dashes_1000` and `hours_10`, which its points match.
