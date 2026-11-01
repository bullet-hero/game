# AGENTS.md - `Assets/Code/Services/Root/Services`

Read `Assets/Code/Services/Root/AGENTS.md` first - it carries the mental model, the folder index and
the layer-wide invariants. This file is folder-local.

## Invariants and traps

- **`PlayerService`** - two lifecycles, game (`InitGame`/`DisposeGame`) and level
  (`InitLevel`/`DisposeLevel`); screens subscribe to its `Subject`s, never poll `IsStarted`.
  `RestartFrom` (a run that ENDED, through `Stop`/`Resume`) vs `SeekFrame` (a live run, fires
  nothing). Both load paths resolve the seed - `ResumeExistingLevel` cannot skip it. Step order is
  load-bearing: `Docs/Architecture/LEVEL_PLAYBACK.md`.
- **`AppNavigationService` is MCP's `app.navigate`**: a launch-argument line re-arms
  `LaunchArgsService.Request` and swaps through `ScopeManager.Load`; screens refuse through leave
  guards. `Docs/Architecture/LEVEL_MCP.md`, "Navigation and launch".
- **`ScopeManager` is the only way to switch screens** - raises the loading screen on the OUTGOING
  screen, waits `FramesToPaintLoadingScreen`, drops a second `Load` in flight; cancelling only cancels
  the token, and the source is replaced, never disposed. `Docs/Architecture/COMPOSITION.md`.
- **The screen is unloaded on `Application.quitting` too**, which fires AFTER `OnApplicationQuit` and
  before any `OnDestroy` - without it views dispose against a released tree.
  `Docs/Architecture/APP_QUIT.md`.
- **`UINavigationService`**: a layer is the USS class `nav-layer`; the boundary is a bounce, not a fence
  (`SetEnabled(false)` greyed every screen); a pad's submit becomes one synthesised `ClickEvent`, only
  inside the active layer; `.nav-visible` goes on the active layer, never the panel root (119 ms
  restyle). `InterfaceDeviceService` is NOT `ControlDeviceResolver`. `Docs/Architecture/UI_NAVIGATION.md`.
- **`AntiAliasingApplier`**: MSAA default, none on a phone, FXAA offered, TAA/STP never; it also sets
  `LevelPlayer.PostProcessingCameraPassRequired`, or FXAA vanishes where post-processing is off.
  Registered with NO interfaces - `SettingsApplier` owns when. `Docs/Architecture/ENGINE_SETTINGS.md`.
- **`SettingsApplier`** is the only engine-level consumer of `GameData.OnSettingsChanged`; its
  `Initialize` runs BEFORE `settings.json` is read, and the display is never pushed at boot.
- **`InframeAvatarService`**: `AvatarData` is a struct - every mutation goes back through `SetAvatar`,
  or the move trail replays at frame rate. `Docs/Architecture/INFRAME_SERVICES.md`.
- **`WorldCoverService`** turns the world camera off under a `covers-world` view; exactly one presenter
  (its own or `GameCameraService`'s) per frame, off `OverlayUICompositeFeature.LevelFrame`.
  `Docs/Architecture/UI_LAYOUT.md`.
- **`BotService` is registered `AsSelf()` only** - an interface sweep allocates lookahead eagerly;
  `false` from `TryGetInput` is a legal answer. `Docs/Bots/README.md`.
- **Statistics never use `FileLoaderService.DebounceSave`** (its shared token truncates
  `settings.json`); `SaveAtomic` on its own token, `FlushBlocking` on `Application.quitting`.
  Deleting a level's statistics drops `_levels` too. `Docs/Issues/STATISTICS_HISTORY.md`.
- **`LevelDeleteService` deletes the folder FIRST**, then `LevelsCache.Clear()` **plus**
  `LevelsExplorer.Fetch`; `LevelCacheCleanupService` resolves its plan BEFORE the confirmation and an
  orphan sweep refuses an empty scan. `LevelsCache` keys on the RESOLVED BASE (the dedup).
  `Docs/Architecture/LEVEL_BROWSER.md`.
- **`AchievementsService` starts after the cloud reconcile** (`RootEntryPoint.StartLateAsync`) and
  only DERIVES - the file holds dates; it re-reads everything on `StatisticsService.Reloaded`.
  `Docs/Architecture/ACHIEVEMENTS.md`.
- **`Cloud/CloudSyncService` never pushes before its one reconcile** and syncs nothing while saves are
  suppressed; a level deleted here must reach `RecordDeletion` or it comes back. `CLOUD_SAVES.md`.
- **A profile import never writes into the profile until the end** - staging under
  `profile-backups/`, one backup, a journalled rename swap, statistics suspended.
  `Docs/Architecture/PROFILE_TRANSFER.md`.
- **`CollectionsService` keeps its own `SerializationService`** (the shared one is not safe across
  concurrent callers); `ResourceLibrary.Save` refuses an existing id, `Put` writes back.
  `Docs/Architecture/COLLECTIONS.md`.
- **`LocalizationTextService` is the one key-NAME-to-text path in C#**; `GetTableEntry(...).Entry ==
  null` is the only honest miss. `Docs/Issues/LOCALIZATION_HISTORY.md` (section 2).
- **`LevelProtectionService` never touches a disk or a log**; `char[]` so it can be zeroed.
  `Docs/Issues/ARCHIVE_HISTORY.md`.
- **`ErrorReportService` keeps its own buffer**, separate from `UserLogger`'s; `UserLogger.Type` maps
  to `_settings.Colors`/`_settings.Textures` by enum index. `Docs/Architecture/ERROR_REPORTING.md`.
- **`DiscordPresenceService`** (`Services/DiscordPresenceService.cs`, the game half of Rich
  Presence) publishes `DiscordPresenceComposer`'s text into the `DiscordPresence` seam on every
  `ScopeManager.OnLoad` and `ILocalizedText.LanguageChanged`, reading `GameData`,
  `LevelsCache.SourceOf` and the spec's `discord` community link. It subscribes to nothing when the
  seam is empty (every non-Steam build); screen changes only, never restarts, since Discord
  rate-limits updates; the timer is the SESSION's, taken once in `Initialize`, so no screen change
  moves it. The rest: `Docs/Architecture/STEAM_INTEGRATION.md`, "`Steam/Discord/` - Rich Presence".

## Docs

| Question | File |
|---|---|
| Load/tick order, seed, capacities, the editor round trip | `Docs/Architecture/LEVEL_PLAYBACK.md` |
| Registration order, screen swap, cancelling a load | `Docs/Architecture/COMPOSITION.md` |
| Hook order on quit | `Docs/Architecture/APP_QUIT.md` |
| Pad and keyboard navigation, the leading interface device | `Docs/Architecture/UI_NAVIGATION.md` |
| Anti-aliasing and the three appliers | `Docs/Architecture/ENGINE_SETTINGS.md` |
| Errors and the player-facing log | `Docs/Architecture/ERROR_REPORTING.md` |
| Collections and the per-kind libraries | `Docs/Architecture/COLLECTIONS.md` |
| Avatar, cursor and camera-colour services | `Docs/Architecture/INFRAME_SERVICES.md` |
| Level cache, explorer, delete and cleanup | `Docs/Architecture/LEVEL_BROWSER.md` ("The root half") |
| Statistics store and service | `Docs/Issues/STATISTICS_HISTORY.md` |
| Profile export/import | `Docs/Architecture/PROFILE_TRANSFER.md` |
| Cloud saves: reconcile, mirror, final push, levels as units | `Docs/Architecture/CLOUD_SAVES.md` |
| Bots | `Docs/Bots/README.md` |
