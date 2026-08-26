# The bot — design record

Automatic level completion: a "cheat" bot that reads the level, takes control away from the player,
and plays by the player's own rules. Works on the Game screen and as the editor's preview player, at
any playback speed including negative, and updates every frame in jobs.

This file is the record of what was decided, what was rejected, and — section 9 — what the first
version got wrong on a real level. The code carries the reasons that matter at each site; this
carries the ones that only make sense across sites.

---

## 1. The hard constraint: separability

`LevelPlayer.Simulate` did not gain a single line, and that was a requirement rather than a
preference. The editor simulates while paused, so a lookahead folded into `Simulate` would cost a
Build per frame for a bot that is switched off — on the one screen where the bot is off by default.

What that buys: the feature is removed by deleting

```
Assets/Code/GamePlayer/Models/Bot/           BotRuntimeSettings, BotSlotMap, BotRingKey,
                                             BotDecision, BotDashReason, BotTickContext,
                                             BotFrameContext
Assets/Code/GamePlayer/Utils/BotMath.cs
Assets/Code/GamePlayer/Jobs/RasterizeClearanceGridJob.cs
Assets/Code/GamePlayer/Jobs/CollapseClearanceWindowJob.cs
Assets/Code/GamePlayer/Jobs/PickBotTargetJob.cs
Assets/Code/GamePlayer/BotLookahead.cs
Assets/Code/GamePlayer/BotSettings.cs        + Assets/Settings/Game/BotSettings.asset
Assets/Code/Services/Root/Services/BotService.cs
Assets/Code/Services/GameEditor/Services/BotDebugOverlayService.cs
Assets/Code/Services/GameEditor/Utils/BotDebugOverlayMath.cs
```

plus reverting nine small hunks — `RootScope` (one field, one line), `BaseAvatarService` (one field,
three members), `GameAvatarService`/`EditorAvatarService` (one override and one ctor parameter each),
`EditorScope` (one line), `PlayerService.ForceUpdated` (three members, keepable on its own merits),
`LevelFrameStateBuilder.BuildGeometry` (one additive method, section 3), the SDK's
`EditorPlayerSettings` properties, and the settings UI triads.

`LevelPlayer.cs`, `LevelFrameState.cs` and every live job are untouched, and `Build` itself is
untouched.

---

## 2. Dash i-frames came first, and they are a gameplay change

The bot's escape dash needs invulnerability, and it did not exist: `AvatarController.Dash` only
raised the speed, and the only i-frames in the game were `GameCycleService.DamageTimeout` — a
debounce on the RESPONSE that fires after a hit has already landed.

`AvatarController.dashInvulnerabilityTime` (0.2s) is the new window, and it is a real gameplay
change for a human player too: dashing through a solid obstacle unharmed is now legal everywhere.
`0` is the global off switch. There is deliberately **no per-level override** — "this wall cannot be
dashed through" is a property of a collider, i.e. a format change, and out of scope.

**How it is enforced** was the actual decision. Two shapes were on the table:

- an explicit verdict `GameCycleService` consults — rejected, because that service is registered per
  scope and subscribes to `OverlapDetectionProvider.IsCollided` directly. Threading an
  `AvatarController` into a life-count state machine couples it to an animation type for one flag.
- suppressing the overlap query while invulnerable — taken, through the already-documented
  `CircleCollisionData.IsValid() => Radius > 0f` contract, at the two sites that already compute the
  radius before calling `UpdateOverlap`.

The state is still explicit and named (`InInvulnerability`, `IsInvulnerable`, one tuning field); only
the mechanism is the radius. It is also strictly cheaper: an i-framed frame skips the entire
`CollisionCircleShapeJob` dispatch rather than ignoring its result.

**The cost, stated rather than hidden:** the editor's collider view collects the player's circle from
`OverlapDetectionProvider.CircleData`, so the player's own fill blinks off across a dash. That is the
honest picture of what collision is testing, and the only on-screen tell that i-frames exist.

---

## 3. A ring of GRIDS, not of frame states

The bot cannot read a visual telegraph, so it has to know the future colliders. Building frame `N+k`
is a `LevelFrameStateBuilder` call — the pure function the whole design rests on.

The naive shape is K future `LevelFrameState`s. A `LevelFrameState` is *every* per-frame buffer at
the level's capacity, so K of them is K times the working set of the entire simulation. What the bot
actually needs from a future frame is one small **clearance grid**: 10 slots at 32×18 cells is
**23 KB**. One scratch frame state is unavoidable — a Build has to write somewhere — and K is not.

**Slot 0 is the LIVE frame, never a Build.** It costs one rasterization and no Build, it is by
construction exactly what the collision pass is testing this tick, and it removes a class of "the
head went stale by one frame" bugs.

