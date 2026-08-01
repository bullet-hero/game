# CLAUDE.md — Assets/Code/Services/Root

This file is scoped to `Services.Root` (asmdef), the **persistent root composition layer**: the
`LifetimeScope` that lives for the whole app session, app-wide singletons (resource/level loading,
the frame-simulation driver, logging, screen switching), and the shared base classes every other
`Services.*` scope's "inframe" per-frame services derive from. It depends on `Core`, `GamePlayer`,
`Services.Shared`, `Shared`, plus `BulletHeroSDK` (`BH.SDK.*`) for serialization/level models.

Read root `CLAUDE.md` first for project-wide rules (only `.cs`/`.md` edits, no `.asmdef` creation,
English-only comments, UIToolkit `.uxml` yes/`.uss` no, empty keyframe collections are valid data,
etc.) — this file only adds folder-local context.

## Composition root

- `RootScope.cs` — the actual persistent root `LifetimeScope` (not a `RootChildLifetimeScope` — this
  is the scope every child scope is created *from*). Registers every app-wide singleton via
  `builder.Register<T>(Lifetime.Singleton)`: `SerializationService`/`CompatibilityService`,
  `FileLoaderService`/`LevelLoaderService`/`LevelStateBuilder`/`LevelStateInframePool`/
  `PrefabMaterializer`/`ResourceManager`/`RegistryManager`/`FontCharacterCache` (all `BH.Core.Services`),
  `LevelPlayer`/`PlayerService` (the simulation driver), `LevelsCache`/`LevelsExplorer`,
  `ViewManager`/`UserLogger`, the single `GameData` instance (`RegisterInstance`, shared app-wide
  mutable state), `ScopeManager`, `SettingsApplier`, `RootEntryPoint`. Also holds the serialized
  refs (`PlayData`, `SerializationSettings`, `ViewManagerConfig`, `Camera`, `PanelSettings`,
  `UserLoggerSettings`, `LevelPlayerSettings`, `ScopeManagerSettings`, `ResourceSettings`,
  `GameResources`) that get `RegisterInstance`d for everything downstream to inject.
- `RootEntryPoint.cs` — `IAsyncStartable`: on boot, loads `UserSettings` from disk (creating a
  default file if missing) into `GameData.PullSettings`, calls `PlayerService.InitGame()`, sets
  `GameData.RootEnabled = true`, then `ScopeManager.Boot()` to load the first screen. `Dispose`
  mirrors this in reverse (`RootEnabled = false`, `PlayerService.DisposeGame()`).
- `Utils/RootChildLifetimeScope.cs` — the abstract base every screen scope (`MenuScope`,
  `GameScope`, `EditorScope` in their own `Services.*` assemblies) derives from. Builds a
  `UIDocument` GameObject from the scope's own `VisualTreeAsset`/`PanelSettings`, registers
  `RootChildService`, then hands off to the subclass's `ConfigureChild(builder, document)`. This is
  the file to read to understand how a screen's UI root gets created — it's not visible from inside
  any individual screen's own `*Scope.cs`.
- `Services/RootChildService.cs` — `IInitializable`/`IDisposable` companion `RootChildLifetimeScope`
  always registers: on `Initialize`, registers every `View` in the child scope's container with
  `ViewManager`; on `Dispose`, clears the `ViewManager` and destroys the `UIDocument` GameObject.
  This is what makes tearing down a screen (e.g. `ScopeManager.Unload()`) clean up its whole UI tree
  without each screen having to do it manually.

## Central services (read these first)

