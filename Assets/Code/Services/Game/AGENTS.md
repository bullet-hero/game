# AGENTS.md - `Assets/Code/Services/Game`

Read root `AGENTS.md` first - it carries the project-wide rules. This file is folder-local:
`Services.Game`, the scope and screens of the gameplay screen. It depends on `Core`, `GamePlayer`,
`Services.Shared`, `Services.Root`, `Shared` - **never** on `GameEditor`/`Services.GameEditor`.

## Folder index

- `GameScope.cs` / `GameEntryPoint.cs` - the composition root and the editor-round-trip branch.
- `Services/` - DI singletons: camera letterbox, Colliders Only, the avatar, checkpoints, statistics,
  end-of-level glue. No UXML of their own.
- `Views/` - the HUD (`GameView`), the pause and result windows, `BackToOptionsNavigation`.
- `Tests/` - `Services.Game.Tests`, the project's only PlayMode assembly: the bot corpus.

## Invariants and traps

- **The settings screen is NOT registered here** - `SettingsView`, `ErrorView` and the views it adopts
  are `RootScope`'s, shared by every screen. `GameScope` registers no settings asset either.
- **`GameEntryPoint` branches on `GameData.IsEditorRoundTrip && GameData.ValidLevel`**: round trip ->
  `ResumeExistingLevel`, no disk reload, and `Dispose()` only `Stop()`s + `ClearFrame()`s; otherwise
  `InitLevel` and a full `DisposeLevel`/`ClearLevel`. Known open bug inline: Android crash on first
  render of the player after level load.
- **`GameCollidersOnlyService` undoes everything in `Dispose`** - `LevelPlayer` is a root singleton;
  post-processing goes back on only if THIS service turned it off (the editor's toggle survives).
- **Checkpoints are decided in `CheckpointService`, never in `LevelPlayer.Simulate`.** The reached one
  is derived from the playhead (`CheckpointMath.TryGetReached`); a rewind is `SeekFrame`, not a
  restart; Restart from Checkpoint must begin the speed-up AFTER `RestartFrom`, or the level clock
  parks at zero silently; the pause and result windows show that button under different conditions;
  the respawn position is deferred one frame; `BlockDamage(RampSeconds)` stops a respawn loop.
- **`GameStatisticsService` answers three lifecycle traps**: `LevelStopped` fires on a restart (close
  deferred one frame), a death does not end a run, an editor round trip never initializes the level.
  Registered only here, which keeps the menu arena out of the statistics.
- **`OnScreenControlsView` only draws**: every element `picking-mode="Ignore"`, shown only when the
  leading device needs it.
- **The HUD switches hide by zero opacity (`hud-hidden`), never `display`/`visibility`** - a hidden
  pause button still takes a press. The master switch sits on the screen root.
- **Health is on the avatar**; this screen pushes TWO counts every frame (`PlayerInfo.LifeCount`
  given, `GameCycleService.LifeCount` left) - one for both shrinks the ring instead of dimming it.
- **Subclass `BaseAvatarService`**; never add a folder-local avatar dictionary or parallel state
  beside `GameCycleService`/`PlayerService`/`GameData`/`PlayData`.
- **Exits are three-way on `LaunchSource`** (Menu / Editor / Unknown = real quit), with
  `Back to Options` above them for Menu and Editor. Keep any new exit inside that branch.
- **The corpus runs the real composition**, so a `GameScope` or `GameEntryPoint` change is a corpus
  change. Its levels are not in git (`total: 0` passes), a run cannot be interrupted, it belongs in a
  ParrelSync clone, and a hit count that moves by 1-3 under neutral changes is not a defect.

## Docs

- `Docs/Architecture/GAME_SCREEN.md` - the full description: composition root, every service, the
  views, the HUD switches, health wiring, the avatar split, exit flows, corpus notes.
- `Docs/Architecture/CHECKPOINTS.md` - where a lost run comes back to, and every rule of the rewind.
- `Docs/Issues/STATISTICS_HISTORY.md` - why the statistics wiring is shaped around those traps.
- `Docs/Bots/README.md` §5 and `Tests/README.md` - the corpus: design record and operating manual.
- `Docs/Issues/AVATAR_HUD_HISTORY.md` and `Assets/Code/Services/Shared/Avatars/AGENTS.md` - the avatar's own HUD.