**Only the geometry is built.** `LevelFrameStateBuilder.BuildGeometry` is an additive method running
`BuildIds`, `BuildCamera`, `BuildInstances` and `BuildInstancesParenting` and nothing else. It skips
the theme (so the scratch's colours are wrong and unread), the player tracks, audio, the background
colour and the whole post-processing pass. Nothing skipped feeds a global transform or a collider id,
which is the entire contract. Anything that RENDERS a frame still calls `Build`.

**The bot uses no collision job at all**, and that is the right way round: a boolean overlap answers
"is this one point hit", while the rasterized field answers "how close is everything" for the whole
screen in one pass.

### The stride floats with the playback speed, and that is the cost model

The horizon is pinned in **real seconds** because that is the unit the avatar reacts in
(`PlayerService` advances the inframe clock by raw `deltaTime`, unscaled by `speedModifier`). Frames
of level per real second is `framerate * |speed|`, so

```
|stride| = clamp(round(HorizonSeconds * framerate * |speed| / RingSlots), 1, MaxStride)
```

and slots consumed per tick works out to `RingSlots / (HorizonSeconds * displayFps)` — the speed
cancels. A level played at 2× eats the ring no faster in ticks; it samples the level twice as
coarsely, which is honest, since it is being played twice as coarsely too.

**`RingSlots` is therefore the cost dial, and it is not what it looks like.** The horizon is fixed in
seconds, so halving the slot count doubles the stride and keeps the same reach — what changes is how
often a frame has to be BUILT. 30 slots over 0.5s at 60fps is one Build every tick; **10 is one every
third tick for the same half second**, sampled every three frames instead of every one. The grid
resolution is the other dial and bounds the rasterizer quadratically.

**The cancellation is only exact where the ideal stride lands on a whole frame**, and both remainders
are worth knowing: below roughly half speed the floor takes over and the ring reaches further ahead
than asked while being consumed more slowly (cheap and long-sighted), and the peak sits just under a
speed of 1.5 at about **1.5 builds in a tick**. `BotMathTests` sweeps the whole legal speed range
against that bound.

The stride is **signed**, and that single decision is the whole of reverse playback: the window
follows the direction of time with no branch anywhere else.

### The ring rolls by WHOLE SLOTS

Rolling is `SlotsAdvanced(frame) = (frame - anchor) / stride`, integer division, remainder ignored,
and the anchor moves by `advanced * stride` rather than onto the playhead. Ignoring the remainder is
sound because the head slot is always re-rasterized from the live frame: the anchor only decides
which frames the FUTURE slots sample, and being up to a stride off on a half-second window is
immaterial. Sub-slot jitter in either direction reads as "stay". Moving against the direction of time
is the one thing that invalidates.

Demanding an exact boundary instead is what section 9.1 is about.

### `speed == 0` is a mode, not a degenerate stride

A paused level still moves the avatar and still tests collisions, so the bot must play — and play
well, because it is the most predictable case it ever gets. `Stride == 0` means frozen: one slot, no
Builds at all, zero decay, and **`IsWarm` true**. That last part needs saying: a naive
`ValidSlots >= RingSlots` would forbid the bot from ever dashing on a paused level, which is exactly
where a dash is provably safe to plan.

### Rebuild is lazy, and that is the point rather than a concession

A discontinuity drops the window and refills it a couple of slots per tick. Rebuilding K slots in one
tick is K Builds, i.e. a guaranteed hitch **on every scrub** — and the editor scrubs continuously.
The bot steers on the horizon it has and **never dashes while the ring is cold**, so a short horizon
degrades its play without letting it commit to something it cannot see. That is also exactly what "at
a manual scrub it is not required to dodge everything" asked for.

### Memory is taken lazily and never given back

The lookahead is constructed on the first frame a screen actually asks for bot input — a session that
never autoplays allocates nothing — and then lives until the service is disposed. A level stop
`Invalidate()`s, it does not `Dispose()`. Paying the allocation again on the next toggle, the next
level or an Editor→Game round trip is what is being avoided; the session's peak footprint is the
accepted price. One consequence is deliberate: `LevelPlayer.ResetCapacity` shrinks the live frame
state on unload and the scratch does **not** follow it down.

---

## 4. What the bot optimizes

Colliders only, never visuals. For every cell of a camera-local grid: how far the nearest collider
is, and how far the camera's own edge is.

- **Clearance is SIGNED.** `SignedBoxDistance` is negative inside a collider and deepens towards its
  centre, so the field has a gradient pointing at the nearest way out. The unsigned version reads 0
  everywhere inside, which is flat — and a flat field is why section 9.3 happened.
- **The metric is the collider's ORIENTED BOX, not its triangles.** The box contains the shape, so it
  UNDERESTIMATES clearance — pessimistic, the correct direction for something dodging, and one
  rotation and a length instead of a loop over up to 128 triangles per cell. `UseTriangleDistance`
  refines the OUTSIDE only, using the box as the exact lower bound it provably is; the inside is left
  alone because the triangle metric has no depth to offer and would flatten the gradient back out.
- **The camera edge is analytic per slot, never baked into the grid**, and **saturated like an
  obstacle** — see section 9.6.
- **The goal saturates at COMFORT**, measured in avatar radii — see section 9.5.

### Rejected: multiplicative decay

`min_k(c_k / w_k)` has the right shape everywhere except at `c_k = 0`, where `0/w` is 0 for every
weight — a collider the bot will only graze at the far end of the horizon reads exactly as alarming as
one it is standing inside right now, which is the single case decay exists to separate. The additive
form is used instead, with the ceiling of section 9.2.

### Damage minimisation is not a second mode

The comparison is lexicographic and its first rung only applies when something is lethal: more
clearance wins; between two cells that both end in a hit, the one hit LATER wins. The ordinary
comparison already degrades into "minimise the damage" — there is no separate branch, and the
`FirstHit` index is ignored entirely when nothing is lethal.

### Rejected: scattering per triangle

The rasterizer scatters over SHAPES rather than gathering over cells (gathering is O(cells × shapes)
with a triangle loop inside). Scattering per TRIANGLE has tighter bounds and is strictly worse: every
triangle re-inflates by the influence radius independently, so a 128-triangle collider costs 128 discs
instead of one — worse for exactly the shapes that motivate the idea.

**The grid is the rasterizer's only bound.** A per-shape footprint cap used to sit on top of it and
was a correctness bug — see section 9.4. Cost is bounded by shrinking the grid instead, which makes
every shape cheaper without making any of them wrong.

### The atomic min, and the sign bit

The ring stores clearance as an `int` so a parallel rasterizer can min into it with one
`CompareExchange`. Over non-negative IEEE-754 floats the bit pattern read as a SIGNED int is
monotonically non-decreasing. Since clearance went signed it is stored **offset by the influence
radius**, so the whole stored range is non-negative and the int order is still the float order;
everything below `-R` saturates onto 0, and a NaN lands there too — pessimistically.
`BotMathTests` sweeps 200k values against monotonicity, and `ClearanceGridTests` compares a real
512-shape parallel pass against a serial reference.

---

## 5. Steering

Four separate mechanisms, because the same visible fault — a bot that twitches rather than moves —
had four independent causes and fixing one hides none of the others.

- **Length is meaningful.** `AvatarController` integrates `position += direction * moveSpeed * dt`
  without normalizing, so a short vector really is a slow step. `ArrivalMagnitude` tapers inside the
  arrive radius, which is what makes the bot land on a target instead of running through it and
  coming back. Devices normalize because a stick has its own dead zone; the bot has no reason to.
- **The target is sub-cell.** A cell centre is quantized to a whole cell, so the target used to JUMP
  by that much whenever the argmax moved next door. `RefineTarget` takes a clearance-weighted
  centroid of the winner's REACHABLE neighbours — reachable, or the interpolation quietly undoes the
  reachability filter. It is **skipped once the winner is comfortable**: saturation makes the top of
  the field a plateau, and chasing the middle of a plateau is fidgeting.
- **The turn is smoothed.** `SmoothingAlpha`/`SmoothMove` is a frame-rate-independent exponential —
  the velocity DELTA. The field can change between one frame and the next; the bot's answer to it may
  not, or the result reads as a twitch rather than as a decision.
- **Hysteresis fades with distance.** A bonus applied to exactly one cell flickers at that cell's own
  boundary, which is the case it exists for. It fades over `HoldRadius` instead.

### Where in the frame to idle

Neither hugging the border nor parked dead centre. `BotMath.CameraBias` peaks at
`CameraSweetSpot` (0.5 — halfway from the centre to the border, measured in uv so it means the same
on both axes of a 16:9 frame) and falls to zero at both ends.

The border half of that is a taste; the constraint in 9.8 is what actually keeps the bot off the edge.
The centre half is the one that had to be asked for: saturating the edge term made the middle of the
frame NEUTRAL rather than unattractive, and neutral still wins every tie — through the distance
tie-break, through the centroid refinement, through the plateau. The author watched the bot park
mid-screen on every level that left it room.

It sits in the score's tie-break tier beside the wander drift, gated on the same condition (the cell is
already comfortable), for the same reason: a preference about where to idle may not outvote how much
room a cell actually has. `CameraBiasWeight` 0.08 against a comfort ceiling measured in avatar radii.

