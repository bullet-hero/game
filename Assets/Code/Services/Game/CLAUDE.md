# CLAUDE.md — Assets/Code/Services/Game

This file is scoped to `Services.Game` (asmdef), the VContainer scope + UI Toolkit screens for the
**gameplay screen** — the actual "play a level" mode (as opposed to `Services.GameEditor`, the
in-game level editor, or `Services.Menu`). It depends on `Core`, `GamePlayer` (simulation/rendering,
`LevelPlayer`), `Services.Shared`, `Services.Root`, `Shared`. It does NOT depend on `GameEditor`/
`Services.GameEditor` — nothing here should reference the editing/undo-redo domain.

Read root `CLAUDE.md` first for project-wide rules (only `.cs`/`.md` edits, no `.asmdef` creation,
English-only comments, empty keyframe collections are valid data, etc.) — this file only adds
folder-local context.

This is a small assembly (~18 files): its whole job is (a) drive the avatar (player-controlled
character) each frame and (b) wire the play/pause/result HUD around `PlayerService`/`GameCycleService`
(both in `Services.Root`/`Services.Shared`, not this folder).

## Composition root

- `GameScope.cs` — the `RootChildLifetimeScope` for this screen. Registers `GameSettings`/
  `AvatarSettings` as instances, then every singleton service in this folder, then UI views
  (`GameView`→`game-screen`, `GamePauseView`→`game-pause-view`, `GameResultView`→`game-result-screen`,
  plus the shared `SettingsView`→`settings-screen`), then `GameEntryPoint` last.
- `GameEntryPoint.cs` — `IAsyncStartable`: loads the level (`LevelLoaderService`), calls
  `PlayerService.InitLevel`, shows `GameView`, and wires the two cross-cutting lifecycle links:
  `PlayerService.LevelStarted → GameCycleService.Start()` and `GameCycleService.GameDeath →
  PlayerService.Stop()`. `Dispose()` tears the level back down (`DisposeLevel`/`ClearLevel`). Has a
  known open bug noted inline: Android crash on first render of the player after level load.

## Folders

