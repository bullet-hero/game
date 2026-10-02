# The avatar's movement

Split out of the project's root `CLAUDE.md`, which keeps the summary and links here.

One value, one place, and constants nobody may retune. `Docs/Issues/MOVEMENT_HISTORY.md` is
the design record.

- **`BH.SDK.Rules.AvatarRules` is the balance, frozen as `public const`** - walk and dash speed, the
  dash/cooldown/i-frame/knockback windows, the damage timeout, the avatar's scale and its hitbox
  fraction. **`GameSettings` was deleted along the way**: it was a `ScriptableObject` holding the
  timeout and nothing else, and four scopes carried a `[SerializeField]` for it. It was ten
  serialized fields on `AvatarController.Settings` with `AvatarSettings.asset` overriding them, which
  meant two answers per number, and they had **drifted**: the asset played `dashTime` 0.15 against a
  code default of 0.2, `dashCooldown` 0.25 against 0.5, `damageTime` 0.2 against 0.3, `collisionScale`
  0.4 against 0.5, and `knockoutSpeed` **50 against 2**. The shipped values won. `AvatarRulesTests`
  names every one of them a second time, so moving one fails there rather than in a level.
- **Why frozen rather than tuned**: levels are authored against the dash reach `DashSpeed * DashTime`,
  the bot corpus compares runs across sessions, and `Docs/Bots/README.md` promises a bot and a
  player share these. None of that survives a number anyone can drag in an inspector. What stays on
  the asset is exactly the cosmetics - squish, eyes, eyelids, hands, shadows, effects, emotes.
  **The player-facing statement of all of it is `DocsPublic/en/docs/1_game/6_avatar.md`**, which renders every
  value from `DocsPublic/values.yaml` (`avatar.*`) and states the rules they produce in the reader's terms; this file is the mechanism behind it.
