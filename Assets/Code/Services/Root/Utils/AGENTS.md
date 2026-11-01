# AGENTS.md - `Assets/Code/Services/Root/Utils`

Read `Assets/Code/Services/Root/AGENTS.md` first - it carries the mental model, the folder index and
the layer-wide invariants. This file is folder-local.

## Invariants and traps

- **The `Base*InframeService` classes are used from other `Services.*` assemblies** - pick by lifetime:
  `BaseInframeService` (exists without a level, ticks while paused), `BaseInframeServiceNoTick` (no
  tick at all), `BaseLevelInframeService` (created/destroyed on `PlayerService.LevelStarted`/
  `LevelStopped`). `BaseAvatarService` binds no keybinding: input is one `AvatarInput` per frame from
  `ControlService` or the `BotService`. `Docs/Architecture/INFRAME_SERVICES.md`.
- **An `Update` override reading a keyframe slice off `LevelState` applies the `defaults.xxx`
  fallback** - an empty slice is valid data (root `AGENTS.md`).
- **`ScreenPanel` is the app's one `PanelRenderer` plus its root element** - `PanelRenderer` keeps
  `rootVisualElement` internal, so `RegisterUIReloadCallback` is the only way in. `RootScope.Awake` is
  its only builder. It keeps `DeferredUntilBuilt` out of the first frame; `RestoreDeferred` must run
  before `Build()`. `Docs/Architecture/COMPOSITION.md`.
- **`RootChildLifetimeScope` marks each screen's layer `safe-area-bleed`**, or every screen is inset
  twice. `Docs/Architecture/COMPOSITION.md`.
- **`PlayerUtils.CreateData` is the only place `FrameData` is built from `PlayData`**; both overloads
  clamp `playData.timeLevel` to `>= 0`. `Docs/Architecture/LEVEL_PLAYBACK.md`.
- **`FoldoutCollapseGroup`** (`Utils/FoldoutCollapseGroup.cs`) takes sections from its page's own
  named `ScrollView` and filters `ChangeEvent<bool>` by `target`. **`QuickSetupPresets`**:
  Performance and Comfort write disjoint fields, and the platform default must match
  `GameSavesFlow.ApplyPlatformGraphics` (`QuickSetupPresetsTests`). `Docs/Architecture/SETTINGS_SCREEN.md`.
- **`Utils/McpClientConfig.cs`** - pure paths and JSON for the Settings "Copy client config" button
  (binary per OS, endpoint file); `Services.Root.Tests`' `McpClientConfigTests` pins them.
- **`Utils/QuitProcessTerminator.cs`** - a disabled workaround for a Unity 6 / Windows
  process-lingers-after-quit bug; why it is off and when it may return: `Docs/Architecture/APP_QUIT.md`.

## Docs

| Question | File |
|---|---|
| The inframe base classes and when to use each | `Docs/Architecture/INFRAME_SERVICES.md` |
| `ScreenPanel`, `RootChildLifetimeScope`, the screen layer | `Docs/Architecture/COMPOSITION.md` |
| Fold buttons and Quick Setup presets | `Docs/Architecture/SETTINGS_SCREEN.md` |
| `FrameData` construction and the playback driver | `Docs/Architecture/LEVEL_PLAYBACK.md` |
| Quitting | `Docs/Architecture/APP_QUIT.md` |