- **Services/** — DI singletons, all gameplay-domain, no UXML binding of their own:
  - `GameService` — the simplest lifecycle glue: stops playback once `PlayData.timeLevel` reaches
    `PlayerService.SecondsLength`.
  - `GameCameraService` — `ITickable`; every tick copies `LevelFrameState.FrameInstances.CameraTransform`
    onto the real Unity `Camera` (only while `PlayData.levelInitialized`).
  - `AvatarService` — the central player-input/avatar-lifecycle service (see below).
  - `InframeAvatarService` — owns the `Dictionary<int, AvatarData>` of live avatars (currently always
    exactly one, but written to support more), each keyed by a locally-incrementing int id (NOT
    `ObjectId`). `CreateAvatar`/`DestroyAvatar`/`GetAvatar` are the only entry points — never touch
    `AvatarData` instances directly from outside this service.
  - `LevelCameraBordersService` — draws the two black letterbox/pillarbox bars (`_leftObjectId`/
    `_rightObjectId`, plain textured rects reparented under `ObjectId.Camera`) so the level always
    reads as a fixed aspect ratio regardless of the real screen aspect; recomputed every tick from
    `CameraMath.GetRealAspect()` vs. `levelState.Camera.ScreenLimit.GetGameAspect()`. Has two open
    TODOs about a one-frame lag on fast camera zoom (see file header comment) — check those before
    touching camera-transition code.
- **Views/** — `GameView` (main HUD: progress bar + checkpoint tick marks driven off
  `_gameData.Level.Game.Events.Checkpoints`, pause button, `ITickable` for the progress fill),
  `GamePauseView`/`GameResultView` (simple modal-style `View`s with continue/restart/settings/exit
  buttons; both route "exit" through `ScopeManager.Load("Menu")`).
- **Models/** — plain data (see "Avatar model shapes" below): `AvatarInitData`, `AvatarRunData`,
  `AvatarSkinState`, `AvatarEmote`, `AvatarShowMask` ([Flags] visibility mask), `AvatarData` (the
  `ObjectId`-holding struct that actually writes into `LevelState`), `AvatarSettings`
  (`ScriptableObject`, the SO wiring all the above `Default`s + `AvatarService.Settings`).
- **Utils/** — `AvatarController`: pure C# (no DI/UniRx), the actual per-frame avatar physics/animation
  math (movement, dash, blink, squish, emote blending). Owns its private nested `TimePoint` struct
  for cooldown/duration bookkeeping (dash cooldown, damage/blink/stop timers).

## Avatar model shapes (read together — they form one pipeline)

- **`AvatarInitData`** — one-time-per-spawn `RectTransform2D`/`EffectState` layout for every avatar
  sub-object (background, shadow, 3 effects, eyes+eyelids+eye-texts×2, 4 corner texts, hands). Set
  once in `AvatarData.Add`, and again defensively every frame under `#if DEBUG` in
  `AvatarService.OnLevelSimulated` (`SetInitData`) — that debug re-apply is intentional, for tuning
  `AvatarSettings.InitData` live in a build without restarting the level.
- **`AvatarRunData`** — the per-frame *pose* (`avatarPosition`/`avatarAngle`/`avatarScale`, eye/hand/
  text positions and angles, which effects should render, blink/squish amounts). `AvatarController`
  computes this every `UpdateAvatar` call; `AvatarService.OnLevelSimulated` then hands it to
  `AvatarData.SetRun`, which is the only place that writes it into `LevelState` (`Instances.Positions/
  Rotations/Scales`, `EffectInstances.*States`, `TextInstances.Texts`).
- **`AvatarSkinState`** — cosmetic-only (texture id + 7 colors); applied once via `AvatarData.SetSkin`
  (also re-applied every frame under `#if DEBUG` for the same live-tuning reason as `InitData`).
- **`AvatarEmote`** — eyelid values + up to 6 text strings for one named expression; `AvatarController`
  cross-fades the active emote toward a target emote via `MoveTo` (lerp on eyelids, snap on text).
  Only `FallbackEmote`/a damage-driven default emote exist today — `SetEmote`/custom emotes are wired
  in `AvatarController` but not yet driven by any content-facing feature (see the `// TODO finish it`
  in `AvatarEmote.cs` — animated/authorable emotes are future work, not a bug).
- **`AvatarShowMask`** — `[Flags]` visibility toggle (`Background`/`Eyes`/`Eyelids`/`EyeTexts`/`Hands`/
  `CornerTexts`/`Shadows`) checked via `(mask & Flag) == Flag` in `AvatarData.SetRun`; drives
  `LevelState.Instances.Visibles`, not opacity/scale.
- **`AvatarData`** — the only type in this folder that touches `ObjectId`s and `ref LevelState`
  directly: `TakeIds`/`ReturnIds` (checkout/return every sub-object id from `LevelStateInframePool`,
  in a fixed, mirrored order — return order is exactly reversed `TakeIds` order, keep them in sync if
  you add a sub-object), `Add`/`Remove` (build/tear down the actual inframe instance hierarchy via
  `LevelStateBuilder`), `SetInitData`/`SetSkin`/`SetRun` (push each model above into `LevelState`).

## Central service (read before touching avatar behavior)

- **`AvatarService`** — owns one `AvatarController` and drives its whole lifecycle off
  `PlayerService`'s UniRx events: `LevelStarted` → `_controller.Reset()` + spawn via
  `InframeAvatarService.CreateAvatar()`; `LevelStopped` → clear the collision overlap + destroy the
  avatar; `LevelSimulated(frameChanged)` → (only if `PlayerService.AllowInput`) read
  `KeybindingsService.MoveDirection`, call `_controller.UpdateAvatar`, push the resulting collision
  radius into `_player.OverlapDetectionProvider.UpdateOverlap`, then push `RunData` into the current
  frame's `AvatarData` via `InframeAvatarService.GetAvatar(_avatarId)`. Input keybindings
  (`Interact`/`Space`/`Shift`) all early-out on `!_playerService.AllowInput` before touching
  `_controller`. Also nests `AvatarService.Settings` (a plain serializable class, not a
  `ScriptableObject` itself) — all the tunable numbers `AvatarController`/`AvatarData` read, exposed
  on `AvatarSettings.ControllerSettings`.

## Conventions specific to this folder

- **`BaseLevelInframeService`** (`Services.Root.Utils`) is the base class for any singleton that
  needs to create/update/destroy its own inframe object(s) in lockstep with level play/stop
  (`LevelCameraBordersService` is the only current user in this folder): implement `Create`/`Destroy`/
  `Update(ref LevelState, ref LevelFrameState)`; the base class wires `PlayerService.LevelStarted`/
  `LevelStopped`→Create/Destroy and gates `Update` on `PlayerService.IsStarted` automatically. Don't
  confuse with `BaseInframeService`/`BaseInframeServiceNoTick` (same `Services.Root.Utils` folder,
  used by `Services.GameEditor` instead) — same shape, different base for a different screen.
- **`InframeAvatarService`'s int avatar ids are NOT `ObjectId`s** — they're a purely local counter key
  into its own dictionary. `ObjectId`s live inside the `AvatarData` the dictionary holds.
- **Debug-only re-apply pattern**: `AvatarService.OnLevelSimulated` re-calls `SetInitData`/`SetSkin`
  every frame under `#if DEBUG` purely so `AvatarSettings` tuning changes are visible live without
  restarting the level — don't "clean this up" by moving it to a one-shot call, and don't add
  anything expensive there since it's meant to be stripped from release builds.
- **`GameCycleService`/`KeybindingsService`/`PlayerService`/`GameData`/`PlayData`** are all defined
  outside this folder (`Services.Shared`/`Services.Root`) but are the services every file here reads
  most — check those first when a change needs new state rather than adding parallel state locally.
- Exit flows (`GamePauseView`/`GameResultView`) always go through `ScopeManager.Load("Menu")`, never
  a raw scene load — keep new exit paths consistent with that.
