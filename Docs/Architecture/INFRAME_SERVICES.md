# Inframe services: per-frame objects outside the level

Split out of `Assets/Code/Services/Root/Utils/AGENTS.md` and `Assets/Code/Services/Root/Services/AGENTS.md`,
which keep the summary and link here.

An "inframe" object is drawn by the same renderer as the level but is not level content - the
avatar, the cursor, the editor's selection outlines and camera-bounds overlay. `Services.Root` owns
the base classes every screen's inframe service derives from and the inframe services every screen
shares (`Services/InframeAvatarService.cs`, `Services/InframeCursorService.cs`, and
`Services/CameraColorService.cs` for the camera background).

## The base classes (`Services.Root/Utils/`)

These abstract classes are **used from other `Services.*` assemblies** (e.g. `Services.GameEditor`'s
`InframeSelectionService`, `InframeCameraRectService`) to hook into `GameData.LevelState`/
`LevelPlayer.LevelFrameState` without each subclass reimplementing create/dispose/tick plumbing. New
per-frame inframe services in other `Services.*` assemblies subclass one of the three
`Utils/Base*InframeService` classes rather than hand-rolling `IInitializable`/`ITickable`, picked by
whether the service needs to exist without a loaded level (`BaseInframeService`/
`BaseInframeServiceNoTick`) or only while a level is playing (`BaseLevelInframeService`).

- **`BaseInframeService`** - `IInitializable, IDisposable, ITickable`. `Create` runs once at scope
  `Initialize`, `Update(ref levelState, ref levelFrameState)` runs every `Tick()` regardless of
  playback (skipped only while either state is uninitialized or `Hidden` is true - hiding is
  `Destroy`/`Create`), `Destroy` runs on scope `Dispose`. Use for overlays/visuals that must exist and
  update regardless of whether a level is currently playing (e.g. selection outlines, camera-bounds
  overlay in the editor - they need to render even while paused).
- **`BaseInframeServiceNoTick`** - same `Create`/`Destroy` lifecycle as above but no `Tick`/`Update`
  at all (`IInitializable, IDisposable` only). Use for inframe objects that are created once and never
  need per-frame updates.
- **`BaseLevelInframeService`** - `IInitializable, IDisposable, ITickable`, but `Create`/`Destroy` are
  wired to `PlayerService.LevelStarted`/`LevelStopped` (not scope `Initialize`/`Dispose`) via a
  `CompositeDisposable` (`Disposables`), and `Update` only runs from `Tick()` while
  `PlayerService.IsStarted`. Use for inframe objects that only make sense while a level is actually
  loaded/playing (they get destroyed and recreated across level loads, not just once per scope). The
  `Menu`/`Game`/`Editor` scopes can all use it - it does not assume the editor is active.
- **`BaseAvatarService`** - `IInitializable, IDisposable`, a 4th base class specifically for driving
  an in-frame player avatar. Wires `PlayerService.LevelStarted`/`LevelStopped`/`LevelSimulated` and
  subscribes to no keybinding at all: movement and dash come from `ControlService` as one
  `AvatarInput` per frame (`GetInput`/`DriveAvatar`, dash a flag on the sample), or from the
  `BotService` when `ActiveBot` names one. Two gates - `AllowSimulation` (`PlayerService.AllowInput`)
  for the bot, the overridable `AllowInput` for the human's hands. Also exposes
  `ClampToCameraView(...)`. `GameAvatarService` (`Services.Game`), `EditorAvatarService`
  (`Services.GameEditor`), `MenuAvatarService` and `SandboxAvatarService` all subclass it instead of
  duplicating the wiring.

**Empty keyframe slices.** All of them read/write `ref GameData.LevelState` and
`ref LevelPlayer.LevelFrameState` directly - per the root `AGENTS.md`'s note on empty keyframe
collections, any `Update` override reading a keyframe slice off `LevelState` must apply the same
`defaults.xxx` fallback as `FrameMath` rather than assuming a non-empty slice.

## `InframeAvatarService`

- `CreateAvatar()`/`DestroyAvatar(id)`/`GetAvatar(id)`/`SetAvatar(id, data)`, owns a
  `Dictionary<int, AvatarData>` keyed by an incrementing counter. Each avatar's `AvatarData`
  (`Services.Shared.Avatars`) takes/returns ids from `InframeObjectIdPool`/`InframeEffectIdPool` and is
  added/removed against `GameData.LevelState` via `LevelStateBuilder`.
- **`AvatarData` is a struct, so `GetAvatar` returns a COPY and every mutation must be stored back with
  `SetAvatar`** - the avatar writes per-frame bookkeeping into itself (`_moveCurveScales`/
  `_dashCurveScales`, the "what did I last write the scale curves with" guard), and dropping that write
  made `SyncScaleCurves` rebuild the curves and bump the effect's `StateVersion` every single frame,
  which made `EffectsProvider` `Reinit` and replay the graph at frame rate - the avatar's move trail
  could never outlive one frame of simulation. A ref-returning getter would remove the round trip, but
  `CollectionsMarshal.GetValueRefOrNullRef` is not in Unity's .NET profile.
- **Registered as a true app-wide singleton** (unlike the old per-scope `Services.Game`-local
  `AvatarService`) so both `Services.Game` and `Services.GameEditor` can share it.

## `InframeCursorService`

The cursor is **a real inframe object in world space**, exactly like the avatar, not a UI overlay: it
is drawn by the same renderer as the level, so it letterboxes with the level, scales with the camera,
sits at a layer relative to level content, and cannot drift away from the thing it is steering the
moment the camera zooms. It exists only while the leading device is in a cursor mode - a
`Direction`-mode device has no cursor by definition, and drawing one there would be a dot that never
moves independently. Its arrival and departure: `Docs/Architecture/AVATAR_MOVEMENT.md`.

## `CameraColorService`

Keeps the real `Camera`'s background in step with whichever screen is up, off `ScopeManager` +
`GameResources`. `Services.Game`'s `GameCameraService` takes the same field over while a level plays;
this is what answers for every screen that has no level.