### Wandering

A bot with tolerance settles, and a settled bot stands perfectly still — which reads as broken rather
than as safe. `WanderDirection` is a slowly turning unit vector, **deterministic** (`HashRandom` on
the level seed, like everything else in this project — no `UnityEngine.Random`) and **smooth** (the
angle is sampled on a coarse grid and smoothstepped between samples, not drawn per frame).

It biases the score of **comfortable cells only**, where the comparison has already called every
candidate equal, so it can never talk the bot into danger. `WanderSpeed` caps the emitted magnitude
while the bot is merely comfortable: strolling is the point, and without the cap the drift turns
every safe stretch into a full-speed sprint across the screen.

---

## 6. The dash

Three reasons, carried on the decision as `BotDashReason` so a log can say which rather than leaving
a reader to infer it from booleans that are no longer in scope.

- **`Reach`** — the best place to stand cannot be walked to at all.
- **`Time`** — it IS walkable, just not before the hit lands. `secondsToWalk > secondsToImpact *
  DashUrgency`. This is what a player spends a dash on most of the time, and the first version could
  not express it: it only ever asked whether somewhere was reachable at all, so the bot hoarded a
  cooldown it had every reason to be spending.
- **`Escape`** — every reachable cell ends in a hit and the hit lands inside the i-frame window, so
  the dash is spent on the invulnerability rather than on the movement. This is the only clause that
  depends on section 2 existing; with `DashInvulnerability` at 0 it is never true.

