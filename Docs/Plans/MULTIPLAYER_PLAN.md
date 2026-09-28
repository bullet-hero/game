# MULTIPLAYER_PLAN

A plan for work not yet done, not a record of work finished - the `Docs/Issues/*_HISTORY.md` files are
where a landed subsystem is written up. There is one section here so far, the avatar's lifecycle,
because it surfaced as a side question while the spawn and death animations were being built and its
shape is already clear. Everything else (transport, authority, level synchronisation, lobbies) gets
its own section when it is thought through.

Read alongside `Docs/Issues/MOVEMENT_HISTORY.md` §14, which records what already shipped and where
the boundary sits.

---

## 1. Asynchronous avatar removal

**Half of this has landed** - the local half. An avatar is now really removed once its departure
animation finishes, the ramp refuses commands while it runs, and the whole of it is invulnerable.
What is still open is everything a NETWORK needs: creating and destroying an avatar that no local
`Reset()` is behind, and a departure on the teardown paths. The sections below keep the original
design and mark what is done.

### What exists

`Core`'s `AvatarPresenceRamp` is a pure value: two phases (`Spawning`/`Despawning`), real seconds,
`AvatarRules.SpawnTime` (0.2 s) for both, `OutBack` easing in and `OutQuad` decaying out.
`AvatarController` multiplies the `presence` it produces into `RunData.avatarScale`, starts a spawn
in `Reset()` and exposes `Despawn()`; `GameAvatarService` calls it off `GameCycleService.GameDeath`.
`InInvulnerability` covers the whole ramp, so an avatar is untouchable while it is arriving or
leaving rather than only at the instant its scale is zero.

The collision radius is that same scale times `CollisionScale`, so an avatar at presence 0 skips the
narrowphase dispatch entirely (`CircleCollisionData.IsValid` requires a radius above zero) rather
than being filtered out somewhere downstream.

**DONE, in the local half:** each avatar service destroys the avatar on the frame
`AvatarController.IsDespawned` goes true, `GameAvatarService.ApplyRespawn` re-creates it for a
checkpoint rewind, and `DestroyAvatarNow` is what the teardown paths take. `AvatarController` also
refuses steering and dashes for the length of either ramp.

### What is missing

**Creation and destruction that no local `Reset()` is behind.** The spawn phase is started by
`AvatarController.Reset()`, which is right for single player - every route back into a run goes
through it - and wrong for a networked avatar, which is created by a message. `CreateAvatar()` has to
be able to return an avatar already in `Spawning` on its own.

The same gap is why **one death route still does not animate**. With
`UserSettings.Interface.OpenMenuOnLose` ON, the death stops playback on the same frame,
`LevelStopped` reaches `DestroyAvatar`, and the avatar is gone before anything could be drawn. The
menu arena and the editor preview lose their avatars the same way when their scope is torn down.

### The shape of the fix

`InframeAvatarService` grows a lifecycle instead of two immediate operations:

- `CreateAvatar()` returns an avatar already in `Spawning` - today the phase is started by
  `AvatarController.Reset()`, which is the right place for single player, since every route back
  into a run goes through it, but a networked avatar is not created that way;
- `DestroyAvatar(id)` becomes a **request**: it marks the avatar as leaving and returns;
- the service becomes an `ITickable` and removes the avatar on the frame its ramp lands.

### Three things that break if this is done naively

1. **Every current caller assumes removal is immediate.** ~~`GameAvatarService.OnLevelStopped`
   destroys the avatar and the same path disposes the level immediately afterwards.~~ **DONE**:
   `DestroyAvatarNow` exists and every teardown path takes it. The trap itself has not gone away -
   any new caller of a deferred destroy has to decide which of the two it wants.
2. **The clock.** The ramp is measured in real seconds taken from `PlayData.PlayerTime.DeltaTime`,
   which is zero while playback is paused (see `MOVEMENT_HISTORY` §12). On the `OpenMenuOnLose` ON
   route playback has already stopped, so a departure there either needs its own `Time.deltaTime` or
   the order has to become "play the departure, then `Stop()`". The second is the honest one: while
   the departure is playing, the run has not finished.
3. **Identifiers.** `AvatarData.TakeIds`/`ReturnIds` draw inframe ids from pools. Returning them late
   means an id stays taken longer than its logical avatar lives, so a fast sequence of
   connects/disconnects has to check the pool for exhaustion rather than silently overrun it. This is
   already live locally, where at most one avatar per screen is leaving at a time and the pool cannot
   be pressured; a lobby of players is what would find it.

### The network semantics this is for

- a "client connected" message → `CreateAvatar` → the 0 → 1 animation;
- "client died" or "client disconnected" → `DestroyAvatar` → the 1 → 0 animation, and the avatar is
  removed when it lands.

Both go through the same two calls single player already uses, so all three screens that own an
avatar (the game, the editor preview, the menu arena) inherit the behaviour without opting in.

### What NOT to do

- Do not add a second set of constants for a "networked" spawn. `AvatarRules.SpawnTime` is one number
  for both sides, exactly as `DashCooldown` is one number for a player and a bot - `Docs/Bots/README.md`
  records why that promise exists at all.
- Do not make removal an observable that reports after the fact. What a caller needs is a predictable
  moment, not a subscription: whoever asked for the removal already knows when it happens, because it
  happens in `SpawnTime`.
