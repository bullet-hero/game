# CLAUDE.md - Assets/Code/Services/Game

This file is scoped to `Services.Game` (asmdef), the VContainer scope + UI Toolkit screens for the
**gameplay screen** - the actual "play a level" mode (as opposed to `Services.GameEditor`, the
in-game level editor, or `Services.Menu`). It depends on `Core`, `GamePlayer` (simulation/rendering,
`LevelPlayer`), `Services.Shared`, `Services.Root`, `Shared`. It does NOT depend on `GameEditor`/
`Services.GameEditor` - nothing here should reference the editing/undo-redo domain.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, empty keyframe collections are valid
data, etc.) - this file only adds folder-local context.

This is a small assembly: `GameScope.cs`/`GameEntryPoint.cs`, six services
(`Services/GameAvatarService.cs`/`GameCameraService.cs`/`GameCollidersOnlyService.cs`/`GameService.cs`/
`GameStatisticsService.cs`/`CheckpointService.cs`) plus the unregistered `LoadingBotPrebakeHost.cs`,
three views
(`Views/GameView.cs`/`GamePauseView.cs`/`GameResultView.cs`) plus `BackToOptionsNavigation.cs` - and a
test folder that weighs more than all of it, `Tests/` (`Services.Game.Tests`, the project's only
PlayMode assembly, home of the bot corpus - see below). The avatar model/data types and the
generic per-frame-avatar plumbing used to live here (`Models/`, `Utils/`) but have moved out to
`Services.Shared.Avatars` (data + `AvatarController`) and `Services.Root` (`InframeAvatarService`,
`BaseAvatarService`) so `Services.GameEditor` can share the same avatar pipeline for in-editor
preview - see those two folders' own `CLAUDE.md`s for that side.

## Composition root

- `GameScope.cs` - the `RootChildLifetimeScope` for this screen. It registers no settings asset at
  all any more (`AvatarSettings` is a `RootScope`-level instance shared across screens, see
  `Services.Root`'s `CLAUDE.md`, and `GameSettings` was deleted when its one number became
  `AvatarRules.DamageTimeout`), then `GameCameraService`/
  `GameCollidersOnlyService`/`GameCycleService`/`GameService`/`GameAvatarService`/`CheckpointService`/
  `GameStatisticsService` as singletons, then UI views (`OnScreenControlsView`→`onscreen-controls`
  unmanaged, `GameView`→`game-screen`, `GamePauseView`→`game-pause-view`,
  `GameResultView`→`game-result-screen`), then `GameEntryPoint` last. **The settings screen is
  NOT registered here**: `SettingsView`→`settings-screen`, `ErrorView`→`error-screen` and the views
  the settings screen adopts (the `Controls*View`s, `KeybindingsView`, `ProfileView`, the storage
  rows) are registered once, in `Services.Root`'s `RootScope`, and shared by every screen.