**A dash is a commitment to TRAVEL.** `AvatarController` takes the direction as a throttle as well,
so a dash launched with a tapered or empty vector covers a fraction of its designed distance — or,
with no vector at all, fires off along whatever idle angle the avatar happens to be facing. A dash
the bot is not going anywhere with is therefore not taken at all, and the frame a dash IS taken emits
a full-magnitude vector rather than a tapered one.

---

## 7. Reaching is a ROUTE, not a bearing

The bot picks a point and heads at it, so a point behind a collider is a point it walks into.
`IsPathClear` samples the segment from the avatar to a candidate and rejects it if anything along the
way is lethal. This is not pathfinding and is not meant to be — it asks one question about one
segment — and it is what makes "go round the side rather than straight through" work rather than
nearly work.

The check runs **only on a candidate that would otherwise win**, which keeps it near free: after the
first few cells almost nothing improves on the incumbent.

**Walking obeys it; a dash does not, while it grants i-frames.** Crossing a lethal band is exactly
what a dash is for, so the two reachability discs answer differently here. Without i-frames the dash
obeys the same check as walking. And a bot that is **already inside** something suspends the check
entirely: every route out starts lethal, and refusing all of them would pin it where it is dying.

---


### The wave

`RouteClearanceGridJob` runs one Dijkstra out of the cell the avatar stands in, over the collapsed
grid, every tick. It answers "how far is this cell really, and does getting there pass through
anything" for **every cell at once**, which is the whole reason it is affordable: it is one pass, not
a query per candidate. 32x18 cells with eight neighbours is about 4600 relaxations - invisible beside
the two and a half milliseconds the rasterizer already spends, and it does not appear in the cost
line at all.

That is what the original plan got wrong when it ruled pathfinding out. It rejected "a query per
point, thousands of times a tick", which is correct and is not what this is.

**Crossing one lethal cell costs more than a detour around the whole grid.** `BlockCost` (1e6) dwarfs
any distance the grid can hold, so a clear route always beats a blocked one however far it goes - and
when every route is blocked the costs stay comparable and the cheapest one crosses the FEWEST lethal
cells. Damage minimisation is not a second mode here either; it is what the same number degrades into.

**Two distances come back, because the two ways of getting somewhere are not the same shape.**
Walking follows the route. A **dash does not follow anything** - it is a straight-line burst for a
fixed time - so it is measured straight, and measuring it along a detour would have quietly deleted
the "jump through it with i-frames" move that levels are built around.

**The route blocks on colliders, never on the camera** (`FirstHit`, not the clearance). Blocking on
the clearance walls the bot in behind a moving camera on every side and pins it to the cell it stands
in - the same distinction §9.9 had to make for the straight-line check this replaced.

**Steering follows the route too**: the point taken is about one step down it, so a bend is followed
rather than cut. Only a dash aims straight at its destination.

### What it replaced

Three separate approximations, all of them patches for not knowing what a route was:

- the **reachability disc**, which called a cell ten units away behind a wall ten units away;
- the **sampled straight line** (`PathSamples`, deleted), which could say "not that one" without ever
  saying which one instead;
- half of the **escape hatch**, which existed because refusing every candidate left nothing.

Two properties had to be rebuilt on top of it, and both are worth keeping:

- **The route is cell-quantised and the avatar is not**, so within one cell it cannot say which of two
  neighbours is nearer. The walk distance is therefore `max(route, straight)`: the detour whenever
  there is one, the honest sub-cell distance whenever there is not, and a walk is never shorter than
  either.
- **A last resort that ignores blocking entirely.** Blocking exists to stop the bot walking through
  something to reach somewhere better; it has nothing to say once staying put is lethal too. So
  `cornered` widened from "inside a collider now" to "something is coming for the cell I am in", and
  a third candidate is accumulated in the same pass that ignores blocking outright. The route's COST
  still shapes which way it goes - the cheapest route still crosses the fewest lethal cells - only
  the veto is lifted.

Measured on the corpus: **weathergirl 46.0% -> 56.5%**, dashes 21 -> 35, rasterization unchanged at
2.5 ms.

## 8. The rest of the wiring

**The input substitution point** is `BaseAvatarService.GetInput(controller)` — one branch, in the one
place the codebase already documents as the choke point. The bot writes an ordinary `AvatarInput` in
**direction mode**, so no cursor is ever announced.

**Two gates, not one.** `AllowInput` is narrowed by subclasses with questions about the HUMAN's hands
— is a gizmo being dragged, is a text field focused — none of which say anything about whether the
level should go on being played. The bot answers to `AllowSimulation`.

**Rejected: a fifth `IControlDriver`.** It needs a new `ControlDevice` member in the SDK enum plus six
UI surfaces for something no player configures; `ControlDeviceResolver` picks the most recently USED
device, and a bot must override unconditionally rather than win a recency race; `ControlSample` is a
shape built for devices and would re-resolve the bot's direction through cursor modes it must not be
subject to; and it puts the feature below `Services.Root`, where `PlayData` is unreachable.