- **A DASH IS ONE SHAPE SCALED BY ONE NUMBER, `AvatarMovement.DashFraction`.** A dash aimed at a
  point nearer than its reach is not a full dash braking early - it is a proportionally SHORTER dash,
  and shorter in all three respects at once: travel, i-frames and cooldown. `ResolveDashFraction`
  (SDK, so the game and the warm bot's verifier ask it identically) turns a distance into that
  number: beyond the reach it saturates at 1, inside it it is `distance / reach`, and below
  `AvatarRules.MinDashFraction` - now `AvatarRules.ArrivedDistance` (a sliver of the reach, moved
  down from one avatar body on 2026-09-28) - it is **zero, meaning no dash at all**. The
  floor is effectively gone: a cursor target nearer than `ArrivedDistance` is not dashed to because
  the avatar already stands on it, anything farther gets a dash that ends on the cursor, and at the
  bottom of the range the dash's own windows run far shorter than a frame - the only rate limiter
  left is `ExposedSinceDash`'s one observed touchable frame, so the ceiling is a dash at most every
  other frame rather than a duration anyone can compute in seconds. See
  `Docs/Issues/MOVEMENT_HISTORY.md` §20. Two half dashes
  cost exactly what one full dash costs and cover the same ground, which is what keeps a cursor
  player and a direction player on the same terms - the short dash buys precision, and pays one extra
  touchable frame per dash for it.
- **A DASH WITH NO DIRECTION IS NOT TAKEN**, and the same rule answers both inputs: a direction
  player holding nothing, and a cursor player standing on their own cursor. It cost nothing to
  refuse (no cooldown, no window, no statistic) and it deleted `AvatarController.ResolveDashDirection` -
  a `HashRandom` channel that flew a standstill dash somewhere arbitrary-but-replayable. A
  reproducible random direction is still a direction the player did not choose.
- **A DASH IS STEERED FRAME BY FRAME, in both inputs**, and the launch direction is gone from the
  value entirely. It was kept because a re-aimed dash oscillated around a point it had overshot; a
  dash sized to its target cannot overshoot, so the lock had nothing left to prevent. `Step` clamps
  the travel to the distance remaining, which is the guarantee that survives a level moving its Speed
  track mid-dash.
- **Dash spam is never immunity, and the window that says so is now ONE SAMPLED FRAME.**
  `DashCooldown` is measured from the dash's LAUNCH and **equals** `DashInvulnerabilityTime`, so there is no gap in seconds at all - the exposure is the single frame between one dash's
  i-frames lapsing and the next dash launching, and it is produced by the ORDER three types run in
  rather than by the clock: `BaseAvatarService.DriveAvatar` launches the dash, `AvatarController
  .UpdateAvatar` steps and then calls `Observe`, and `GameAvatarService` sizes the collider
  afterwards off the same window. The frame the i-frames lapse is refused a dash (`ExposedSinceDash`
  is still false), counted as exposure, and sampled REAL by the narrowphase. **Move the launch after
  `Observe` and the window silently becomes zero.** What remains irreducible is
  `i-frames > dash` - the i-frames must outlast the travel for dashing THROUGH a solid obstacle to
  work - and `cooldown >= i-frames`, since i-frames outlasting the cooldown would mean no frame is
  ever observed touchable, which IS literal immunity. See `Docs/Issues/MOVEMENT_HISTORY.md` 13. The
  duration was worth nothing on its own anyway: the
  collision pass is a per-frame POINT SAMPLE (`GameAvatarService` sizes an i-framed avatar's collider
  to **zero**, so the narrowphase never runs at all), and at the old 0.05 s window a phone at 15 fps
  skipped it entirely on **43%** of dash cycles - below ~6 fps, on all of them. So
  `AvatarMovement.ExposedSinceDash` makes the gap a COUNTED SAMPLE as well as a duration: a dash waits
  until a frame has actually been observed while touchable. **Every consumer calls `Observe` once per
  simulated frame** - `AvatarController.UpdateAvatar` (game, editor preview and menu arena at once)
  and `WarmBake.StepReplay` - and forgetting it fails CLOSED, that avatar dashing once and never
  again. A bot goes through the same `CanDash`. `Docs/Issues/MOVEMENT_HISTORY.md` §10 is the record.
- **`BH.SDK.Avatars.AvatarMovement` is the mechanism**, a `readonly struct` owning the position, the
  dash and damage timers and both directions, with `Step` on it. It is a VALUE because the warm bot's
  repair pass rewinds by restoring one wholesale; the game just reassigns its copy each frame.
- **It touches no Unity runtime** - no `Time`, `Transform`, `Camera`, `Screen` or `UnityEngine.Random`.
  The clock arrives as a `float`. That is what lets the game (level clock, bent by playback speed and
  the checkpoint ramp) and the bake (the frame being replayed) share one implementation.
- **It replaced THREE copies of the same state machine**: the controller's loose fields, the per-frame
  `AvatarStepState`, and `GamePlayer`'s `WarmReplayCheckpoint`, which restated it by hand because the
  `TimePoint` it needed was private to a class three assemblies above it.
- **A knockback with no direction moves nothing, and that is the determinism fix**: `AvatarController
  .Damage` used to draw `UnityEngine.Random.Range` when the avatar stood exactly on the collision
  point, on a path the bot corpus replays. **What makes "no direction" rare is the collision POINT,
  and it did not used to be**: `CollisionResult.CollisionPoint` is the closest point on the collider
  only while the avatar is OUTSIDE it, since `TriangleUtils.GetClosestPointOnTriangle` answers with
  the query point itself for the whole interior - so an avatar deep inside a shape was handed
  `position - position` and was the one case that produced no shove at all. `CollisionCircleShapeJob`
  resolves that to the object's own CENTRE, which every shape has and which is where its baked
  geometry is centred; the residual is an avatar sitting exactly on that centre, and it stays
  unshoved rather than being given a drawn direction. See `Docs/Issues/MOVEMENT_HISTORY.md` §11.
- **THE AVATAR ARRIVES AND LEAVES, and that is a second value beside the movement.** `Core`'s
  `AvatarPresenceRamp` is a pure state machine over REAL seconds (`AvatarRules.SpawnTime`, one duration
  for both directions) producing a `presence` that `AvatarController` MULTIPLIES into `avatarScale` - so
  a level's own Player Size track still has its say, and `CollisionRadius`, being that scale times
  `CollisionScale`, reaches zero with it: a departed avatar skips the narrowphase outright rather
  than being ignored by it. **The two eases are not symmetric and say different things**: a spawn is
  `OutBack`, overshooting its size by a tenth and settling, which reads as being PUT there; a
  despawn is `OutQuad` decaying, so the body compresses to a point and the point holds a beat. The
  overshoot reaches the hitbox and is safe by a MARGIN rather than a clamp - `CollisionScale` `0.3 x 1.1 = 0.33` is
  still inside the `0.5` the silhouette occupies, pinned by `AvatarPresenceRampTests`. **The spawn
  lives on `Reset()`**, which every route back into a run already goes through (a level starting,
  the pause menu's Restart, a checkpoint respawn) and which the editor preview and the menu arena
  share; the despawn is its own call, made off `GameCycleService.GameDeath`. **The ramp also refuses
  every command** - steering and the dash both - because an avatar being put into a level is not yet
  the player's to steer and one compressing to a point is no longer theirs; what is blocked is the
  command, not the physics. **A finished despawn REALLY removes the avatar** (each avatar service
  destroys it the frame `IsDespawned` goes true, and `GameAvatarService.ApplyRespawn` re-creates it
  for a checkpoint rewind) - the local half of `Docs/Plans/MULTIPLAYER_PLAN.md`'s asynchronous removal.
  **The teardown paths still cannot animate one**: the frame that stops playback is the frame
  `LevelState`'s collections go away, so `DestroyAvatarNow` skips the ramp there, which is why
  `OpenMenuOnLose` ON, the menu arena's exit and the editor's show no departure.
- **Screen clamping is NOT in it.** `BaseAvatarService.ClampToCameraView` still does that, because it
  reads the level's own camera rect for the frame.
