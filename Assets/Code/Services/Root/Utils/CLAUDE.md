# CLAUDE.md — Assets/Code/Services/Root/Utils

Read `Assets/Code/Services/Root/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Utils/ — base classes for other assemblies' per-frame services

These three abstract classes are **used from other `Services.*` assemblies** (e.g.
`Services.GameEditor`'s `InframeSelectionService`, `InframeCameraRectService`) to hook into
`GameData.LevelState`/`LevelPlayer.LevelFrameState` without each subclass reimplementing
create/dispose/tick plumbing. Picking the right one matters:

`Utils/` also holds **`ScreenPanel`** — the app's one `PanelRenderer` plus the root element of its
loaded tree, and the reason the container is handed that rather than the component: `PanelRenderer`
(which replaced the deprecated `UIDocument` in Unity 6.5) keeps `rootVisualElement` internal, so the
tree is reachable only through `RegisterUIReloadCallback`. `ScreenPanel` is what captures it once,
`RootScope.Awake` is its only builder, and its two `*HostName` constants name the halves of
`Root.uxml` that everything else addresses.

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
- `BaseAvatarService` — `IInitializable, IDisposable`, a 4th base class specifically for driving an
  in-frame player avatar. Wires `PlayerService.LevelStarted`/`LevelStopped`/`LevelSimulated` plus
  `Keybindings.SubscribeInteract`/`SubscribeSpace`/`SubscribeShift` (all gated behind
  `PlayerService.AllowInput`), and exposes `GetDirection()`/`ClampToCameraView(...)` helpers.
  It also subscribes `Keybindings.VirtualSpace` into the same gated `SpaceOnPerformed` (a `TODO`
  temporary line — see `Services.Shared`'s virtual input layer): an on-screen button has no
  `InputAction` behind it, so it passes `default` for the `CallbackContext` every implementation
  ignores anyway.
  `Services.Game`'s `GameAvatarService` and `Services.GameEditor`'s in-editor-preview avatar service
  both subclass this instead of duplicating the wiring.

All three read/write `ref GameData.LevelState` and `ref LevelPlayer.LevelFrameState` directly —
per root CLAUDE.md's note on empty keyframe collections, any `Update` override reading a keyframe
slice off `LevelState` must apply the same `defaults.xxx` fallback as `FrameMath` rather than
assuming a non-empty slice.

- `Utils/PlayerUtils.cs` — two `CreateData` overloads building a `FrameData` from `PlayData` +
  `TimeData` (+ optional `ref LevelState` for level-scoped framerate/settings lookup). Both clamp
  `playData.timeLevel` to `>= 0`. This is the only place `FrameData` gets constructed from
  `PlayData` — `PlayerService.Tick()` is the main caller.