**Where it turns on:** `LevelPlayerInfo.AutoLevel` in game (plumbed since long before there was a bot
to read it), `UserSettings.GameEditor.Player.BotControl` in the editor — which changes what the
preview player's toggle MEANS rather than adding a second toggle. `PlayerService.ForceUpdated` is the
one new observable, and it is the editor's whole surface here without `Services.Root` learning that
`GameEditor` exists.

**Debug overlays** (`BotDebugOverlayService`, band `ValueRules.MinLayerBotDebug` = 1450) compute
nothing: every number is read back off the lookahead, so what is on screen and what the bot acted on
cannot disagree. A master preference that is off, three parts that are on.

**Diagnostics.** `BotSettings.DiagnosticsInterval` (0 = silent) prints one throttled line carrying the
four things that separate the failure modes: where the cost went (build / rasterize / decide, so "the
bot is slow" can be answered rather than argued), how full the horizon actually is, how safe it thinks
it is and how long until impact, and how much of its dash it is spending and why.

---

## 9. What the first version got wrong

Six failures, all found by playing a real level (`volcano`) rather than by any test. Every one was
silent: nothing logged, nothing on screen, the bot simply played badly in a way that looked like bad
tuning. They are recorded here because each has a general shape worth recognising again.

### 9.1 The ring demanded an exact slot boundary — so there was no lookahead

`SlotOf` returned "unanswerable" unless `(frame - anchor) % stride == 0`, and the ring was thrown away
and re-anchored whenever it did. At a stride of one frame that never fires. At a stride of three the
playhead misses the boundary on **two ticks out of three**, so the window was destroyed and rebuilt on
two ticks out of three and never grew past a slot or two.

Symptoms: the bot "only saw what was already on screen" (horizon 0.15s instead of 0.5s), it **never
dashed** (a dash is gated on the ring being warm, and it never was), and it cost *more* than designed
(two wasted Builds per tick instead of a third of one).

**The general shape:** a latent constraint that is vacuous at one parameter value and catastrophic at
another. The bug was written with `RingSlots = 30`, where `stride` is always 1; reducing the slot
count as a performance change is what exposed it. Fixed by rolling whole slots and ignoring the
remainder.

### 9.2 The decay forgave lethal cells, so the horizon was decorative

`slack = (1 - w) * InfluenceRadius` was added unconditionally. At a quarter-second decay a cell the
bot was about to be killed in read as `+3` out of `+4` — safer than most of the screen. The bot
ignored every laser until one or two frames before impact, **having built a whole lookahead to do
it**.

Fixed by `BotMath.Forgive`: a lethal cell may be forgiven up to touching, never past it. The ordering
decay exists for still holds — the same hit further away compares better — but never better than 0.

### 9.3 The field was flat inside a collider, so the bot lived in big ones

`BoxDistance` returns 0 everywhere inside a collider. With no gradient the argmax has nothing to
climb, so a bot inside something wider than its own reach broke the tie on distance and **stayed
exactly where it was**. Fixed by going signed (section 4).

### 9.4 A per-shape footprint cap reported big colliders as partly clear

`MaxCellsPerShapeAxis` trimmed a screen-filling collider to its middle columns; the outer ones kept
the "clear" value they were initialized with. The bot sat inside a lethal object, in the part of it
the rasterizer had been told not to look at. Removed outright — the grid is the only bound.

### 9.5 The goal had no ceiling, so the bot was never satisfied

Clearance saturated only at the influence radius, four world units. A pocket the avatar fits in
perfectly well (its collision radius is about a quarter of a unit) still read as bad, and somewhere
across the screen read as good — so the bot spent the level trying to migrate, and **oscillated on the
boundary** wherever the migration was blocked. "It cannot get past two thin lasers" was this, not a
dash problem.

Fixed by **tolerance**: the score saturates at `ComfortRadii * avatarRadius`, so anything roomy enough
ties and the tie-break falls through to distance, which resolves to "stay where you are". Only the
comparison saturates — the reported clearance and the debug grid stay the true distance.

### 9.6 The camera edge was an attractor, not a constraint

The border's distance peaks at half the camera in the middle of the frame, so an unsaturated edge term
is a pyramid with its apex at the centre — and through the `min` it quietly pulled the bot to the
middle of the screen wherever obstacles were further away than the frame is wide. Capped at the
influence radius, the border is a constraint near itself and nothing once the bot is comfortably
inside, which also makes it disappear entirely when there are colliders closer than it on every side.

### 9.7 The bot dashed while standing still

Two causes, both from the same coupling: `AvatarController` reads the direction as a throttle as well
as a direction. A tapered vector throttled the dash to a fraction of its distance; an empty one left
`_initialDashHasMove` false and sent the avatar off along its idle facing angle. Fixed by the travel
gate and the full-magnitude dash frame (section 6).

### 9.8 The edge weight erased the sign, so the camera could not move

9.6 made the border stop pulling the bot inwards. It did not make the border a wall, and the reason
was one interpolation: `lerp(InfluenceRadius, distance - avatarRadius, EdgeWeight)` applied to a
NEGATIVE distance returns a POSITIVE number. At the shipped weight of 0.6, a point one unit outside
the frame reported +0.79 of clearance — so a camera panning over the bot was, to the field, a camera
moving into open space.

The future border was resolved correctly the whole time: each slot carries its own camera and its own
affine map, so a world point really is measured against the frame it will be in. The weight then threw
that answer away. The bot looked exactly as if it could not see the camera at all, and the actual
defect was three tokens wide.

The rule, now stated as `BotMath.EdgeClearance` and enforced by a sweep over every weight and every
distance: **a weight may soften a preference, it may never flip a verdict's sign.** Outside the frame
is not somewhere the bot would rather not be — it is somewhere `ClampToCameraView` will not let it be,
so no tuning may report it as room. Inside, the weight does exactly what it always did.

This is the third member of one family, and they are worth reading together: 9.2 (the decay lifting a
lethal cell), the earlier bug where the weight SCALED the distance rather than interpolating it, and
this. All three are a modifier that was allowed to rewrite a fatality into a preference.

It also removes the need for any "lead the camera" heuristic. With the border a real constraint, a
frame moving right makes every cell it is leaving negative, so the reachable maximum slides right on
its own. Running along with the camera is *derived* rather than told.

### 9.9 "Cornered" meant "scoring badly", which a moving camera does to everything

`cornered` suspends the straight-line path check, and it exists for one situation: the bot is INSIDE
something, every route out starts lethal, and refusing all of them would pin it where it is dying. It
was computed as `AvatarClearance() < 0`.

Once 9.8 made the border count, that predicate became true on every fast scroller — the avatar's own
cell is one the camera is about to leave — so the bot declared itself cornered continuously: no path
check, and a standing invitation to dash. The fix is to read `FirstHit`, which is written from the
obstacle term alone and deliberately never from the edge: `cornered = avatarFirstHit == 0`.

The same distinction had to reach `IsPathClear`, and there it was not a refinement but a rescue.
Judging a sample by the collapsed clearance means the sample nearest the avatar — its own cell, which
it cannot step out of for free — refuses every candidate at once, walk and dash alike, and the job
returns no decision at all. A blank bot on every panning level. So a sample blocks only when it is
negative *and* has a `FirstHit`: lethal, not merely about to be off-screen.

**A cell the border is about to sweep is not a cell the bot is inside.** Both read as negative
clearance, and `FirstHit` is the only thing that tells them apart.

### 9.10 Zero was not lethal, so damage minimisation switched itself off

`IsBetter`'s first rung — between two cells that both end in a hit, prefer the one hit LATER — was
gated on `clearance < 0`. But `Forgive` caps a lethal cell **at zero**, so wherever the forgiveness
exceeds the depth, which is most of any region the bot is about to be hit in, every cell collapses
onto exactly `0.000` and they all compare EQUAL. The rung never fired, the comparison fell through to
distance, and the bot took the NEAREST of them — which is usually the cell it is already standing in.

Thirty-five consecutive ticks of `0.000` on weathergirl, with "which of these buys me the most time"
never asked. One character: `<= 0`. Zero means touching, and touching is not a place to stand.

### 9.11 It stood perfectly still inside a collider

`DecodeClearance` floors at `-InfluenceRadius`, so deep inside a large collider the field is not
merely bad, it is **flat** — every cell reports the same number. Every cell ties, the distance
tie-break decides, the nearest cell is the one under the bot's feet, and the target lands inside the
deadband. Sixty consecutive ticks at one position, at exactly `-4.40`, waiting to be killed.

The distance tie-break is correct only while the cell is SAFE. With no information in the field there
is nothing to steer by, so the bot now steers by the wander drift at full speed and re-samples
somewhere else. Any motion beats none: standing still is the one choice guaranteed not to leave.

### 9.12 Inside the box is not inside the shape

The one that had been disabling the bot outright. Clearance is measured against a collider's oriented
BOUNDING BOX, and §10 recorded that as merely pessimistic — extra room for a sliced shape, never a
life. That is true outside the box. Inside it, the box does not approximate the shape, it **replaces**
it, and for a hollow collider it replaces it with its own opposite.

weathergirl frames its whole stage with a 148×90 `Custom 4-gon Outline` — a border filling 45% of its
own bounding box, with a real `ColliderId`. So every cell of the room inside it read as several units
DEEP in a lethal object. The field saturated onto its floor across the entire screen, 9.11 followed
from it, and the bot stood still inside a phantom while the real triangles never touched it. No damage,
no warning, and no way to tell from the outside that anything was wrong.

`UseTriangleDistance` did not help, because it refined the OUTSIDE only. The two sides ask different
questions of the same triangle soup and **only one of them is optional**:

- **Outside** — "how far to the nearest triangle". A refinement. It stays behind the flag and stays
  OFF, because it is where nearly all the cost is: every cell within the influence radius of every
  collider, walking a soup that reaches 64 triangles for a 32-gon outline. Measured on weathergirl at
  **28 ms in the worst tick and 4 ms on average**, against 1 ms without.
- **Inside** — "am I in the shape at all". A correction, never optional, and the cheap half: it stops
  at the first triangle that contains the point, which for a filled shape is the first one tested.
  Zero back means yes and the box's own depth stands (the triangle metric has no depth to offer, and
  flattening the interior to zero would undo 9.3); anything positive means a HOLE, and that distance
  is the truth. Measured back at **1.8 ms average**.

