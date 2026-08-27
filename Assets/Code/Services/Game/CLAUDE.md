# CLAUDE.md — Assets/Code/Services/Game

This file is scoped to `Services.Game` (asmdef), the VContainer scope + UI Toolkit screens for the
**gameplay screen** — the actual "play a level" mode (as opposed to `Services.GameEditor`, the
in-game level editor, or `Services.Menu`). It depends on `Core`, `GamePlayer` (simulation/rendering,
`LevelPlayer`), `Services.Shared`, `Services.Root`, `Shared`. It does NOT depend on `GameEditor`/
`Services.GameEditor` — nothing here should reference the editing/undo-redo domain.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) — this file only adds folder-local context.

This is a small assembly: `GameScope.cs`/`GameEntryPoint.cs`, three services
(`Services/GameAvatarService.cs`/`GameCameraService.cs`/`GameService.cs`), four views
(`Views/GameView.cs`/`GamePauseView.cs`/`GameResultView.cs`/`OnScreenControlsView.cs`) — and a
test folder that weighs more than all of it, `Tests/` (`Services.Game.Tests`, the project's only
PlayMode assembly, home of the bot corpus — see below). The avatar model/data types and the
generic per-frame-avatar plumbing used to live here (`Models/`, `Utils/`) but have moved out to
`Services.Shared.Avatars` (data + `AvatarController`) and `Services.Root` (`InframeAvatarService`,
`BaseAvatarService`) so `Services.GameEditor` can share the same avatar pipeline for in-editor
preview — see those two folders' own `CLAUDE.md`s for that side.

## Composition root

- `GameScope.cs` — the `RootChildLifetimeScope` for this screen. Registers `GameSettings` as an
  instance (NOT `AvatarSettings` — that's now a `RootScope`-level instance shared across screens,
  see `Services.Root`'s `CLAUDE.md`), then `KeybindingsService`/`GameCameraService`/
  `GameCycleService`/`GameService`/`GameAvatarService` as singletons, then UI views (`GameView`→
  `game-screen`, `OnScreenControlsView`→`onscreen-controls`, `GamePauseView`→`game-pause-view`,
  `GameResultView`→`game-result-screen`), then `GameEntryPoint` last. **The settings screen is not
  one view but a dozen**, all of them defined in `Services.Root.Views` and all registered here
  verbatim the way `MenuScope`/`EditorScope` register them: `SettingsView`→`settings-screen`,
  `ErrorView`→`error-screen`, `KeybindingsView`→`keybindings-panel`, and the eight
  `Controls*View`s (active summary, common, priority, one group per device, unsupported, device
  panel). A view added to that screen has to be added to all three scopes — there is no shared
  registration helper.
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
    resulting `AvatarRunData` into `InframeAvatarService.GetAvatar(_avatarId)`. Its **only** bot
    business is one override — `ActiveBot => PlayerInfo.Initialized ? PlayerInfo.Bot :
    BotKind.None`, i.e. which bot this RUN was launched with, defaulting to "nobody chose one" for a
    Game screen entered with no launch behind it. Whether that bot has anything to say this frame is
    `BotService`'s question, asked inside `BaseAvatarService.GetInput`.
- **Views/** — `GameView` (main HUD: progress bar + checkpoint tick marks driven off
  `_gameData.Level.Game.Events.Checkpoints`, pause button, `ITickable` for the progress fill; a
  `ViewParent` rather than a plain `View`, only so it can adopt `OnScreenControlsView` below),
  `GamePauseView`/`GameResultView` (modal-style `View`s with continue/restart/settings + a
  **three-way exit** — see Conventions below), and `OnScreenControlsView`.
- **`OnScreenControlsView` owns nothing, and that is the whole difference** from the
  `TouchControlsView`/`TouchJoystickView` pair it replaced. Those two OWNED the input: they wrote
  into `KeybindingsService`'s temporary "virtual input" layer, so touch existed as a special case
  inside a service every screen shares. This one only DRAWS — where `Services.Shared`'s
  `OnScreenLayout` says the controls are, and what `ControlService` says the touch driver is
  currently reading — so what a player sees and what the game reads cannot disagree, because they
  are one computation used twice. Two rules that are not style:
  - **every element stays `picking-mode="Ignore"`**: the drivers read raw touches from the Input
    System, and a UI element that accepted a pointer would swallow the very touch it is drawing;
  - **it is shown only when the leading device actually needs it** — a stick under `Touchscreen`
    in `Direction` mode, a dash button under a gyro that binds dash to one. Any other combination
    has the whole screen free for gestures, and a permanent overlay there would cover play area for
    nothing.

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

## Tests/ — the bot corpus (`Services.Game.Tests`, the project's only PlayMode assembly)

One question, asked of whole real levels: **does the bot get through this one without being touched
once?** `Docs/Bots/README.md` §5 is the design record and `Tests/README.md` the operating manual;
what matters when a change lands in this folder:

- **It runs the real composition** — the Game scene, `RootScope`, `ScopeManager`, this scope,
  `PlayerService`, `GameAvatarService` — because a regression from the wild arrives through that
  graph and a hand-built double would not have it. So a change to `GameScope`'s registrations or to
  `GameEntryPoint`'s branch is a change the corpus runs through.
- **The levels are not in git.** They live in `<project>/TestLevels/BotCorpus/<name>/`, git-ignored,
  overridable with `BH_BOT_CORPUS`. With no corpus the fixture yields one sentinel case and passes —
  absent is never red, so `total: 0` can pass silently.
- **Category `5_extreme`**, outside the default cheap run, and `[Timeout]` 30 minutes. Two facts
  learned the hard way: a corpus run **cannot be interrupted** (exiting Play mode by hand does not
  release the case — every later run answers `busy` until the timeout; only the Test Runner's stop
  button releases it), and it belongs in a **ParrelSync clone** rather than the editor being worked
  in, since both instances resolve the same `levels/__bot_*` staging folder.
- **Determinism is bought with `Time.captureDeltaTime` and a pinned seed** — a bot's own budget
  shrinks when frames get long, so a suite at whatever framerate the editor felt like would measure a
  different, weaker bot on every machine. The seeds live in `BotCorpus.Seeds`; at three of them a
  level's hit count moves by 1–3 under provably neutral changes, so **a count that moved is not a
  defect that was seen**.
- `CorpusLoadTimeTests` measures the load half instead of the play half; `BotRunTrace` is what a
  failure prints, and reading it for a MECHANISM is the only way a tuning conclusion is allowed to
  stand.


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