- `GameEntryPoint.cs` - `IAsyncStartable`. Wires the two cross-cutting lifecycle links
  (`PlayerService.LevelStarted → GameCycleService.Start()`, `GameCycleService.GameDeath →
  CheckpointService.OnDeath()` - it used to be an unconditional `PlayerService.Stop()`, and it is one
  call further out now because what a lost run does is a decision, see Checkpoints below), then
  branches on `GameData.IsEditorRoundTrip && GameData.ValidLevel`: if
  true (Game was entered via the in-editor Play button, level's already loaded and
  `EditorService`/`EditorEntryPoint` deliberately skipped disposing it on the way out), calls
  `PlayerService.ResumeExistingLevel(PlayerInfo)` and skips the disk reload entirely; otherwise loads
  the level from disk (`LevelLoaderService`) and calls `PlayerService.InitLevel`. `Dispose()` mirrors
  the same branch: the round-trip path only `Stop()`s + `ClearFrame()`s (keeps `GameData.Level`/
  `LevelState` loaded for `EditorEntryPoint`'s resume path), the normal path fully
  `DisposeLevel`/`ClearLevel`s. Has a known open bug noted inline: Android crash on first render of
  the player after level load.

## Folders

- **Services/** - DI singletons, all gameplay-domain, no UXML binding of their own:
  - `GameService` - the simplest lifecycle glue: stops playback once `PlayData.timeLevel` reaches
    `PlayerService.SecondsDuration` (via `PlayerService.LevelTimeSimulated`, not `ITickable`).
  - `GameCameraService` - `ITickable`, `IDisposable`. Every tick copies
    `LevelFrameState.FrameInstances.CameraTransform` onto the real Unity `Camera` **and** locks
    `Camera.rect`/aspect to the level's authored target aspect via
    `CameraMath.CalculateCameraTargetRect` - real letterboxing at the rendering level (everything the
    camera draws, including post-processing `Volume`, is naturally confined to the correct aspect;
    nothing to crop/mask afterward). Replaces the older "full-bleed render + black world-space bar
    objects" approach (`InframeCameraBordersService`/`LevelCameraBordersService`, removed - see the
    class's own doc comment). Also sets `Camera.backgroundColor` from
    `LevelFrameState.FrameBackground` each tick (falls back to `Color.black` while
    `!levelInitialized`). `Dispose()` resets `Camera.rect`/aspect on scope teardown.
  - `GameCollidersOnlyService` - `IInitializable`, `IDisposable`. Applies
    `GraphicsSettings.CollidersMode` (switch, fill colour, alpha toggle, background) to `LevelPlayer` on
    initialize and on every `GameData.OnSettingsChanged`, and turns post-processing off while the
    mode is on. **`LevelPlayer` is a root singleton, so `Dispose` undoes all of it**: the mode off,
    the forced transparency off, and post-processing back on only if THIS service turned it off -
    which keeps the editor's own post-processing toggle intact on the Game -> Editor round trip. Game
    screen only, by the author's decision; `GamePlayer`'s CLAUDE.md, "Colliders Only", is what it
    switches.
  - `GameAvatarService` - this screen's `BaseAvatarService` (`Services.Root.Utils`) subclass: owns
    one `AvatarController`, wires `GameCycleService.GameDamage → _controller.Damage` in
    `Initialize()`, spawns/destroys via `InframeAvatarService` on `OnLevelStarted`/`OnLevelStopped`,
    and on `OnLevelSimulated` clamps the avatar's position into the camera view
    (`ClampToCameraView`, a `BaseAvatarService` helper) before pushing collision overlap and the
    resulting `AvatarRunData` into `InframeAvatarService.GetAvatar(_avatarId)`. Its **only** bot
    business is one override - `ActiveBot => PlayerInfo.Initialized ? PlayerInfo.Bot :
    BotKind.None`, i.e. which bot this RUN was launched with, defaulting to "nobody chose one" for a
    Game screen entered with no launch behind it. Whether that bot has anything to say this frame is
    `BotService`'s question, asked inside `BaseAvatarService.GetInput`.
  - `CheckpointService` - `ITickable`. What a checkpoint DOES; see Checkpoints below. It also
    carries `Respawned`, which fires for BOTH ways back to a checkpoint - the silent rewind and the
    button - since both are "the player resumed from a checkpoint"; whether it was also a new attempt
    is what `LevelStarted` already answers.
  - `GameStatisticsService` - where a run BEGINS and ENDS, and nothing else. Everything it computes
    lives in `Services.Shared`'s `RunAccumulator`/`StatisticsMath` so it is testable in the ordinary
    EditMode lane; what stays here is the wiring, which is the part that has to answer three traps in
    the player lifecycle. **(1) `LevelStopped` fires on a RESTART** - all three restart paths call
    `Stop()` then `Resume()` synchronously, so the close is DEFERRED by one frame: a `LevelStarted`
    arriving first means it was a restart, a `Tick` arriving first means the run really ended.
    **(2) A death does not end a run** under the default settings, so deaths come from `GameDeath`
    rather than from the ending, progress is a MAXIMUM (a rewind must not lower it) and the life
    count is READ at the close. **(3) An Editor round trip never initializes the level**, so identity
    is read at `LevelStarted` and the final close hangs off `Dispose`. Registered only here, which is
    what structurally keeps the menu's background arena out of the statistics. `MayRecord` is its one
    judgement call: an editor-launched run counts towards attempts and deaths and sets no record.
- **Views/** - `GameView` (main HUD: progress bar + checkpoint notches, pause button,
  `ITickable` for the progress fill alone; a `ViewParent` rather than a
  plain `View`, only so it can adopt `OnScreenControlsView` below), `GamePauseView`/`GameResultView` (modal-style `View`s with
  continue/restart/settings + a **three-way exit** - see Conventions below), and
  `BackToOptionsNavigation` (a static helper both windows share). `OnScreenControlsView` is
  registered here but defined in `Services.Shared`.
- **`OnScreenControlsView` owns nothing, and that is the whole difference** (it lives in
  `Services.Shared/Controls/` now, since the sandbox draws the same stick and button) from the
  `TouchControlsView`/`TouchJoystickView` pair it replaced. Those two OWNED the input: they wrote
  into `KeybindingsService`'s temporary "virtual input" layer, so touch existed as a special case
  inside a service every screen shares. This one only DRAWS - where `Services.Shared`'s
  `OnScreenLayout` says the controls are, and what `ControlService` says the touch driver is
  currently reading - so what a player sees and what the game reads cannot disagree, because they
  are one computation used twice. Two rules that are not style:
  - **every element stays `picking-mode="Ignore"`**: the drivers read raw touches from the Input
    System, and a UI element that accepted a pointer would swallow the very touch it is drawing;
  - **it is shown only when the leading device actually needs it** - a stick under `Touchscreen`
    in `Direction` mode, a dash button under a gyro that binds dash to one. Any other combination
    has the whole screen free for gestures, and a permanent overlay there would cover play area for
    nothing.

## Checkpoints

**Nothing checkpoint-shaped went into `LevelPlayer.Simulate`.** A rewind is not a restart:
`PlayerService.SeekFrame` moves the playhead of a run that is still going and fires nothing, while
`RestartFrom` is what the **Restart from Checkpoint** button in the pause and result windows takes.

`Checkpoint` (SDK, `Level.Game.Events.Checkpoints`) existed since the format did and **nothing
consumed it** - a death stopped playback and opened the result window, whatever the level had
authored. `CheckpointService` is the one place that decides otherwise, and everything below follows
from three questions it answers: which checkpoint a run has reached, what a death does about it, and
where the avatar comes back.

- **The reached checkpoint is DERIVED, never accumulated** - a pure function of the playhead (the
  latest active checkpoint at or before it, `Core`'s `CheckpointMath.TryGetReached`). So a respawn
  seeking BACKWARDS needs nothing undone, and a restart, a scrub or an editor round trip cannot leave
  a stale one behind. The launch's own `LevelPlayerInfo.UseCheckpoints` folds in HERE
  (`CheckpointService.Enabled`) rather than at each reader: off, no checkpoint is ever reached and
  every path falls back to the level's start.
- **A checkpoint can also GRANT, and that half is authored per checkpoint.**
  `Checkpoint.RestoreHealth` (key `heal`, off by default) refills the run's lives the moment the
  playhead CROSSES it - `GameCycleService.RestoreLives`, called from `TrackReached` on the
  transition, so passing a checkpoint heals once rather than every frame spent past it. It is a
  MID-RUN heal and says nothing about the respawn, which restores the count unconditionally on both
  routes anyway; off therefore means exactly what every checkpoint on disk already meant. The ring
  needs no event - `GameAvatarService` pushes `SetLives` every simulated frame. TODO after 1.0.0:
  reviving dead allies is the second grant, commented out on the model until allies exist.
- **A death takes one of two routes, and the PLAYER picks which** -
  `UserSettings.Interface.OpenMenuOnLose`, **off by default**. On, playback stops and
  `GameResultView` appears exactly as it always did. Off, the run rewinds itself: the level clock
  eases to a stop over `RampSeconds` (0.5s), the playhead jumps to the checkpoint, and the clock
  eases back up to the speed the run was launched at.
- **The ramp is `PlayData.speedModifier` and nothing else.** The level clock and every
  `AudioSource`'s pitch already read it, so the music bends down with the level for free and a
  modifier of 0 pauses it (`AudioProvider.UpdateSources`). It is measured in REAL time - it is a
  transition between two states of the level clock and cannot be measured by the clock it is slowing
  down - and it PAUSES with the level, so a respawn never lands behind a pause menu the player is
  still reading.
- **A rewind is not a restart.** `PlayerService.SeekFrame` moves the playhead without firing
  `LevelStopped`, because a screen watching that would put the result window up over a level still
  being played. The three things a restart would have rebuilt are restored by hand instead:
  the playhead, `GameCycleService.Start()` (life count and `IsAlive`), and where the avatar stands.
  The **Restart from Checkpoint** button carried by `GameResultView` AND `GamePauseView` is the
  other entry, and both take `RestartFromCheckpoint` -> `PlayerService.RestartFrom`, playing only the
  ramp's second half. **Their visibility conditions differ and the difference is not cosmetic**: the
  pause window asks only `CheckpointService.HasReached`, since a paused run has not ended, while the
  result window also requires `!GameCycleService.IsAlive` - restarting from a checkpoint after
  FINISHING the level is not a retry of anything. **That button's own call order is load-bearing**:
  `RestartFrom` raises `LevelStarted`, which `CheckpointService` subscribes to in order to cancel a
  ramp left over from the previous run - so the speed-up has to be begun AFTER the restart, or the
  service cancels the ramp it just started and the `speedModifier = 0f` that follows parks the level
  clock at zero with nothing left to raise it. It fails silently and looks like a hung level that
  still takes input, since `speedModifier` multiplies the level clock alone and the avatar moves on
  the inframe one.
- **The respawn position is deferred one frame on purpose** (`GameAvatarService.Respawn`): a
  `CheckpointSpace.Camera` checkpoint is a point inside a SHOT, and the camera it resolves against is
  the one at the checkpoint's own frame, which does not exist until after the seek is simulated. The
  same method drops the control session - a cursor left where the player died would drag the avatar
  straight back out of the checkpoint it was just placed in.
- **The grace window is what stops a respawn loop.** A checkpoint near live content would otherwise
  spend the whole restored life count in the second after the rewind, so `GameCycleService
  .BlockDamage(RampSeconds)` covers exactly the ramp-up.
- **The HUD notches are `GameView`'s**, pooled, styled entirely by `GameStyle.uss`
  (`.checkpoint-tick`/`.checkpoint-tick--reached`), `picking-mode` Ignore like every other element at
  that screen edge, and **not drawn at all when the run turned checkpoints off** - a notch the run
  will never come back to is a promise the bar cannot keep. Every notch at or before the reached one
  lights, not the reached one alone.
- **`Core`'s `CheckpointMath` reads the authored `List<Checkpoint>`**, not `LevelState`'s
  `PlayerGroup.Checkpoints` mirror: a respawn is one managed decision per death, not per-frame work
  in a job. That mirror is still built and still unread - see `CheckpointKeyState`'s own header.

## Health left this screen entirely

There is no health widget here any more - no rail, no pips, no `RefreshHealth`. How many lives a run
has left is drawn **on the avatar**, twice over: the body is a grid of 25 cells that goes dark from
the rim inwards as health falls - a lost cell stays as a dim ghost, so the lit ones read as an amount
(`ShatterGridMath`), and under it sits the dashed hitbox ring the
shell was hiding, where a lit dot is a life in hand (`HitboxRingMath`). `Services.Shared.Avatars`'
own `CLAUDE.md` carries the reasoning for both.

What this screen still owns is the wiring: `GameAvatarService.OnLevelSimulated` pushes
`PlayerInfo.LifeCount` (how many the run was GIVEN, which fixes the segment count) and
`GameCycleService.LifeCount` (how many are LEFT, which lights them) into the controller every frame,
alongside `UserSettings.Interface.HitboxRingOpacity`. Two counts rather than one: reading the second
for both would shrink the ring as it drained instead of dimming it.

**Why it moved.** The rail said nothing about the hitbox, and the hitbox is what a player is actually
reasoning about - `AvatarRules.CollisionScale` is 0.3, a radius of 0.15 against a body drawn 0.5 wide, so the silhouette
overstates it by more than half its area and the old HUD had no way to say so. The ring answers both
questions with one element, in the one place the eye already is.

## The HUD is three switches, and they hide rather than remove

`UserSettings.Interface.ShowGameProgress` / `ShowGamePause` / `ShowGameInterface` (SDK), all
**true by default** so a settings file written before them reads back as the HUD the game
already had - the same additive shape `MenuBackgroundKind.Bot` has, and the reason neither
model generation moved.

- **Zero opacity, never `display` or `visibility`.** Both of those also stop an element being
  picked, and the promise these settings make is that hiding the HUD takes away its picture and
  nothing else: the pause button still accepts a press in the same corner. `GameView` toggles
  the `hud-hidden` class from `GameStyle.uss` rather than writing an inline style, because the
  pause button carries a resting opacity of its own that an inline write would replace.
- **`ShowGameProgress` is the bar alone now.** Health is not on this screen at all (see above), and
  the ring on the avatar has its own control, `Interface.HitboxRingOpacity` - a slider rather than a
  flag, 0 being off.
- **The master goes on the SCREEN ROOT**, so it covers the other two and the on-screen touch
  controls with them. Opacity multiplies down the tree, so the two individual switches keep
  working underneath it and nothing has to reason about which of the three won.
- Applied on load as well as on `GameData.OnSettingsChanged`, for the reason every applier in
  `Services.Root` is: settings are read from disk long before this screen exists and raise no
  event for it.

## Avatar pipeline - now split across three assemblies

The model shapes (`AvatarInitData`/`AvatarRunData`/`AvatarSkinState`/`AvatarEmote`/`AvatarShowMask`/
`AvatarData`/`AvatarSettings`) and the pure-C# per-frame physics/animation math
(`AvatarController`) live in `Services.Shared.Avatars` now, not here - read that folder's own
`CLAUDE.md` for the full pipeline (`AvatarInitData` → one-time layout, `AvatarRunData` → per-frame
pose, `AvatarData.SetRun` → the only place that writes a pose into `LevelState`). The generic
lifecycle glue (`PlayerService` subscriptions, keybinding wiring, `GetInput`/`DriveAvatar`/`ClampToCameraView`
helpers) lives in `Services.Root`'s `BaseAvatarService`; the live-avatar dictionary lives in
`Services.Root`'s `InframeAvatarService` (registered as a true app-wide singleton, not scoped to
this folder). `GameAvatarService` (above) is this screen's thin `BaseAvatarService` subclass -
`Services.GameEditor` has its own sibling subclass for in-editor preview.

## Tests/ - the bot corpus (`Services.Game.Tests`, the project's only PlayMode assembly)

One question, asked of whole real levels: **does the bot get through this one without being touched
once?** `Docs/Bots/README.md` §5 is the design record and `Tests/README.md` the operating manual;
what matters when a change lands in this folder:

- **It runs the real composition** - the Game scene, `RootScope`, `ScopeManager`, this scope,
  `PlayerService`, `GameAvatarService` - because a regression from the wild arrives through that
  graph and a hand-built double would not have it. So a change to `GameScope`'s registrations or to
  `GameEntryPoint`'s branch is a change the corpus runs through.
- **The levels are not in git.** They live in `<project>/TestLevels/BotCorpus/<name>/`, git-ignored,
  overridable with `BH_BOT_CORPUS`. With no corpus the fixture yields one sentinel case and passes -
  absent is never red, so `total: 0` can pass silently.
- **Category `5_extreme`**, outside the default cheap run, and `[Timeout]` 30 minutes. Two facts
  learned the hard way: a corpus run **cannot be interrupted** (exiting Play mode by hand does not
  release the case - every later run answers `busy` until the timeout; only the Test Runner's stop
  button releases it), and it belongs in a **ParrelSync clone** rather than the editor being worked
  in, since both instances resolve the same `levels/__bot_*` staging folder.
- **Determinism is bought with `Time.captureDeltaTime` and a pinned seed** - a bot's own budget
  shrinks when frames get long, so a suite at whatever framerate the editor felt like would measure a
  different, weaker bot on every machine. The seeds live in `BotCorpus.Seeds`; at three of them a
  level's hit count moves by 1-3 under provably neutral changes, so **a count that moved is not a
  defect that was seen**.
- `CorpusLoadTimeTests` measures the load half instead of the play half; `BotRunTrace` is what a
  failure prints, and reading it for a MECHANISM is the only way a tuning conclusion is allowed to
  stand.


## Conventions specific to this folder

- **`BaseAvatarService`/`InframeAvatarService` are defined outside this folder** (`Services.Root`) -
  don't reintroduce a folder-local avatar dictionary or duplicate the lifecycle wiring; subclass
  `BaseAvatarService` the way `GameAvatarService` does.
- **`GameCycleService`/`KeybindingsService`/`PlayerService`/`GameData`/`PlayData`** are all defined
  outside this folder (`Services.Shared`/`Services.Root`) but are the services every file here reads
  most - check those first when a change needs new state rather than adding parallel state locally.
- **Exit flows are three-way, not a single `ScopeManager.Load("Menu")`.** `GamePauseView`/
  `GameResultView` both branch on `GameData.PlayerInfo.LaunchSource` (falls back to
  `LaunchSource.Unknown` if `PlayerInfo` isn't initialized) and show exactly one of three buttons:
  `BackToMenu` (`LaunchSource.Menu` → `ScopeManager.Load("Menu")`), `BackToEditor`
  (`LaunchSource.Editor` → `ScopeManager.Load("Editor")`, deliberately leaving `LaunchSource` as
  `Editor` so `EditorEntryPoint` resumes the same level instead of showing the level picker), or
  `ExitGame` (`LaunchSource.Unknown` → `ApplicationUtils.QuitAsync()`, a real application quit - this
  is the path used when Game was launched directly, e.g. a build with no menu). Keep any new exit
  path consistent with this three-way branch, not a single hardcoded destination.
  **`Back to Options` sits above that exit** in both windows, shown for `Menu` and `Editor` only
  (`Views/BackToOptionsNavigation`). It keeps `PlayerInfo` - those ARE the options - and raises
  `GameData.RequestReturnToLaunchOptions`; the menu's `MenuEntryPoint` then opens the browser plus
  `LevelView`, which seeds its controls from `TryTakeLaunchOptions`, and `EditorEntryPoint`'s round
  trip opens Level Settings on its Play tab (`LevelSettingsView.ShowPlayTab`) with the same values.