An **empty triangle slice must disable both**, and that is a trap worth naming: "distance to the
nearest triangle" over an empty soup is infinity, so a collider whose id resolves to nothing would be
erased from the field entirely rather than measured coarsely. The box is the fallback, and the box is
never wrong in the dangerous direction.

### 9.13 It strolled away from live threats

`WanderSpeed` caps the emitted vector at 35% while the bot is only wandering, and "only wandering" was
decided by the clearance of the cell it was walking TOWARDS. So a bot leaving a cell fifty milliseconds
from lethal ambled out of it, because the roomy cell it had chosen cleared the comfort bar all by
itself.

Nothing to run from is a property of where the bot IS. The stroll is now gated on the avatar's own
cell being clear for the whole horizon as well; anything arriving cancels it.

---

## 10. Known limits, accepted rather than overlooked

- **Camera shake in a lookahead slot is not the shake that will happen.** `FrameMath.GetShake` is the
  engine's one deliberately frame-dependent draw, so a future slot carries a different sample.
  Colliders are world-space and unaffected; only the edge term is, by at most the shake amplitude,
  which the saturation now absorbs as well. **Do not "fix" this by disabling shake in the lookahead** —
  that would make the lookahead camera disagree with the live one on the frames where they coincide.
- **The OBB metric is very pessimistic on a sliced shape, OUTSIDE it.** Expect the bot to give sliced
  shapes more room than a human would; `UseTriangleDistance` is the escape hatch, and it costs about
  four times the rasterization (§9.12). Inside the box this is no longer a limit — it was a defect,
  and it is fixed.
