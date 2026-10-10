# CLAUDE.md - Assets/Code/Services/Root/Utils

Read `Assets/Code/Services/Root/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Utils/ - base classes for other assemblies' per-frame services

These three abstract classes are **used from other `Services.*` assemblies** (e.g.
`Services.GameEditor`'s `InframeSelectionService`, `InframeCameraRectService`) to hook into
`GameData.LevelState`/`LevelPlayer.LevelFrameState` without each subclass reimplementing
create/dispose/tick plumbing. Picking the right one matters:

`Utils/` also holds **`ScreenPanel`** - the app's one `PanelRenderer` plus the root element of its
loaded tree, and the reason the container is handed that rather than the component: `PanelRenderer`
(which replaced the deprecated `UIDocument` in Unity 6.5) keeps `rootVisualElement` internal, so the
tree is reachable only through `RegisterUIReloadCallback`. `ScreenPanel` is what captures it once,
`RootScope.Awake` is its only builder, and its two `*HostName` constants name the halves of
`Root.uxml` that everything else addresses.

- `BaseInframeService` - `IInitializable, IDisposable, ITickable`. `Create` runs once at scope
  `Initialize`, `Update(ref levelState, ref levelFrameState)` runs every `Tick()` regardless of playback (skipped
  only while either state is uninitialized or `Hidden` is true - hiding is `Destroy`/`Create`),
  `Destroy` runs on scope `Dispose`. Use for overlays/visuals that must exist and update regardless
  of whether a level is currently playing (e.g. selection outlines, camera-bounds overlay in the
  editor - they need to render even while paused).
- `BaseInframeServiceNoTick` - same `Create`/`Destroy` lifecycle as above but no `Tick`/`Update` at
  all (`IInitializable, IDisposable` only). Use for inframe objects that are created once and never
  need per-frame updates.
- `BaseLevelInframeService` - `IInitializable, IDisposable, ITickable`, but `Create`/`Destroy` are
  wired to `PlayerService.LevelStarted`/`LevelStopped` (not scope `Initialize`/`Dispose`) via a
  `CompositeDisposable` (`Disposables`), and `Update` only runs from `Tick()` while
  `PlayerService.IsStarted`. Use for inframe objects that only make sense while a level is actually
  loaded/playing (they get destroyed and recreated across level loads, not just once per scope).
  Both `Menu`/`Game`/`Editor` scopes can use this - it doesn't assume the editor is active.
- `BaseAvatarService` - `IInitializable, IDisposable`, a 4th base class specifically for driving an
  in-frame player avatar. Wires `PlayerService.LevelStarted`/`LevelStopped`/`LevelSimulated` and
  subscribes to no keybinding at all: movement and dash come from `ControlService` as one
  `AvatarInput` per frame (`GetInput`/`DriveAvatar`, dash a flag on the sample), or from the
  `BotService` when `ActiveBot` names one. Two gates - `AllowSimulation` (`PlayerService.AllowInput`)
  for the bot, the overridable `AllowInput` for the human's hands. Also exposes
  `ClampToCameraView(...)`.
  `GameAvatarService` (`Services.Game`), `EditorAvatarService` (`Services.GameEditor`),
  `MenuAvatarService` and `SandboxAvatarService` all subclass this instead of duplicating the wiring.

All three read/write `ref GameData.LevelState` and `ref LevelPlayer.LevelFrameState` directly -
per root CLAUDE.md's note on empty keyframe collections, any `Update` override reading a keyframe
slice off `LevelState` must apply the same `defaults.xxx` fallback as `FrameMath` rather than
assuming a non-empty slice.

- `Utils/FoldoutCollapseGroup.cs` - one settings PAGE's `fold every section / unfold everything`
  button. State is a DEFAULT plus the sections that disagree with it, exactly as GameEditor's
  `HierarchyExpansion` holds the frame hierarchy's answer, and for the same reason: a press is one
  write plus a Clear, and `checked` reports the default rather than polling the page. Two instances
  live in `SettingsView`, one per page that authors sections (Graphics, Game Editor) - the state is
  per page because the button is. Two things are not optional: the sections come from that page's
  own named `ScrollView` (a Query from the root would hand each button both pages, since `ui:Tab`
  carries no name), and an incoming `ChangeEvent<bool>` is filtered by `target`, since every
  `toggle1` row inside a section raises one that bubbles straight through its foldout. Session-only,
  written to no setting.

- `Utils/PlayerUtils.cs` - two `CreateData` overloads building a `FrameData` from `PlayData` +
  `TimeData` (+ optional `ref LevelState` for level-scoped framerate/settings lookup). Both clamp
  `playData.timeLevel` to `>= 0`. This is the only place `FrameData` gets constructed from
  `PlayData` - `PlayerService.Tick()` is the main caller.

- **`QuickSetupPresets`** - the Quick Setup preset questions (Performance, Comfort) as patches over
  existing `UserSettings` fields, per platform. Performance owns the costly master switches (effects,
  post-processing - `Minimum` turns both off), Comfort the twelve effects one by one and the
  avatar's shatter, so the two write disjoint fields; the platform
  default is always one preset (built from the same seed a fresh install writes, never restated as
  numbers), and a fixed number is compared only while its target is Fixed. `Services.Root.Tests`'
  `QuickSetupPresetsTests` pins all three properties. Lives here rather than in `Services.Shared`
  because the default it must match comes from `GameSavesFlow.ApplyPlatformGraphics`.

- `Utils/McpClientConfig.cs` - pure paths and JSON for the Settings "Copy client config" button (binary per OS,
  endpoint file); `Services.Root.Tests`' `McpClientConfigTests` pins them.

- `Utils/QuitProcessTerminator.cs` - a disabled workaround for a Unity 6 / Windows process-lingers-after-quit bug;
  why it is off and when it may return: `Docs/Architecture/APP_QUIT.md`.
