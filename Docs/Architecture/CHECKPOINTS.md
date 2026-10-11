# Checkpoints: where a lost run comes back to

Split out of `Assets/Code/Services/Game/CLAUDE.md`, which keeps the summary and links here.

**Nothing checkpoint-shaped went into `LevelPlayer.Simulate`.** A rewind is not a restart:
`PlayerService.SeekFrame` moves the playhead of a run that is still going and fires nothing, while
`RestartFrom` is what the **Restart from Checkpoint** button in the pause and result windows takes.

`Checkpoint` (SDK, `Level.Game.Events.Checkpoints`) existed since the format did and **nothing
consumed it** - a death stopped playback and opened the result window, whatever the level had
authored. `CheckpointService` (`Services.Game`, `ITickable`) is the one place that decides
otherwise, and everything below follows from three questions it answers: which checkpoint a run has
reached, what a death does about it, and where the avatar comes back.

`GameEntryPoint` wires `GameCycleService.GameDeath -> CheckpointService.OnDeath()`, one call further
out than an unconditional `PlayerService.Stop()`, because what a lost run does is a decision.
`CheckpointService` also carries `Respawned`, which fires for BOTH ways back to a checkpoint - the
silent rewind and the button - since both are "the player resumed from a checkpoint"; whether it was
also a new attempt is what `LevelStarted` already answers.

## Which checkpoint a run has reached

- **The reached checkpoint is DERIVED, never accumulated** - a pure function of the playhead (the
  latest active checkpoint at or before it, `Core`'s `CheckpointMath.TryGetReached`). So a respawn
  seeking BACKWARDS needs nothing undone, and a restart, a scrub or an editor round trip cannot leave
  a stale one behind. The launch's own `LevelPlayerInfo.UseCheckpoints` folds in HERE
  (`CheckpointService.Enabled`) rather than at each reader: off, no checkpoint is ever reached and
  every path falls back to the level's start.
- **`Core`'s `CheckpointMath` reads the authored `List<Checkpoint>`**, not `LevelState`'s
  `PlayerGroup.Checkpoints` mirror: a respawn is one managed decision per death, not per-frame work
  in a job. That mirror is still built and still unread - see `CheckpointKeyState`'s own header.

## What a checkpoint grants

**A checkpoint can also GRANT, and that half is authored per checkpoint.**
`Checkpoint.RestoreHealth` (key `heal`, off by default) refills the run's lives the moment the
playhead CROSSES it - `GameCycleService.RestoreLives`, called from `TrackReached` on the
transition, so passing a checkpoint heals once rather than every frame spent past it. It is a
MID-RUN heal and says nothing about the respawn, which restores the count unconditionally on both
routes anyway; off therefore means exactly what every checkpoint on disk already meant. The ring
needs no event - `GameAvatarService` pushes `SetLives` every simulated frame. TODO after 1.0.0:
reviving dead allies is the second grant, commented out on the model until allies exist.

## What a death does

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
- **The grace window is what stops a respawn loop.** A checkpoint near live content would otherwise
  spend the whole restored life count in the second after the rewind, so `GameCycleService
  .BlockDamage(RampSeconds)` covers exactly the ramp-up.

## The Restart from Checkpoint button

The **Restart from Checkpoint** button carried by `GameResultView` AND `GamePauseView` is the other
entry, and both take `RestartFromCheckpoint` -> `PlayerService.RestartFrom`, playing only the ramp's
second half.

- **Their visibility conditions differ and the difference is not cosmetic**: the pause window asks
  only `CheckpointService.HasReached`, since a paused run has not ended, while the result window also
  requires `!GameCycleService.IsAlive` - restarting from a checkpoint after FINISHING the level is not
  a retry of anything.
- **That button's own call order is load-bearing**: `RestartFrom` raises `LevelStarted`, which
  `CheckpointService` subscribes to in order to cancel a ramp left over from the previous run - so
  the speed-up has to be begun AFTER the restart, or the service cancels the ramp it just started and
  the `speedModifier = 0f` that follows parks the level clock at zero with nothing left to raise it.
  It fails silently and looks like a hung level that still takes input, since `speedModifier`
  multiplies the level clock alone and the avatar moves on the inframe one.

## Where the avatar comes back

**The respawn position is deferred one frame on purpose** (`GameAvatarService.Respawn`): a
`CheckpointSpace.Camera` checkpoint is a point inside a SHOT, and the camera it resolves against is
the one at the checkpoint's own frame, which does not exist until after the seek is simulated. The
same method drops the control session - a cursor left where the player died would drag the avatar
straight back out of the checkpoint it was just placed in.

## The HUD notches

**The HUD notches are `GameView`'s**, pooled, styled entirely by `GameStyle.uss`
(`.checkpoint-tick`/`.checkpoint-tick--reached`), `picking-mode` Ignore like every other element at
that screen edge, and **not drawn at all when the run turned checkpoints off** - a notch the run
will never come back to is a promise the bar cannot keep. Every notch at or before the reached one
lights, not the reached one alone.