- **The grid is 32×18 and a slot is three frames.** A small, fast bullet can cross a cell between two
  samples, so the field can report room the bot does not have. This is what the corpus now fails on
  (§11) and it is a straight cost trade rather than a bug: the answer is a finer grid, a shorter
  stride, or both, and all three cost rasterization.
- **The bot knows future colliders, not patterns.** A beam drawn with a Null `ColliderId` that turns
  solid later is dodged only once the collider exists — correctly, since that is when it becomes
  dangerous.
- **Burst is off** (`BH_USE_BURST` is disabled by default and `BuildInstancesJob`'s attribute is
  commented out for an unresolved VFX bug), so the extra Build is not accelerated. Measure with the
  diagnostics line before raising `RingSlots`.
- **The path check is one segment, not a route.** A pocket reachable only by going the wrong way first
  is still invisible to the bot. Widening this to an actual search was rejected for the plan's original
  reason and would be a different feature.
- **`InfluenceRadius` is a world-unit constant** and is the tunable most likely to be wrong: a level
  zooming the camera from 20 units wide to 4 changes what "4 units of clearance" means by 5×.
  Expressing it as a fraction of the camera height is the obvious next change. `ComfortRadii` does not
  have this problem — it is already relative to the avatar.

## 11. The corpus: levels the bot has to clear

Every rule above has a hand-built grid behind it in `GamePlayer.Tests`. What a unit test cannot cover
is the thing that actually breaks this bot: an author's imagination is larger than the rule set, and
each of 9.1 to 9.9 was found by *playing a level*, not by a red test. So the levels themselves are the
regression suite.

`<project>/TestLevels/BotCorpus/<name>/` holds one folder per level (or wherever `BH_BOT_CORPUS`
points); `Services.Game.Tests`' `BotCorpusTests` turns each into a named `[UnityTest]` that must
finish the level **without a single collision**. A level goes in the day it beats the bot.

Five decisions worth keeping:

- **It runs the REAL composition** — the Game scene, `RootScope`, `ScopeManager`, the Game scope,
  `PlayerService`, the same `GameAvatarService` the player drives, launched through
  `LevelPlayerInfo.AutoLevel` exactly as the menu launches it. A hand-built double would not carry the
  graph a wild regression arrives through. The scene is three objects, so this is nearly free.
- **`Time.captureDeltaTime`, not `timeScale` and not `speedModifier`.** Determinism is not a nicety
  here: `MaxBuildsPerTick` means the bot's horizon SHRINKS when frames get long, so an unpinned suite
  would test a weaker bot on a slower machine and flake. `speedModifier` is disqualified outright — it
  scales level time but not avatar time (`PlayerService.ProcessTime` advances `timeInframe` with raw
  `deltaTime`), so it would measure a game nobody plays. `timeScale` keeps the ratio but halves the
  decisions per metre. A fixed capture step keeps the simulation bit-identical to a player's steady 60
  and still runs as fast as the machine allows.
- **The observable is `OverlapDetectionProvider.IsCollided`, not `GameCycleService.GameDamage`.** It
  is reachable from the root container alone, it carries the `ObjectId` that hit, and it is strictly
  stronger: `GameDamage` is debounced by `DamageTimeout` and suppressed by immortality. Dash i-frames
  are *already* excluded, because they are implemented by zeroing the query radius rather than by
  ignoring the answer — so "no collisions" and "no damage" cannot disagree here.