- `Services/PlayerService.cs` — the frame-simulation driver, `ITickable`. Two lifecycles layered on
  top of each other: **game** (`InitGame`/`DisposeGame`, once per app session — registers/unregisters
  game-defined resources, creates/disposes `GameData.LevelState`) and **level**
  (`InitLevel`/`DisposeLevel`, once per level load — loads level resources, adds/removes the level
  into `LevelState`, resets `PlayData` loop-range fields). Also owns level *playback* state machine
  (`Restart`/`Resume`/`Pause`/`Exit`/`Stop`) and exposes it as UniRx `Subject`s
  (`LevelInitialized`/`LevelDisposed`/`LevelStarted`/`LevelStopped`/`LevelSimulated`/
  `LevelTimeSimulated`) that `BaseLevelInframeService` and screen-level code subscribe to instead of
  polling `IsInitialized`/`IsStarted`. `Tick()` always simulates the player every frame (even before
  a level is loaded, with an empty `FrameData`) so time-driven UI (menu background, etc.) keeps
  animating; loop-range wrapping/pausing (`ApplyLoop`) only applies once `_data.loopRangeActive` is
  set (only `GameEditor.EditorPanelsService` sets it — see that folder's CLAUDE.md).
- `Services/ScopeManager.cs` — swaps the active child scope by string key, driven off
  `ScopeManagerSettings` (`BootKey` + `Key → LifetimeScope prefab` map). `Load(key)` always
  `Unload()`s first (only one child scope alive at a time), then
  `_rootScope.CreateChildFromPrefab(scopePrefab)`. This is the *only* way Menu/Game/Editor screens
  are switched — never instantiate a screen scope prefab directly.
- `Services/UserLogger.cs` — in-game (player-facing) log ring buffer (`CircularBuffer<Entry>`,
  capacity from `UserLoggerSettings`), separate from `BH.Shared.Logging.BHLogger` (which is the
  dev/Editor-facing logger — `UserLogger.Entry.GetNotifyText` internally calls `BHLogger.Log` too,
  so logging through `UserLogger` still reaches the Editor console). `OnLogged` (UniRx `Subject`)
  drives toast/notification UI; `GetEnumerator(startLimit)` gives a reverse (newest-first)
  enumerator for a "recent log" panel. `Type` severities (Debug/Info/Warn/Error/Fatal/Trace) map to
  `_settings.Colors`/`_settings.Textures` by enum index — keep the two arrays in sync with the enum
  if it ever changes.
- `Services/LevelsCache.cs` / `Services/LevelsExplorer.cs` — level browser data source pair.
  `LevelsExplorer.Fetch` walks `PathUtils.GetLevelDirectoryInfo()` (currently a single directory)
  and calls `LevelsCache.RegisterLoad` per subdirectory; `LevelsCache` dedupes by directory path,
  caches `LevelMetaInfo` per level, and exposes `List` + `EntriesUpdated` (UniRx `Subject<Unit>`) for
  UI to rebuild off. `Clear(metaInfo)` is the special case used right after loading a level into the
  editor: it keeps only that one entry cached (so re-opening the level browser doesn't need to
  re-scan disk) while unloading every other cached entry's resources.
- `Services/SettingsApplier.cs` — the only consumer of `GameData.OnSettingsChanged` for
  engine-level (non-gameplay) settings; currently just applies `GraphicsSettings` (target framerate,
  forces `vSyncCount = 0` since framerate is controlled manually). Add new engine-level settings
  reactions here, not by having UI code poke `Application`/`QualitySettings` directly.

## Utils/ — base classes for other assemblies' per-frame services

These three abstract classes are **used from other `Services.*` assemblies** (e.g.
`Services.GameEditor`'s `InframeSelectionService`, `InframeCameraRectService`) to hook into
`GameData.LevelState`/`LevelPlayer.LevelFrameState` without each subclass reimplementing
create/dispose/tick plumbing. Picking the right one matters:

- `BaseInframeService` — `IInitializable, IDisposable, ITickable`. `Create` runs once at scope
  `Initialize`, `Update(ref levelState, ref levelFrameState)` runs every `Tick()` unconditionally,
  `Destroy` runs on scope `Dispose`. Use for overlays/visuals that must exist and update regardless
  of whether a level is currently playing (e.g. selection outlines, camera-bounds overlay in the
  editor — they need to render even while paused).
- `BaseInframeServiceNoTick` — same `Create`/`Destroy` lifecycle as above but no `Tick`/`Update` at
  all (`IInitializable, IDisposable` only). Use for inframe objects that are created once and never
  need per-frame updates.
- `BaseLevelInframeService` — `IInitializable, IDisposable, ITickable`, but `Create`/`Destroy` are
  wired to `PlayerService.LevelStarted`/`LevelStopped` (not scope `Initialize`/`Dispose`) via a
  `CompositeDisposable` (`Disposables`), and `Update` only runs from `Tick()` while
  `PlayerService.IsStarted`. Use for inframe objects that only make sense while a level is actually
  loaded/playing (they get destroyed and recreated across level loads, not just once per scope).
  Both `Menu`/`Game`/`Editor` scopes can use this — it doesn't assume the editor is active.

All three read/write `ref GameData.LevelState` and `ref LevelPlayer.LevelFrameState` directly —
per root CLAUDE.md's note on empty keyframe collections, any `Update` override reading a keyframe
slice off `LevelState` must apply the same `defaults.xxx` fallback as `FrameMath` rather than
assuming a non-empty slice.

- `Utils/PlayerUtils.cs` — two `CreateData` overloads building a `FrameData` from `PlayData` +
  `TimeData` (+ optional `ref LevelState` for level-scoped framerate/settings lookup). Both clamp
  `playData.timeLevel` to `>= 0`. This is the only place `FrameData` gets constructed from
  `PlayData` — `PlayerService.Tick()` is the main caller.

## Models/

- `Models/PlayData.cs` — the single serialized mutable playback-state blob (`[Serializable]`, not a
  `ScriptableObject` — held as a field on `RootScope` and injected via `RegisterInstance`). Mixes
  freely-writable fields (`playLevel`, `timeLevel`, `speedModifier`, ...) with `[ReadOnly]`
  NaughtyAttributes-marked fields that are computed/owned by `PlayerService`
  (`frameLevel`, `levelInitialized`, `initialized`) or by `GameEditor.EditorPanelsService`
  (`loopRangeActive`/`loopWraps`/`loopStartFrame`/`loopEndFrame` — read the comment on
  `loopRangeActive` before touching loop fields; they're reset every `PlayerService.InitLevel()` so
  a stale Editor-session loop range can never leak into Menu/Game playback).
- `Models/ScopeManagerSettings.cs` — `ScriptableObject`, `BootKey` (string) + `Bindings`
  (`ScopeBinding[]` of `Key ↔ LifetimeScope` prefab pairs) consumed by `ScopeManager`.
- `Models/UserLoggerSettings.cs` — `ScriptableObject`, ring-buffer `Capacity` + per-`UserLogger.Type`
  `Colors`/`Textures` arrays (index-aligned to the `Type` enum, see `UserLogger` above).

## Conventions specific to this folder

- Every top-level service registered in `RootScope` is a **true singleton for the whole app
  session** — it outlives every `ScopeManager.Load`/`Unload` screen swap. Don't assume a
  `Services.Root` service gets reset between screens; if a screen needs fresh per-load state, that
  belongs in the screen's own scope or is driven off `PlayerService`'s `LevelStarted`/`LevelStopped`
  events (see `BaseLevelInframeService`).
- `GameData` (registered here, `BH.Core`) is the one piece of app-wide mutable state everything else
  reads/writes through — screen scopes never construct their own; they inject the instance
  `RootScope` created.
- New per-frame inframe services in *other* `Services.*` assemblies should subclass one of the three
  `Utils/Base*InframeService` classes above rather than hand-rolling `IInitializable`/`ITickable` —
  pick based on whether the service needs to exist without a loaded level (`BaseInframeService`/
  `BaseInframeServiceNoTick`) or only while a level is playing (`BaseLevelInframeService`).
