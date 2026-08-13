# CLAUDE.md — Assets/Code/Services/Game

This file is scoped to `Services.Game` (asmdef), the VContainer scope + UI Toolkit screens for the
**gameplay screen** — the actual "play a level" mode (as opposed to `Services.GameEditor`, the
in-game level editor, or `Services.Menu`). It depends on `Core`, `GamePlayer` (simulation/rendering,
`LevelPlayer`), `Services.Shared`, `Services.Root`, `Shared`. It does NOT depend on `GameEditor`/
`Services.GameEditor` — nothing here should reference the editing/undo-redo domain.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) — this file only adds folder-local context.

This is now a very small assembly (10 files total): `GameScope.cs`/`GameEntryPoint.cs` plus
`Services/GameAvatarService.cs`/`GameCameraService.cs`/`GameService.cs` and
`Views/GameView.cs`/`GamePauseView.cs`/`GameResultView.cs`/`TouchControlsView.cs`/
`TouchJoystickView.cs`. The avatar model/data types and the
generic per-frame-avatar plumbing used to live here (`Models/`, `Utils/`) but have moved out to
`Services.Shared.Avatars` (data + `AvatarController`) and `Services.Root` (`InframeAvatarService`,
`BaseAvatarService`) so `Services.GameEditor` can share the same avatar pipeline for in-editor
preview — see those two folders' own `CLAUDE.md`s for that side.

## Composition root