- **The tests are in git; the levels are not.** A case is a whole level - a song, images, a document -
  and a suite that grows by one every time the bot loses would put tens of megabytes of binary content
  into a repository that holds none. The corpus sits BESIDE the project (`/TestLevels/`, git-ignored,
  outside `Assets/` so no importer ever looks at a level's song), overridable by `BH_BOT_CORPUS`, the
  same call `ABCorpusTests` makes for the Afterbeat content. An absent corpus yields one sentinel case
  that passes and says where it looked - absent is never red.
- **The corpus is staged, not loaded in place.** A level's own files are addressed by the NAME of the
  folder it sits in (`ResourceUtils.CreateContext` keeps `levelDirectory.Name`), so a level played
  where it lies finds its `level.json` and silently loses its music and images. The test copies the
  case to `<persistentDataPath>/levels/__bot_<name>` for one run. Teaching `ResourceContext` a full
  path is the real fix and is a `Core` API change worth doing on its own terms.

The failure message is the deliverable, and one line in it is the whole point: **clearance below zero
means the bot saw the hit coming and had nowhere to go** (a tuning or level question), **above zero
means it believed it was safe and was wrong** (a clearance-field question). Those send the reader to
opposite ends of this document.

### What the first corpus run found

Three levels went in — a near-empty smoke case, `weathergirl` and `volcano`. The smoke case passed
first time and proved the harness end to end. The other two failed immediately, and the per-tick trace
named the cause in every case without a single replay by hand:

| | before | after |
|---|---|---|
| weathergirl | hit at frame **1110** (7.1%), 60 ticks frozen in place | frame **7149** (46.0%) |
| volcano | — | frame **7069** (49.8%) |
| ticks with negative clearance | 28.1% | 0.6-0.8% |
| rasterization | 1.0 ms mean | 1.8-2.0 ms mean |

Four defects, §9.10 to §9.13, none of which any unit test could have posed: each needed a real level's
content to exist at all. §9.12 in particular had been silently disabling the bot on any level that
frames its stage with a hollow shape, and nothing on screen said so.

### The wall, and the four things that did not move it

After the route landed (§7) the corpus sits at **weathergirl 56.5%, volcano 48.0%**, and both fail the
same way: the field reports one to three world units of room and the bot is touched anyway. Four
attempts to close that, all measured, none kept:

| attempt | idea | result |
|---|---|---|
| sampling margin, whole | inflate the avatar by half a cell's diagonal | 46% -> **13%** |
| sampling margin, capped | cap it at one avatar radius | 46% -> **13%** |
| finer grid | 32x18 -> 64x36 | 46% -> **25%**, and 2.4 -> 5.9 ms rasterization |
| comfort floor | never call less than one cell of room "comfortable" | 46% -> **13%** |

The measurement that explains all four: on these levels the camera reaches 178 units across, so a
32x18 cell is **5.6 world units - fourteen times the avatar's own radius**. The bot clears as much as
it does *because* the field is optimistic about gaps far smaller than one sample. Every form of
conservatism removes those gaps and offers nothing back, because what hit it was never sampled at all;
and a finer grid does not help either, because halving the cell still leaves it six times the avatar
while doubling the cost.

**Per-cell reasoning works for regions and fails for the last two metres.** Everything built on
regions - routing, blocking, damage minimisation, the horizon - behaves well and is cheap. What the
grid cannot answer is "is this exact circle, right now, touching that exact triangle".

Two failures name the two halves of it precisely:

- **Space.** weathergirl at 8785: strolling toward a cell reporting 0.83 of room while the real
  clearance ran out inside the same cell.
- **Time.** volcano at 6807: hit by an object literally named `Hitbox`, alive for frames
  [6807, 6814) - **seven frames** - on its very first frame, with the field at its saturated maximum
  of 3.60 the tick before. The ring's stride is three frames; an object this short is sampled once or
  not at all.

The honest next step is not more grid. It is an exact circle-vs-triangle test for the handful of
points that actually matter - the avatar and the next step or two of its route - laid over the grid
rather than replacing it. `OverlapDetectionProvider.CollideShapes` already answers exactly that
question; the plan rejected it for costing a job dispatch per query, which is right for the thousands
of queries the field needs and irrelevant for the five the last two metres need.

`Services.Game.Tests` is the project's **only PlayMode assembly** — every other test asmdef is
`includePlatforms: ["Editor"]`, which is precisely why none of them could host this. It is the one
place `UnityEngine.TestRunner`/`UnityEditor.TestRunner` had to be listed explicitly: an Editor-platform
test assembly gets them without asking, a PlayMode one does not.
`Assets/Code/Services/Game/Tests/README.md` is the operating manual.

## 12. Not verified

`NativeQuickIntervalTree.Query` was assumed not to mutate the tree — two builders over one
`LevelState` is only sound if it does not. Nothing has misbehaved, but it was reasoned about rather
than read. If bot playback ever produces frames the live simulation disagrees with, that is the first
place to look (`Assets/Plugins/UnityIntervalTree`).
