# MULTIPLAYER_PLAN

A plan for work not yet done, not a record of work finished - the `Docs/Issues/*_HISTORY.md` files are
where a landed subsystem is written up. There are two sections here so far, the avatar's lifecycle and
telling avatars apart, because each surfaced as a side question while single-player work was being
built and its shape is already clear. Everything else (transport, authority, level synchronisation, lobbies) gets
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

---

## 2. Telling avatars apart

**The local half has landed; the room does not exist yet.** `AvatarIdentity` (pure, tested in
`Services.Shared.Tests`) resolves a room list to looks - seat, colours, ring, alpha - and
`InframeAvatarService.SetIdentity` dresses one avatar in its look (`AvatarData.SetIdentity` holds the ring
and alpha). What is still open is everything a NETWORK supplies: the room list, remote skins arriving and
validated like an import, their own meshes registered beside the worn skin's, and the seat marker. Layering
remote avatars under the local one is not done either. It surfaced while the skins were built (`Docs/Plans/AVATAR_HUB_PLAN_COMPLETED.md`):
skins were meant for multiplayer first, and most players will never change theirs, or will pick the same
few. In a room of six classic avatars nobody can tell which one is them. *Just Shapes & Beats* answers
it automatically, and so must this - without asking anyone to pick a skin.

### The rule

**Your avatar is never altered on your screen. Everyone else's may be, on yours.** The skin a player
chose is what they see on themselves; what the others see is that skin made distinct.

1. **Seat colours.** A room hands every player a seat, and every seat a colour from a fixed list of
   contrasting hues (a subset of `AvatarColorPalette`, as far apart in OKLab as the list allows). The
   assignment is a pure function of the room's player list (join order, ties broken by player id), so
   every client computes the same colours with no message carrying them.
2. **Tint only what collides.** For each remote avatar, compare its colour 0 with yours and with every
   remote avatar already resolved (OKLab distance, a threshold to be tuned by eye). Only one too close
   is changed: its body colours take the seat hue, keeping each colour's lightness so the skin's own
   bands and pattern survive. A skin that already stands out is left as its owner made it.
3. **The ring says whose.** The hitbox ring is code, not skin (`AvatarRingStyle`), so it can carry the
   seat colour for remote avatars with no skin able to hide it. Yours keeps the white ring.
4. **Depth and weight.** Remote avatars draw under yours and slightly translucent, so in a crowd your
   own body is the one on top. A short seat marker (number or name) above a remote avatar is the
   fallback when colours are not enough - colour-blind players included.

### The shape of it

- A pure `AvatarIdentity` resolver in `Services.Shared/Avatars`: input the room's `(playerId, AvatarSkin)`
  list and the local id, output per avatar an override - body colours, ring tint, alpha, layer offset.
  Tested on its own: two classic skins come out distinct, a skin far from all others is untouched, the
  same list gives the same result on every machine.
- `InframeAvatarService` stops being "one worn skin for every avatar": it keeps a resolved state per
  avatar id and applies the override in `ApplySkin`. The worn skin stays one file on disk; remote skins
  arrive over the network and are validated like an imported file.
- No file and no model changes: a seat colour is a view of the room, recomputed on every join and leave,
  never saved.

### What NOT to do

- Do not recolour the local player's avatar to "make room" - the skin they built is the one thing in
  the room that is theirs.
- Do not replace a remote skin's shape. Recognising a friend by their shape is the point of skins.