- `GameScope.cs` — the `RootChildLifetimeScope` for this screen. Registers `GameSettings` as an
  instance (NOT `AvatarSettings` — that's now a `RootScope`-level instance shared across screens,
  see `Services.Root`'s `CLAUDE.md`), then `KeybindingsService`/`GameCameraService`/
  `GameCycleService`/`GameService`/`GameAvatarService` as singletons, then UI views (`GameView`→
  `game-screen`, `GamePauseView`→`game-pause-view`, `GameResultView`→`game-result-screen`, the
  shared `SettingsView`→`settings-screen` and `ErrorView`→`error-screen` — both types now live in
  `Services.Root.Views`, not `Services.Shared`), then `GameEntryPoint` last.
- `GameEntryPoint.cs` — `IAsyncStartable`. Wires the two cross-cutting lifecycle links
  (`PlayerService.LevelStarted → GameCycleService.Start()`, `GameCycleService.GameDeath →
  PlayerService.Stop()`), then branches on `GameData.IsEditorRoundTrip && GameData.ValidLevel`: if
  true (Game was entered via the in-editor Play button, level's already loaded and
  `EditorService`/`EditorEntryPoint` deliberately skipped disposing it on the way out), calls
  `PlayerService.ResumeExistingLevel(PlayerInfo)` and skips the disk reload entirely; otherwise loads
  the level from disk (`LevelLoaderService`) and calls `PlayerService.InitLevel`. `Dispose()` mirrors
  the same branch: the round-trip path only `Stop()`s + `ClearFrame()`s (keeps `GameData.Level`/
  `LevelState` loaded for `EditorEntryPoint`'s resume path), the normal path fully
  `DisposeLevel`/`ClearLevel`s. Has a known open bug noted inline: Android crash on first render of
  the player after level load.

## Folders

- **Services/** — DI singletons, all gameplay-domain, no UXML binding of their own:
  - `GameService` — the simplest lifecycle glue: stops playback once `PlayData.timeLevel` reaches
    `PlayerService.SecondsLength` (via `PlayerService.LevelTimeSimulated`, not `ITickable`).
  - `GameCameraService` — `ITickable`, `IDisposable`. Every tick copies
    `LevelFrameState.FrameInstances.CameraTransform` onto the real Unity `Camera` **and** locks
    `Camera.rect`/aspect to the level's authored target aspect via
    `CameraMath.CalculateCameraTargetRect` — real letterboxing at the rendering level (everything the
    camera draws, including post-processing `Volume`, is naturally confined to the correct aspect;
    nothing to crop/mask afterward). Replaces the older "full-bleed render + black world-space bar
    objects" approach (`InframeCameraBordersService`/`LevelCameraBordersService`, removed — see the
    class's own doc comment). Also sets `Camera.backgroundColor` from
    `LevelFrameState.FrameBackground` each tick (falls back to `Color.black` while
    `!levelInitialized`). `Dispose()` resets `Camera.rect`/aspect on scope teardown.
  - `GameAvatarService` — this screen's `BaseAvatarService` (`Services.Root.Utils`) subclass: owns
    one `AvatarController`, wires `GameCycleService.GameDamage → _controller.Damage` in
    `Initialize()`, spawns/destroys via `InframeAvatarService` on `OnLevelStarted`/`OnLevelStopped`,
    and on `OnLevelSimulated` clamps the avatar's position into the camera view
    (`ClampToCameraView`, a `BaseAvatarService` helper) before pushing collision overlap and the
    resulting `AvatarRunData` into `InframeAvatarService.GetAvatar(_avatarId)`.
- **Views/** — `GameView` (main HUD: progress bar + checkpoint tick marks driven off
  `_gameData.Level.Game.Events.Checkpoints`, pause button, `ITickable` for the progress fill; a
  `ViewParent` rather than a plain `View`, only so it can adopt `TouchControlsView` below),
  `GamePauseView`/`GameResultView` (modal-style `View`s with continue/restart/settings + a
  **three-way exit** — see Conventions below), and `TouchControlsView`.
- **`TouchControlsView` + `TouchJoystickView` are explicitly temporary** — the on-screen phone
  controls: a virtual movement stick and a dash button. `TouchControlsView` owns the dash button and
  hosts the stick as its child; `GameView` is a `ViewParent` solely to own `TouchControlsView`'s
  initialize/dispose lifecycle, and `TouchControlsView` is one for the same reason. Neither holds
  input state anyone reads: both write into `Services.Shared`'s
  `KeybindingsService.VirtualMoveDirection`/`PressVirtualSpace` (that service's own temporary
  virtual-input layer), so **no gameplay code in this assembly knows touch exists** —
  `GameAvatarService` is untouched and still just reads `GetDirection()`/`Keybindings.MoveDirection`.
  Three details worth keeping if this is reworked rather than deleted:
  - pointer callbacks register with `TrickleDown.TrickleDown`, because a `Button`'s `Clickable`
    handles the same events on the same element and stops propagation;
  - `HideImpl`/`DisposeImpl` zero the virtual direction, since a hidden element can never receive
    the `PointerUp` that would release a held stick;
  - the stick's `touch-joystick` element is the whole pick area, so its two visual children stay
    `picking-mode="Ignore"` — the pointer position it reads is local to whichever element got picked.

  The stick's tuning (`MaxTravelPixels`, `DeadZone`) is a pair of `const`s with their own `TODO`:
  they belong on a settings asset once this stops being a placeholder, since a thumb control has to
  be resizable per device. It is fixed-origin and its analog magnitude is discarded — deliberately,
  since `KeybindingsService.MoveDirection` normalizes, exactly as it must for a keyboard.

## Avatar pipeline — now split across three assemblies

The model shapes (`AvatarInitData`/`AvatarRunData`/`AvatarSkinState`/`AvatarEmote`/`AvatarShowMask`/
`AvatarData`/`AvatarSettings`) and the pure-C# per-frame physics/animation math
(`AvatarController`) live in `Services.Shared.Avatars` now, not here — read that folder's own
`CLAUDE.md` for the full pipeline (`AvatarInitData` → one-time layout, `AvatarRunData` → per-frame
pose, `AvatarData.SetRun` → the only place that writes a pose into `LevelState`). The generic
lifecycle glue (`PlayerService` subscriptions, keybinding wiring, `GetDirection`/`ClampToCameraView`
helpers) lives in `Services.Root`'s `BaseAvatarService`; the live-avatar dictionary lives in
`Services.Root`'s `InframeAvatarService` (registered as a true app-wide singleton, not scoped to
this folder). `GameAvatarService` (above) is this screen's thin `BaseAvatarService` subclass —
`Services.GameEditor` has its own sibling subclass for in-editor preview.

## Conventions specific to this folder

- **`BaseAvatarService`/`InframeAvatarService` are defined outside this folder** (`Services.Root`) —
  don't reintroduce a folder-local avatar dictionary or duplicate the lifecycle wiring; subclass
  `BaseAvatarService` the way `GameAvatarService` does.
- **`GameCycleService`/`KeybindingsService`/`PlayerService`/`GameData`/`PlayData`** are all defined
  outside this folder (`Services.Shared`/`Services.Root`) but are the services every file here reads
  most — check those first when a change needs new state rather than adding parallel state locally.
- **Exit flows are three-way, not a single `ScopeManager.Load("Menu")`.** `GamePauseView`/
  `GameResultView` both branch on `GameData.PlayerInfo.LaunchSource` (falls back to
  `LaunchSource.Unknown` if `PlayerInfo` isn't initialized) and show exactly one of three buttons:
  `BackToMenu` (`LaunchSource.Menu` → `ScopeManager.Load("Menu")`), `BackToEditor`
  (`LaunchSource.Editor` → `ScopeManager.Load("Editor")`, deliberately leaving `LaunchSource` as
  `Editor` so `EditorEntryPoint` resumes the same level instead of showing the level picker), or
  `ExitGame` (`LaunchSource.Unknown` → `ApplicationUtils.QuitAsync()`, a real application quit — this
  is the path used when Game was launched directly, e.g. a build with no menu). Keep any new exit
  path consistent with this three-way branch, not a single hardcoded destination.
