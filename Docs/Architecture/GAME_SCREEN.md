# The gameplay screen (`Services.Game`)

Split out of `Assets/Code/Services/Game/AGENTS.md`, which keeps the summary and links here.

`Services.Game` (asmdef) is the VContainer scope + UI Toolkit screens for the **gameplay screen** -
the actual "play a level" mode, as opposed to `Services.GameEditor` (the in-game level editor) or
`Services.Menu`. It depends on `Core`, `GamePlayer` (simulation/rendering, `LevelPlayer`),
`Services.Shared`, `Services.Root`, `Shared`, and NOT on `GameEditor`/`Services.GameEditor` -
nothing here references the editing/undo-redo domain.

It is a small assembly: `GameScope.cs`/`GameEntryPoint.cs`, six services
(`Services/GameAvatarService.cs`/`GameCameraService.cs`/`GameCollidersOnlyService.cs`/`GameService.cs`/
`GameStatisticsService.cs`/`CheckpointService.cs`) plus the unregistered `LoadingBotPrebakeHost.cs`,
three views (`Views/GameView.cs`/`GamePauseView.cs`/`GameResultView.cs`) plus
`BackToOptionsNavigation.cs` - and a test folder that weighs more than all of it, `Tests/`
(`Services.Game.Tests`, the project's only PlayMode assembly, home of the bot corpus). The avatar
model/data types and the generic per-frame-avatar plumbing are not here (this folder's old `Models/`
and `Utils/` are gone): they live in
`Services.Shared.Avatars` (data + `AvatarController`) and `Services.Root` (`InframeAvatarService`,
`BaseAvatarService`), so `Services.GameEditor` shares the same avatar pipeline for in-editor preview.

Checkpoints - what a death does and where a run comes back to - are `CHECKPOINTS.md`.

## Composition root

- `GameScope.cs` - the `RootChildLifetimeScope` for this screen. It registers no settings asset at
  all (`AvatarSettings` is a `RootScope`-level instance shared across screens, see `Services.Root`'s
  `AGENTS.md`, and the one number `GameSettings` held is `AvatarRules.DamageTimeout` now), then
  `GameCameraService`/`GameCollidersOnlyService`/`GameCycleService`/`GameService`/`GameAvatarService`/
  `CheckpointService`/`GameStatisticsService` as singletons, then UI views
  (`OnScreenControlsView`→`onscreen-controls` unmanaged, `GameView`→`game-screen`,
  `GamePauseView`→`game-pause-view`, `GameResultView`→`game-result-screen`), then `GameEntryPoint`
  last. **The settings screen is NOT registered here**: `SettingsView`→`settings-screen`,
  `ErrorView`→`error-screen` and the views the settings screen adopts (the `Controls*View`s,
  `KeybindingsView`, `ProfileView`, the storage rows) are registered once, in `Services.Root`'s
  `RootScope`, and shared by every screen.
- `GameEntryPoint.cs` - `IAsyncStartable`. Wires the two cross-cutting lifecycle links
  (`PlayerService.LevelStarted → GameCycleService.Start()`, `GameCycleService.GameDeath →
  CheckpointService.OnDeath()`), then branches on `GameData.IsEditorRoundTrip && GameData.ValidLevel`:
  if true (Game was entered via the in-editor Play button, the level is already loaded and
  `EditorService`/`EditorEntryPoint` deliberately skipped disposing it on the way out), calls
  `PlayerService.ResumeExistingLevel(PlayerInfo)` and skips the disk reload entirely; otherwise loads
  the level from disk (`LevelLoaderService`) and calls `PlayerService.InitLevel`. `Dispose()` mirrors
  the same branch: the round-trip path only `Stop()`s + `ClearFrame()`s (keeps `GameData.Level`/
  `LevelState` loaded for `EditorEntryPoint`'s resume path), the normal path fully
  `DisposeLevel`/`ClearLevel`s. Has a known open bug noted inline: Android crash on first render of
  the player after level load.

## Services

DI singletons, all gameplay-domain, no UXML binding of their own.

- `GameService` - the simplest lifecycle glue: stops playback once `PlayData.timeLevel` reaches
  `PlayerService.SecondsDuration` (via `PlayerService.LevelTimeSimulated`, not `ITickable`).
- `GameCameraService` - `ITickable`, `IDisposable`. Every tick copies
  `LevelFrameState.FrameInstances.CameraTransform` onto the real Unity `Camera` **and** locks
  `Camera.rect`/aspect to the level's authored target aspect via
  `CameraMath.CalculateCameraTargetRect` - real letterboxing at the rendering level (everything the
  camera draws, including post-processing `Volume`, is naturally confined to the correct aspect;
  nothing to crop/mask afterward). It replaced the "full-bleed render + black world-space bar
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
  screen only, by the author's decision; `GamePlayer`'s AGENTS.md, "Colliders Only", is what it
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
- `CheckpointService` - `ITickable`. What a checkpoint DOES; `CHECKPOINTS.md`.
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
  judgement call: an editor-launched run counts towards attempts and deaths and sets no record. The
  design record is `Docs/Issues/STATISTICS_HISTORY.md`.

## Views

`GameView` (main HUD: progress bar + checkpoint notches, pause button, `ITickable` for the progress
fill alone; a `ViewParent` rather than a plain `View`, only so it can adopt `OnScreenControlsView`
below), `GamePauseView`/`GameResultView` (modal-style `View`s with continue/restart/settings + a
**three-way exit**, see "Exit flows" below), and `BackToOptionsNavigation` (a static helper both
windows share). `OnScreenControlsView` is registered here but defined in `Services.Shared`.

### `OnScreenControlsView` owns nothing

That is the whole difference (it lives in `Services.Shared/Controls/`, since the sandbox draws the
same stick and button) from the `TouchControlsView`/`TouchJoystickView` pair it replaced. Those two
OWNED the input: they wrote into `KeybindingsService`'s temporary "virtual input" layer, so touch
existed as a special case inside a service every screen shares. This one only DRAWS - where
`Services.Shared`'s `OnScreenLayout` says the controls are, and what `ControlService` says the touch
driver is currently reading - so what a player sees and what the game reads cannot disagree, because
they are one computation used twice. Two rules that are not style:

- **every element stays `picking-mode="Ignore"`**: the drivers read raw touches from the Input
  System, and a UI element that accepted a pointer would swallow the very touch it is drawing;
- **it is shown only when the leading device actually needs it** - a stick under `Touchscreen`
  in `Direction` mode, a dash button under a gyro that binds dash to one. Any other combination
  has the whole screen free for gestures, and a permanent overlay there would cover play area for
  nothing.

## Health is drawn on the avatar, not on this screen

There is no health widget here - no rail, no pips, no `RefreshHealth`. How many lives a run has left
is drawn **on the avatar**, twice over: the body is a grid of 25 cells that goes dark from the rim
inwards as health falls - a lost cell stays as a dim ghost, so the lit ones read as an amount
(`ShatterGridMath`), and under it sits the dashed hitbox ring the shell was hiding, where a lit dot
is a life in hand (`HitboxRingMath`). `Services.Shared.Avatars`' own `AGENTS.md` and
`Docs/Issues/AVATAR_HUD_HISTORY.md` carry the reasoning for both.

What this screen owns is the wiring: `GameAvatarService.OnLevelSimulated` pushes
`PlayerInfo.LifeCount` (how many the run was GIVEN, which fixes the segment count) and
`GameCycleService.LifeCount` (how many are LEFT, which lights them) into the controller every frame,
alongside `UserSettings.Interface.HitboxRingOpacity`. Two counts rather than one: reading the second
for both would shrink the ring as it drained instead of dimming it.

**Why it is on the avatar.** A rail says nothing about the hitbox, and the hitbox is what a player is
actually reasoning about - the collision circle is `AvatarRules.CollisionScale` of the drawn body, so
the silhouette overstates it by more than half its area and a screen-edge HUD had no way to say so.
The ring answers both questions with one element, in the one place the eye already is.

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
- **`ShowGameProgress` is the bar alone.** Health is not on this screen at all (see above), and
  the ring on the avatar has its own control, `Interface.HitboxRingOpacity` - a slider rather than a
  flag, 0 being off.
- **The master goes on the SCREEN ROOT**, so it covers the other two and the on-screen touch
  controls with them. Opacity multiplies down the tree, so the two individual switches keep
  working underneath it and nothing has to reason about which of the three won.
- Applied on load as well as on `GameData.OnSettingsChanged`, for the reason every applier in
  `Services.Root` is: settings are read from disk long before this screen exists and raise no
  event for it.

## Avatar pipeline - split across three assemblies

The model shapes (`AvatarInitData`/`AvatarRunData`/`AvatarSkinState`/`AvatarEmote`/`AvatarShowMask`/
`AvatarData`/`AvatarSettings`) and the pure-C# per-frame physics/animation math
(`AvatarController`) live in `Services.Shared.Avatars` - read that folder's own `AGENTS.md` for the
full pipeline (`AvatarInitData` → one-time layout, `AvatarRunData` → per-frame pose,
`AvatarData.SetRun` → the only place that writes a pose into `LevelState`). The generic lifecycle
glue (`PlayerService` subscriptions, keybinding wiring, `GetInput`/`DriveAvatar`/`ClampToCameraView`
helpers) lives in `Services.Root`'s `BaseAvatarService`; the live-avatar dictionary lives in
`Services.Root`'s `InframeAvatarService` (registered as a true app-wide singleton, not scoped to
this folder). `GameAvatarService` is this screen's thin `BaseAvatarService` subclass -
`Services.GameEditor` has its own sibling subclass for in-editor preview.

- **Do not reintroduce a folder-local avatar dictionary** or duplicate the lifecycle wiring;
  subclass `BaseAvatarService` the way `GameAvatarService` does.
- **`GameCycleService`/`KeybindingsService`/`PlayerService`/`GameData`/`PlayData`** are all defined
  outside this folder (`Services.Shared`/`Services.Root`) but are the services every file here reads
  most - check those first when a change needs new state rather than adding parallel state locally.

## Exit flows are three-way

Not a single `ScopeManager.Load("Menu")`. `GamePauseView`/`GameResultView` both branch on
`GameData.PlayerInfo.LaunchSource` (falls back to `LaunchSource.Unknown` if `PlayerInfo` isn't
initialized) and show exactly one of three buttons:

- `BackToMenu` (`LaunchSource.Menu` → `ScopeManager.Load("Menu")`);
- `BackToEditor` (`LaunchSource.Editor` → `ScopeManager.Load("Editor")`, deliberately leaving
  `LaunchSource` as `Editor` so `EditorEntryPoint` resumes the same level instead of showing the
  level picker);
- `ExitGame` (`LaunchSource.Unknown` → `ApplicationUtils.QuitAsync()`, a real application quit - the
  path used when Game was launched directly, e.g. a build with no menu).

Keep any new exit path consistent with this three-way branch, not a single hardcoded destination.

**`Back to Options` sits above that exit** in both windows, shown for `Menu` and `Editor` only
(`Views/BackToOptionsNavigation`). It keeps `PlayerInfo` - those ARE the options - and raises
`GameData.RequestReturnToLaunchOptions`; the menu's `MenuEntryPoint` then opens the browser plus
`LevelView`, which seeds its controls from `TryTakeLaunchOptions`, and `EditorEntryPoint`'s round
trip opens Level Settings on its Play tab (`LevelSettingsView.ShowPlayTab`) with the same values.

## `Tests/` - the bot corpus

`Services.Game.Tests`, the project's only PlayMode assembly. One question, asked of whole real
levels: **does the bot get through this one without being touched once?** `Docs/Bots/README.md` §5
is the design record and `Assets/Code/Services/Game/Tests/README.md` the operating manual; what
matters when a change lands in this folder:

- **It runs the real composition** - the Game scene, `RootScope`, `ScopeManager`, this scope,
  `PlayerService`, `GameAvatarService`. So a change to `GameScope`'s registrations or to
  `GameEntryPoint`'s branch is a change the corpus runs through.
- **The levels are not in git** (`<project>/TestLevels/BotCorpus/<name>/`, overridable with
  `BH_BOT_CORPUS`). With no corpus the fixture yields one sentinel case and passes - absent is never
  red, so `total: 0` can pass silently.
- **Category `5_extreme`** and `[Timeout]` 30 minutes. A corpus run **cannot be interrupted**, and it
  belongs in a **ParrelSync clone**, since both instances resolve the same `levels/__bot_*` staging
  folder (both in `Docs/Bots/README.md` §5).
- **Determinism is bought with `Time.captureDeltaTime` and a pinned seed.** The seeds live in
  `BotCorpus.Seeds`; at three of them a level's hit count moves by 1-3 under provably neutral
  changes, so **a count that moved is not a defect that was seen**.
- `CorpusLoadTimeTests` measures the load half instead of the play half; `BotRunTrace` is what a
  failure prints, and reading it for a MECHANISM is the only way a tuning conclusion is allowed to
  stand.
