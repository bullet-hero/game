# Root game state

The cross-screen state in `Services.Shared`: `GameData` (the root aggregate), `EditorPlaybackHandoff`,
`GameCycleService` and `GameSavesService`. What each type holds is in
`Assets/Code/Services/Shared/CLAUDE.md`; this file holds the reasons the code carries only as
one-line pointers. Keybindings are `KEYBINDINGS.md`, the file gating is `FILE_IO.md`, the round trip's
playback side is `LEVEL_PLAYBACK.md`.

## The editor round trip

- **Playback state is root state and survives a scope swap**, which is why the Editor -> Game -> Editor
  round trip needs a handoff at all. `PlayData` is built by `PlayerService.InitLevel`, and the round
  trip skips that call on both crossings (`GameData.IsEditorRoundTrip`), so the two fields an EDITOR
  SESSION owns rather than the run - the playhead and the speed the author's own control writes - are
  left carrying whatever the run ended on. `EditorPlaybackHandoff` names them once and is the only
  thing allowed to answer "what did the editor have before Play". It holds VALUES rather than a
  `PlayData`: `PlayData` is `Services.Root`'s and `Services.Shared` does not reference that assembly
  (the arrow runs the other way); `PlayerService` sees both and does the two assignments.
- **The uncaptured answer is a level at its start at normal speed**, not whatever the caller already
  held. A session arriving without a snapshot is one nothing captured for, and handing it back the
  run's own numbers is the defect the type exists to close - most visibly a `CheckpointService`
  slowdown ramp left mid-fall, whose `speedModifier` is zero.
- **`IsEditorRoundTrip`** is true while a Game session launched from the editor's Play button has not
  been consumed (cleared before leaving to Menu or exiting, `GamePauseView` / `GameResultView`); it is
  the signal `EditorService`, `GameEntryPoint` and `EditorEntryPoint` use to skip the redundant disk
  reload and registry reload or unload. `PlayerInfo` carries what the RUN was launched with; the
  handoff carries what the EDITOR had (captured by `EditorService` on the way out, consumed by
  `EditorEntryPoint` on the way back), and `ClearAll` leaves it alone for the reason `PlayerInfo`'s own
  pair is explicit: it is handed over, not part of what a level being loaded means.
- **"Back to options" crosses a scope swap, so it is state, not an argument**: the pause or result
  window raises it and keeps `PlayerInfo` as the run was launched with, and the screen that launched
  the run (the menu's level screen, the editor's Play tab) reopens with those options and consumes
  both. Session-only, never persisted.
- **The audio decode mode is a session-wide answer spliced in at `SetMeta`**, exactly as
  `TextureSettings` is: which mode a clip loads under is a property of what this run of the game is
  FOR, not of any one track. The default is the game's; the editor's scope raises it for its own
  lifetime and restores it on `Dispose` (`EditorEntryPoint`), the shape `EditorAudioMuteService` and
  `EditorPostProcessingService` use for their `LevelPlayer` flags. Leaving it raised would carry the
  editor's memory bill into every level played afterwards. It is read at `SetMeta`, so a screen must
  raise it before opening a level, which the editor's scope does since it starts before anything is
  loaded. The one path that reads a stale answer is the round trip, which skips the registry reload on
  purpose: those clips stay decoded until the next real load, and re-loading them to save memory would
  cost the round trip the very thing it exists for.

## Active scope and avatar presence

- **`ActiveObjectScope` / `ActivePrefabId` are what "which ids" means.** An `ObjectId` is unique only
  inside its own scope and `Services.GameEditor`'s `SelectionService` holds ids of whatever the pair
  points at, so a surface that resolves a selected id against `LevelState` / `LevelFrameState` checks
  `ActivePrefabId` first, while one that resolves through `ActiveObjectScope` never has to. Sessions
  NEST and the pair does not: `PrefabModeService` owns the stack and repoints the pair at the INNERMOST
  open template on every push and pop, keeping its own `ActivePlacement` / `ActivePrefab` (the top of
  the stack) for breadcrumbs. "`ActivePrefabId` is null exactly when `ActiveObjectScope == Level.Game`"
  holds at every depth: it means no template open, never no NESTED template open. See
  `Docs/Editor/PREFAB_MODE.md`.
- **`AvatarPresence` is written by the avatar and read by whatever is drawn with it**: one number, [0, 1]
  except for the spawn's brief overshoot, how much of the avatar is currently there. It is published
  because the things that have to agree with it (the in-world cursor) are registered app-wide and cannot
  name whichever `AvatarController` is driving. It defaults to ONE: every consumer multiplies by it, so
  the default must mean "fully present", and a zeroed field would hide a cursor on every screen that has
  no avatar at all (`AVATAR_MOVEMENT.md`).

## Damage cycle (`GameCycleService`)

- **The damage window is a deadline, not a flag**, because two windows can overlap now: a respawn opens
  one as a grace period (`Services.Game`'s `CheckpointService`) and the hit that ends it opens another.
  With a bool the shorter cleared the longer early, which read as the avatar losing its immunity at a
  moment nothing explains. `Time.time` is the real clock `PlayerService` measures deltas on, so a paused
  level does not stretch the window, which is what it is for: a debounce on the RESPONSE rather than on
  level content.
- **A heal is not `Start()`**: that also raises `GameAlive`, which every screen reads as "a run began".
  A heal happens inside a run that never stopped, so it moves only the count (the ring picks it up
  since `GameAvatarService` pushes `SetLives` every simulated frame). It refuses while dead on purpose:
  the only way to be dead is with the result window up or a rewind in flight, and both routes restore
  the count themselves; topping it up underneath would hand the player a life the run had ended on.
- **Zen is hit, it is only never killed.** It used to return before anything happened, so a Zen run had
  no collisions at all - no shove, no shield, no hit counted - and read as a ghost walking through the
  level. The whole damage response runs, debounce included; only the life count and the death are
  skipped. Walking through bullets is its own launch option (`LevelPlayerInfo.NoCollision`), which never
  reaches this method since the collider is sized to nothing.

## Suppressing game saves

`GameSavesService`'s mode answers "may THIS PROCESS write its own saves", and it is NEVER PERSISTED: a
switch stored in `settings.json` would live in the very file it stops being written, so it could only
ever be turned on, never recorded as turned off. Every launch starts off; the launch argument and
newer files turn it on again each time. Exactly three funnels are gated (`settings.json` through
`FileLoaderService.Save`, and `StatisticsStore`'s two flushes, both reading
`FileLoaderService.GameSavesSuppressed`, which this service keeps current). Everything the player does
with levels is theirs and keeps writing, as do the editor's autosave and backups, which carry their
own switch.
