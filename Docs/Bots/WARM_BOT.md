# Warm Bot v1

Plays a route worked out **before** the run rather than reacting to what it sees. Its promise is the
one the reflex bot cannot make - **zero damage, to within measurement error** - and the price is a
whole extra stage in the level load, tens of seconds long, which the player is warned about before
they pay it and can cancel while they are paying it.

Read [README.md](README.md) first for what is true of every bot - the contract, the substitution
point, and the corpus this one is measured on.

---

## 1. Why it is a different bot rather than a setting on the reflex one

The two invert each other on both axes, which is exactly why one cannot be a mode of the other.

| | Reflex Bot | Warm Bot |
|---|---|---|
| What it knows | the next 1.5 seconds, recomputed every frame | the whole level, worked out once |
| When it pays | every frame, for as long as it runs | once, before the run |
| What it can do | avoid what it can see coming | commit to a plan no lookahead would have found |
| What breaks it | a pattern that had to be entered correctly a second early | the level changing under it |
| How it steers | a direction | a target |

Neither replaces the other. A baked route is only as good as the level being deterministic and
unchanged, which is precisely what an editor scrubbing through an edit is not - so the reflex bot
stays the one that works everywhere, and this one is the one that can be good.

**The seed is what makes a bake possible at all.** Randomness in this engine is *addressed, not
drawn*: a random value resolves to `Hash(seed, keyframe frame, effective layer, span start frame,
track, channel)`, with no generator state, so the same level plays the same on any device in any job
order. A route baked against a seed therefore replays exactly - and a route baked against a different
seed is a different route, which is why the seed is in the route's own key.

---

## 2. Where it lives

```
Assets/Code/GamePlayer/Bots/Warm/
    WarmBake.cs                 the five-phase state machine, sliced across frames
    WarmBotSettings.cs          the tunables (+ Assets/Settings/Game/WarmBotSettings.asset)
    WarmMath.cs                 slots, the memory cap, the cost function, reach
    Models/                     WarmRuntimeSettings, WarmBakeContext, WarmBakeKey, WarmSlot,
                                WarmWaypoint, WarmRoute, WarmBakeReport
    Jobs/                       PropagateWarmLayerJob
Assets/Plugins/BH.SDK/UnityExtensions/Avatars/AvatarMovement.cs
                                the movement model AND the state around it, shared with the real avatar
Assets/Code/GamePlayer/Models/AvatarStep*.cs          its three value types
Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs
Assets/Code/Services/Root/Services/Bots/IBotPrebake.cs
Assets/Code/Services/Game/Services/LoadingBotPrebakeHost.cs
```

Tests: `BH.SDK.UnityExtensions.Tests`' `AvatarMovementTests`/`AvatarMovementStateTests`,
`GamePlayer.Tests`' `WarmMathTests`, `WarmRouteTests`,
`WarmLayerPropagationTests`; `Services.Shared.Tests`' `LoadingScreenServiceTests` for the new stage.

Nothing in the simulation core references any of it, and `LevelPlayer.Simulate` did not gain a line -
the same requirement the reflex lookahead carries, for the same reason.

**What outlives a bake.** Only the `WarmRoute` (a few hundred KB); the grids the plan relaxed over are
tens of MB and are dropped the moment the route is final. That deliberately departs from the reflex
ring's take-lazily-never-give-back rule, which is right for thirty grids reused every tick and wrong for
thousands used once. Waypoints are **uniformly strided**, so the follower's frame-to-waypoint lookup is
O(1); a repair pass rewrites positions in place and never changes which frames exist. A `WarmSlot`
keeps only what the plan cannot recompute once its grid is rasterized (the frame state is far too big
to keep per slot): the camera (a cell index is a different world point in every slot), the avatar's
size and speed, its visibility (drawn or not - a hidden avatar is hit all the same) and whether controls are enabled (the
plan must not steer through a stretch where the level takes them away). Waypoint positions are world
space for the same camera reason, and a route is waypoints in level time rather than an input sequence
because inputs replay only at the delta time they were recorded at and cannot be repaired locally.

---

## 3. What the bake does

Five phases, in order, each sliced by a wall-clock budget (**8 ms**, `LoadingBotPrebakeHost.SliceMs`)
so the loading screen keeps animating and the Cancel button keeps answering.

**`WarmBake` is a step machine, not an `async` method**: every phase reads `ref LevelState`, and a ref
cannot cross an await, so the loop lives in the caller (one line) and `Step` times its own slice, which
is why this assembly never learns that a loading screen exists. The slice budget is wall clock because
what it protects is the FRAME and the phases cost wildly different amounts per unit (a Build is
milliseconds, a plan layer microseconds); counting work would need three counts tuned on three
machines. The bake builds into a scratch state of its own and touches nothing live, which is what lets
it run between a level being built and its first frame being drawn.

### Calibrate - how big is this level, actually

Five frames spread across the level, built and thrown away, to read the camera's own size and the
avatar's own speed. **The stride is resolved from that, not authored**, and nothing is allocated
until it is - the stride decides how much memory the sweep takes.

**This phase exists because guessing froze the bot completely.** The layer transition can only step
to a cell the avatar could actually reach inside one slot; if the walk covers less than one cell, the
only reachable cell is the one it stands in, every layer, all level. The plan is then perfectly
correct and perfectly useless - a route of identical waypoints - and on screen it reads as the bot
standing still rather than as a bug. It did.

The numbers are not marginal. Levels here play on cameras tens of world units across - weathergirl's
frame is 107 - so a 64-cell grid has cells of 1.67 units, while a move speed of 10 at 60 fps covers
0.33 in a two-frame slot. **Five times too short, and worse the wider the camera.**
`WarmMath.StrideForCell` requires one cell DIAGONAL per slot, so all eight neighbours are reachable
and the route can curve rather than moving like a rook.

A median of five samples rather than one frame: a level that opens zoomed out on a title card would
otherwise be planned against that title card for its whole length. Five builds against the sweep's
thousands is nothing, and it usually SAVES far more than it costs - a stride raised from 2 to 11 is
five times fewer slots to build.

**A slot is FRAMES, not seconds**, unlike the reflex bot's real-seconds horizon: that bot reacts in real
time and its window must mean the same at every playback speed, while a bake plans the LEVEL, a fixed
number of frames whatever anyone later plays it at, and a route in level frames is what survives a speed
change at runtime. **The slot lattice is anchored on the level's first frame** (`FrameRules.MinFrame`),
not on zero - the one place a frame really does become an array index: anchoring at zero would put every
slot boundary one frame early and, since `SlotCount` sizes the arrays off a frame COUNT, leave the last
legal frame one slot past the end of them.

**The memory cap is a ceiling the stride gives way to.** Refusing to bake a level that does not fit
would make the bot unavailable on exactly the long levels a baked route is most worth having on, and
dropping the grids and rebuilding them for the plan doubles a sweep that is already the whole cost. The
stride is the LARGEST of three floors: what the author asked for (`PreferredStride`), what the geometry
needs before the plan can move at all (below it the route is identical waypoints, so it is a floor, and
it usually makes the bake cheaper - fewer, coarser slots), and what the memory allows. The last is SOLVED
for, not stepped by doubling (which would overshoot by up to 2x, the difference between a plan and a much
worse one on a device that only just fits). The number it lands on is reported: a coarse plan on a long
level is a weaker promise, and the bake says so.

### Sweep - where nearly all the time goes

For each planning slot: `LevelFrameStateBuilder.BuildGeometry` into one scratch frame state, then
`RasterizeClearanceGridJob` - **the reflex bot's own rasterizer, used verbatim** - into that slot's
clearance grid; the bake reads `ReflexMath` too rather than restating any of it. Two bots planning against two subtly different fields is exactly how one of them ends
up wrong in a way nobody can reproduce in the other.

**A slot is an interval, and it is sampled as one** (`SweepSubSamples`, 3). Sampling a slot once is
sampling its first frame, and everything that moves inside a slot - which is every bullet, and every
track carrying a randomized value - is then invisible to the plan. The failure is not a route that
looks wrong; it is a route the per-frame verifier keeps rejecting while the re-planner keeps
proposing it again, because both read the same blind grid. **The grid is an atomic minimum**, so
several frames rasterized into one slot without clearing between them *are* the pointwise lowest
clearance across that interval - a swept volume, for the price of the extra builds and nothing else.
The samples span the slot inclusive of both ends, because the boundary between two slots is the one
gap the neighbour cannot cover either. Every sub-sample is rasterized in the slot's **own** camera:
a grid is addressed in exactly one camera, since the plan turns its cells back into world points
through it. **The head slot is built like every other**: the reflex ring rasterizes its head from the
LIVE frame, but the bake runs before the level starts, so even the first slot is a future one. A sweep
step is ONE sub-sample per call, not one slot, so the slice budget still bounds it; the slot's FIRST
sub-sample clears the grid and every later one rasterizes into it without clearing. Later frames are laid
over the first frame's camera: objects sit at their true world positions either way, something that left
that view is not represented, and the avatar is clamped inside the view anyway.

Five numbers per slot survive the frame they came from (`WarmSlot`): the camera, the level's Player
Size and Speed tracks, whether the avatar is visible, and whether the level lets anything steer.
**Those four Player numbers were `PlayerFrameData.Default` for every slot of every bake until now** -
`BuildGeometry` skipped `BuildPlayerJob`, which is right for the reflex bot (it reads the avatar off
the live frame) and silently wrong for a whole-level bake. `FramePlayerData` is *constructed* as the
default rather than left empty, so the bake did not read as missing data: it read as a level where
the avatar is always visible, always steering and always size 1, which is a plausible lie and
therefore the worst kind. `BuildGeometry` now takes a `withPlayer` flag, and calibration and each
slot's first sub-sample pass it.

### Plan - a DAG, not a search

The graph is time-expanded: a node is `(slot, cell)` and every edge goes one slot forward. A
three-minute level at 64×36 and stride 2 is about twelve million nodes, which no Dijkstra finishes
inside a level load - but a graph whose edges all point one way is relaxed one layer at a time with no
priority queue at all:

```
cost[s][c] = cellCost(s, c) + min over c' reachable from c in one slot of cost[s+1][c']
```

Run **backwards** from the end, so `cost` means "what the rest of the level costs from here". That
direction is what removes the predecessor array - another whole `slots × cells` buffer - because the
forward trace re-asks the same question one slot at a time.

**The reachable set is about one cell, and the bake makes sure of it** rather than hoping - that is
what the calibration phase is for. So the `min` is a small kernel rather than a search,
`PropagateWarmLayerJob` is an `IJobParallelFor` with no heap and no scratch, and the whole plan is
well under a second. A reach spanning dozens of cells would need a real Dijkstra and cost hundreds of
times as much; a reach falling short of one cell cannot move at all.

**Comfort is a CEILING, so an open stretch is a flat field** - every reachable cell costs exactly the
same and the plan has nothing to choose between them. Left flat, the trace takes whichever cell the
scan reached first, which is a corner, and the bot sits there. Three continuous **grace** terms shape
those regions instead (`WarmMath.GraceReward`): **openness** (prefer room beyond comfort, so the
route leaves a wall before the wall becomes dangerous), **camera bias** (prefer a place in the frame
worth idling at - the middle has the most ways out of it), and **wander** (a slow drift hashed from
the level's own seed, so it is movement that replays rather than randomness). Their sum is bounded by
`WarmMath.GraceCeiling` and is an order of magnitude below one comfort unit: **they reorder cells
that already cost the same and can never reorder a safe cell against a lethal one.**

The kernel is built in **world space** and every candidate is resolved through the *next* slot's own
camera, because a cell index means a different place in every slot. It tests the **disc**, not the
box: a square kernel lets the plan cut a corner the avatar cannot, by up to √2, and every one of those
is a waypoint the follower then fails to reach on time.

### Trace - the field becomes waypoints, then a movement

Walk forward from where the avatar starts, taking the reachable cell with the lowest cost-to-end and
resolving it to a world point through that slot's camera. One kernel scan per slot; single-digit
milliseconds, so it is not sliced.

**The first waypoint is the avatar's exact position, not its cell centre.** Snapping it moved the
very first target by up to half a cell - on a wide camera most of a world unit - so the follower's
first act was a sprint sideways onto a point nothing had asked it to stand on.

**The forward walk spends the dash on the hard places**, and a dash is two things of which the plan
only ever modelled one. Reach is the obvious half - on the shipped avatar a dash covers several slots' worth
of walking, and the shortest dash the game grants is `AvatarRules.MinDashFraction` of it. The half
that matters is the **i-frames**: for `AvatarRules.DashInvulnerabilityTime` the avatar cannot be hit at all, so a stretch the plan calls lethal
costs the route *nothing* to cross. The verifier has honoured that since the first version; the
planner never asked for it. So the rule is now: **if the walk is about to be hit and the dash is up,
dash** - and while the window is open, every candidate is judged by where it *leaves* the route rather
than by what it crosses (`CostAt`'s `forgiveHit`, one hit's worth for the landing cell alone, so every
later hit stays in the number). Spending it for comfort is gone: that burned the cooldown before the
place it was needed.

The **cost field stays walk-only**, and that is what keeps this safe rather than optimistic - a
cooldown is a state dimension and multiplying every layer of a whole-level DP by it is exactly the
memory this design cannot afford. So the backward relaxation assumes no dash and the forward walk,
which has the cooldown as scalar state, can only ever improve on it. The cooldown is rounded **up** in
slots and the i-frame window **down**, both away from the dangerous direction.

**A dash is one shape scaled by one number, and the plan has to ask for that number too.** A cursor
dash is scaled to the distance it is asked for (`AvatarMovement.ResolveDashFraction`), and travel,
i-frames and cooldown scale together - so a leg of a third of the reach buys a third of the i-frames,
and a leg under `AvatarRules.MinDashFraction` of it buys **no dash at all**. The planner resolves that
fraction off the leg it just chose: under the floor the spend is refused outright (the candidate was
picked with the hit forgiven and would otherwise be walked into at full cost), and above it the
i-frame window passed to `WarmMath.InvulnerableSlots` is the constant times that fraction. The
cooldown stays the full constant, which can only ever skip a dash the game would have allowed.

**Both roundings go in the safe direction, and the planner may only under-claim.** The i-frame window is
rounded DOWN and the launch slot is not counted (the dash starts somewhere inside its own slot, so only
whole slots after it are certainly covered). The cooldown is `floor + 1` slots, not `ceil`: the two
agree except where the cooldown divides the slot exactly, and there a dash also waits for a frame
SAMPLED while touchable since the last one (`AvatarMovement.ExposedSinceDash`), so the earliest legal
dash is one verified frame past the cooldown, and a plan asking for the exact boundary would have that
dash swallowed by the verifier. The window is passed as a parameter (the constant times the fraction of
the dash the plan chose), never read from `AvatarRules` inside the helper: a planner assuming the full
constant while the game launched a third of a dash would cross a lethal stretch on protection that was
never granted. The dash is two things, and the plan must use both: reach (five times what a slot of
walking covers on the shipped avatar) and the i-frames, during which a stretch the plan calls lethal
costs nothing to cross. A planner that ignores the i-frames never dashes on whole corpus levels.

**The follower aims at a dashed leg's far end for the whole of it** (`WarmMath.RouteTarget`), and
that is forced by the same scaling: the paced target sits a fraction of a walk away at the instant the
dash would launch, i.e. under the floor, so a paced dash is never launched at all. The far end lies on
the same straight line the pacing walked along, so a swallowed dash costs nothing. Both followers -
the bake's verifier and `WarmBotDriver` through `WarmRoute` - read the route through that one
function, because a verifier aiming elsewhere certifies a run nobody makes.

**It did not fire once for the life of this bot, and the cause was arithmetic.** `lastDashSlot`
started at `int.MinValue` against a guard reading `slot - lastDashSlot >= cooldownSlots` - and
`0 - int.MinValue` overflows int32 straight back to `int.MinValue`, so the comparison was false for
every slot of every level. A flag replaced the sentinel. Nothing reported it, because a bot that never
dashes looks exactly like a bot that never needs to; `WarmBakeReport.Dashes` is what says which.

**Then the route is refined** (`SmoothPasses`, `SmoothWeight`, `RelaxStep`) - two proposals per
waypoint per pass, answering different halves of the same defect.

- **The Laplacian pull takes the staircase off.** The trace answers in cells, so every leg runs along
  one of eight directions and two slots landing on one cell produce a waypoint pair with no distance
  between them - which on screen is a bot that turns by ninety degrees and shivers in place. Neither
  is a planning defect; both are the grid.
- **The clearance push takes the route off the obstacle, at SUB-CELL resolution**, and it is what
  makes a coarse grid survivable at all. The plan inflates the avatar by half a cell diagonal so a
  cell centre may stand for its whole cell; on volcano that was an effective radius of **2.17 against
  the 0.2 hitbox measured beside it** (the hitbox is smaller now - `AvatarRules.CollisionScale` - and `SamplingMarginRadii` is down to
  where the half-cell cap no longer binds - read the pair as the measurement that produced this pass),
  so the grid sees a wall wherever a player sees a corridor. But the grid is a
  *distance field*: interpolating between its samples recovers the ridge down the middle of that
  corridor, which is exactly the line a player takes. Central differences over half a cell give the
  gradient; the point steps up it.

**Neither may overrule the plan.** Both are accepted only when the cost field says the rest of the
level is no worse from the new point, and only when both legs stay inside what the avatar can walk in
a slot. Inside one cell the cost is constant, so the push slides freely there - precisely where the
grid is blind and nowhere else. The endpoints never move: they are where the stretch hands over.

**Moving costs a little** (`StepBias`, 0.02 of one slot's reach), and that is a tie-break rather than
a reluctance. Above the comfort ceiling every reachable cell costs the same, so the kernel scan picks
whichever corner it met first - and two slots whose fields differ in the last decimal pick opposite
corners, which is the shiver. It is measured against the slot's own reach rather than a world
distance, so it means the same thing on a camera 20 units across and one 107 across, and it is an
order of magnitude under the grace terms, so a real reason to drift still wins.

### Verify - the only reason the bot may claim anything, and it has to count like the game

Replay the route through **`AvatarMovement`** - the same value the player's own avatar is moved by -
against **`OverlapDetectionProvider.CollideShapes`**, the same narrowphase the damage path asks, one
level frame at a time. A second Build pass, and the honest half of the cost.

A hit found here is ground truth, not a grid reading. `WarmBakeReport` carries both counts, and the
pair is the diagnostic: **plan 0 with verified 3** means the grid is too coarse for this level, while
**plan 3 with verified 3** means the level has no clean line through it. Only the pair separates them.

**The replay sits through the opening arrival, because the avatar does.** `AvatarController` refuses
both the steering and the dash while its presence ramp runs (`AvatarRules.SpawnTime` from the level
starting), and a replay that walked those frames left the real avatar behind by everything the
route covers in them - then certified the rest of the level against a position the game reaches late
or not at all, since a route running at walking speed is never caught up with. Only the START is
modelled: a route has no respawns in it, for the same reason it has no life count. The hit counting
is deliberately not gated on the ramp even though the ramp is invulnerable, since the ramp is real
seconds against the replay's level clock - counting a hit the game would have ignored is the
under-claiming direction this pass is required to fail in.

### Repair - several hypotheses, and the best one is kept

A verified hit **opens a window** rather than triggering an immediate re-plan. The window is then
flown several ways against the grids already in memory, each flight **scored by the hits it takes**,
and the best-scoring one is kept. Two triggers, and they are the whole of the loop:

- **A flight that was hit moves to the next hypothesis.** It is flown to the window's END first - a
  hypothesis hit twice is worse than one hit once, and abandoning at the first hit cannot see that.
- **Running out of hypotheses OR of clock keeps the optimum of everything found** and walks on.
  `MaxRepairPasses` bounds the count, `RepairWindowMs` bounds the wall time; the clock matters as
  much as the count, because a window whose every hypothesis is expensive is exactly the one that
  holds the loading screen still.

**Each hypothesis reaches one whole `RepairSlotsBefore` further back than the last**
(`WarmMath.RepairAnchor`), to a floor. A hit is usually the consequence of a decision taken well
before it - the route committed to the wrong side of something a second earlier - so widening is what
lets the planner unmake that decision instead of rearranging the last few slots in front of a wall it
cannot avoid. It also **rolls the loading percentage back further each time**, which is the honest
reading of what is happening.

Each also carries a **taboo** around where the last flight was hit, widening with the attempt. It is
a PENALTY the size of a hit rather than a ban: banning the cells around a hit can make a window
unsolvable - a corridor the route must pass through is exactly where a hit happens - and an
unsolvable window returns nothing rather than something worse.

**Everything is restored from the base plan before each hypothesis**, so attempt three is "further
back, with a wider taboo" rather than "further back, on top of whatever the first two left behind".
The replay checkpoints travel with the waypoints: a checkpoint is the replay's state *for a
particular route*, and restoring one without the other leaves the next window rewinding onto a state
that never belonged to the route it is about to fly.

**Two versions of this were wrong before it, both showing up as the loading screen sitting at one
percentage for half a minute.** The first re-ran the SAME deterministic planner over the same window
three times and got the same answer three times, for three times the cost. The second could not
COMPARE: abandoning a flight at its first hit says it was hit, not how badly, so there was nothing to
choose between the attempts when they ran out.

**The dash lives here and nowhere else.** A dash has a cooldown, a cooldown is a state dimension, and
multiplying every layer of a whole-level DP by it is exactly the memory this design cannot afford. A
window a few hundred slots wide can pay for it, and it is where the dash is actually worth having -
crossing the one thing the walk could not get around. The cooldown is rounded **up** into slots, so
the plan can never ask for a dash the avatar would swallow; the replay launches those dashes for real,
i-frames included, or verification would report the hit the dash exists to avoid.

After `MaxRepairPasses` the hit is counted and the replay walks on. **Giving up is an outcome, not a
failure**: the bot still plays the route and the report says how many times it expects to be touched.

---

## 4. Playback

`WarmBotDriver` emits `AvatarInput.FromTarget(position, dash)` - **target mode, the opposite of the
reflex driver's choice, for the opposite reason**. Reflex has a heading and no destination; this has a
destination and no opinion about heading, and handing the avatar a target lets its own chase, step
clamp and arrival snap absorb the difference between the frame rate the route was verified at and the
one the player is running. Nothing announces a cursor either way - a bot is substituted in above
`ControlService`, so `HasCursor` stays false for a player who is not there.

The target is **interpolated** between the two bracketing waypoints. A target that jumped a whole slot
would have the avatar sprinting at each new point and stopping dead on it, several times a second. A
**dashed** leg is the exception and aims at its far end throughout - see the dash-fraction note in
section 3.

**A dash flag belongs to the slot that LEAVES a waypoint**, which is what makes `WarmRoute.IsDashing`
stateless - the frame-to-waypoint division already lands on the point a frame is leaving. Turning that
span into one press is the driver's job (`_dashedIndex`), because only the driver knows which frames it
has already answered; a display running faster than the level asks about the same frame twice.

**A REWIND CLEARS THAT DEBOUNCE, and nothing else in the driver can tell a rewind from a repeat.**
`CheckpointService` moves the playhead of a run that is still going, through `PlayerService
.SeekFrame`, which deliberately fires no `Invalidate` - the route is still this level's. Left
standing, `_dashedIndex` then swallows exactly the press that matters: the checkpoint lands before
the waypoint the last dash was spent on, `IndexOfFrame` answers that same index on the way back
through, the press is refused as a repeat, and the route walks into the hazard the dash existed to
cross - identically on every retry, which is what a player reads as the bot having given up. The
driver keeps the last frame it answered and clears the debounce when the playhead moves backwards.

**`false` only when there is no route at all** - cancelled, failed, or belonging to a different level.
A frame with no instruction is `AvatarInput.None` with `true`, a deliberate stand-still: handing the
avatar back on the frames it has nothing to say about reads as the player's controls flickering.

---

## 5. What invalidates a route, and what deliberately does not

`WarmBakeKey` is three fields - **seed, framerate, frame duration** - and the driver re-checks it
against the live level **every frame** rather than trusting an event to have arrived. A stale route is
worse than no route: it plays confidently into a hazard.

**A level being restarted is not a level changing.** `IBotDriver.Invalidate` fires on a load, a start,
a stop, an edit and a reseed, because for a lookahead all five mean "the frame you planned for is not
the frame that will play". For a route only some of them mean anything, so this driver's `Invalidate`
drops the per-playback bookkeeping and leaves the route standing - and a restart replays it exactly.

**The price is stated rather than hidden:** an in-place EDIT changes the level without changing any of
those three, so a route baked before it would go on being played after it. That is precisely why this
bot bakes on the game screen only and declines in the editor's own preview - the one place a level
changes under a running bot.

---

## 6. Where the bake is triggered, and why there

`Services.Game`'s `GameEntryPoint.PrepareBotAsync`, between the level being built and `GameView` being
shown. **That placement is what makes "normal play only" a fact about the call graph** rather than a
flag somebody could forget to check: `PlayerService` is shared with the editor and must not pay for
this, and the editor's own preview avatar never goes through that entry point at all. The Editor →
Game round trip does go through it, so the Play tab bakes like any other launch.

**Playback is paused across the bake and the level is restarted after it.** Both `InitLevel` and
`ResumeExistingLevel` end in `Restart`, which sets `PlayData.playLevel`, and `PlayerService` ticks
whether or not a screen is drawn - so without the pause the player would arrive thirty seconds into
their own level. The restart is in a `finally`, because a cancelled bake must leave the level exactly
as playable as a finished one; calling it twice is safe, since `ObserveStart`/`ObserveStop` are guarded
by `IsStarted` and `GameCycleService.Start` only re-reads the life count.

**`IBotPrebake` is an optional capability, not a second half of `IBotDriver`.** Putting `PrepareAsync`
on the contract would make the reflex bot implement an empty method to say it has nothing to prepare,
and would invite the next bot to do work there because the hook exists. `BotService.PrepareAsync`
type-checks; a kind that does not implement it costs one `is`.

---

## 7. The loading screen grew a percentage and a Cancel - for this stage alone

`LOADING_HISTORY.md` decision 3 says no percentage anywhere, and the reason still holds for every
other stage: each is one sweep over a whole level with no honest halfway point, so a bar over it would
either lie or tick once per stage. **Baking is the first stage that genuinely counts something**
(slots swept out of slots to sweep), so `ILoadingProgress` lets a stage *offer* a number and every
other stage declines by never calling. An ordinary load looks exactly as it did.

Cancel is `LoadingScreenService.Begin(stage, Action)`: the offer arrives with the session and leaves
with it, so the button cannot outlive the operation it cancels. Pressing it cancels the **bake**, never
the level load around it - the player asked to start playing sooner, not to go back to the menu - and
the driver then has no route, declines every frame, and they steer.

**The cost is stated in the bot picker's `?`, not under it.** Both launch pickers carry the
`hint_menu_level-bot` window, which gives each bot its own paragraph and the warm bot's loading stage
a Warning line. There used to be an always-visible amber caption under the dropdown
(`BotWarningLabel`, `root_bot_warm-warning`), on the argument that the wait lands whether or not
anyone opened the `?`; the author removed it as noise on the launch card. The loading screen's own
stage name and its Cancel button are what a player who did not read the hint still gets.

---

## 8. The shipped configuration

`Assets/Settings/Game/WarmBotSettings.asset`.

| Group | Value | What it is |
|---|---:|---|
| `Resolution` | 64 × 36 | the grid. Bounds the rasterizer quadratically and the memory linearly |
| `PreferredStride` | 2 | a FLOOR, not the value. Calibration and the memory cap both raise it |
| `SweepSubSamples` | 8 | frames rasterized into one slot's grid. Above 1 the grid is a swept minimum rather than a snapshot. **The single most valuable number in this table** - see §10 |
| `InfluenceRadius` | 4 | past this a collider is not a consideration, and the field's saturation point |
| `UseTriangleDistance` | off | the OBB distance is a proven lower bound, so it errs towards caution |
| `EdgeWeight` | 0.6 | how much the camera border counts. Not 1: the edge costs mobility, a bullet costs a life |
| `SamplingMarginRadii` | 1 | inflates the avatar when a cell centre is read. **Was 12**, where the cap always bound at half a cell diagonal - 2.17 against the 0.2 radius that shipped when it was measured (smaller today - `AvatarRules.CollisionScale` - and the cap no longer binds), which alone accounted for 7 of the plan's 12 predicted hits on volcano. 2 → 1 took the corpus 16 → 14 and the plan's own prediction down on three levels of four |
| `ComfortRadii` | **11.33** | clearance that counts as enough, in avatar radii - the field's saturation point. **THE VALUE IS DERIVED, AND IT HAS TO BE RE-DERIVED WHENEVER THE AVATAR'S RADIUS MOVES**, because saturation is `InfluenceRadius - PlanRadius` and `PlanRadius` is `2r` while comfort is `C x r` - so `C = InfluenceRadius / r - 2`, which is NOT constant in `r`. `AvatarRules.CollisionScale` 0.4 → 0.3 on 2026-09-17 took the corpus radius (Player Size 2) from 0.4 to 0.3, saturation from 3.2 to 3.4, and left comfort at `8 x 0.3 = 2.4` - a whole world unit below the point the field stops distinguishing, i.e. a ceiling binding early rather than at the saturation. 11.33 is `4 / 0.3 - 2`. **MEASURED AT SEED 1234, AND THE OUTCOME IS MILDLY NEGATIVE**: the corpus went 8 → 10 (maze 3 → 4, quaternions 1 → 2, party and volcano unmoved, weathergirl held its PASS), which is inside the floor, and the pair says where it landed - **the plan did not move on any level** (0 / 2 / 5 / 4 before and after), while VERIFIED rose (maze 1 → 2, quaternions 1 → 3). A ceiling that binds later changes which cell the trace prefers without changing what the plan believes, so the route it produces is a different one and the verifier likes it slightly less. Kept as a correctness fix with a confirmed mechanism and a non-positive outcome - the same disposition 9 → 8 got - because the alternative is a ceiling knowingly parked a world unit below the saturation. Re-open it with seeds, not with this one number. **Was 9 before 8, which put comfort ABOVE the saturation and broke the ceiling entirely**: with an avatar radius of 0.4 (every corpus level authors Player Size 2) the sampling margin's cap binds at `1 x 0.4`, so `PlanRadius` is 0.8 and the obstacle term saturates at `InfluenceRadius(4) - 0.8 = 3.2` - while comfort was `9 x 0.4 = 3.6`. `CellCost` returns `max(comfort - clearance, 0)`, so no cell could ever reach zero and the plan was permanently in the state its own header warns about: "without the ceiling the plan spends the level migrating towards whatever the roomiest corner happens to be, and oscillates on the boundary wherever the migration is blocked". At 8 the ceiling lands exactly on the saturation, and on a level authoring Size 1 it lands below it, which is the safe direction. **Measured: the mechanism responded exactly as predicted and the hit count did not** - the plan's own prediction fell by one on every level that had one (maze 2 to 1, party 1 to 0, quaternions 6 to 5, volcano 5 to 4), which is the signature of a ceiling that binds where it used to bind nowhere, while the corpus went 14 to 15 and weathergirl held its PASS. Kept as a correctness fix with a confirmed mechanism and a neutral outcome, not as a win |
| `HitPenalty` | 100000 | what one hit costs. Must dominate a whole level of discomfort - see below |
| `OpennessWeight` | 0.02 | per world unit of clearance beyond comfort |
| `CameraBiasWeight` / `SweetSpot` | 0.15 / 0.5 | where in the frame it would rather idle |
| `WanderWeight` / `Period` | 0.1 / 2.5 | the seeded drift that keeps an open stretch moving |
| `PlanWithDash` | on | whether the forward trace may spend the dash, not just repair |
| `SmoothPasses` / `Weight` | 6 / 0.5 | how hard the traced staircase is relaxed, never against the cost field |
| `RelaxStep` | 0.35 | how far one pass pushes a point up the **interpolated** clearance field, in cells - the sub-cell half of the refinement |
| `StepBias` | 0.02 | what moving costs, as a fraction of a slot's reach - the tie-break that stops a flat region shivering |
| `MaxMemoryMb` | 192 | a hard ceiling the **stride** gives way to, never exceeded |
| `FrameBudgetMs` | 8 | how much of a frame one slice may take |
| `VerifyStride` | 1 | frames between verification steps. 1 checks every frame the level will play |
| `RepairSlotsBefore` / `After` | 60 / 30 | how far the FIRST hypothesis reaches either side of a hit |
| `RepairSlotsBeforeMax` | 360 | how far the widening may reach back; the effective floor is the smaller of this and `Before × MaxRepairPasses` |
| `MaxRepairPasses` | 3 | how many different hypotheses one window gets |
| `RepairWindowMs` | 2000 | how long one window may hold the bake before the best answer so far is kept - measured in **bake** milliseconds, not wall clock |
| `RepairWithDash` | on | whether a repair hypothesis may spend the dash |
| `Diagnostics` | on | one line per bake |

**Four of these carry a dependency nothing in the code enforces.** `ComfortRadii` is set so comfort
lands on the field's saturation point and `SamplingMarginRadii` so it resolves to about half a cell
diagonal - move `Resolution` or `InfluenceRadius` and both have to move with them. (`SamplingMargin`
is *capped* at half a cell diagonal, so 12 radii is far above the cap and follows the grid on its
own; `ComfortRadii` hangs off `InfluenceRadius`, which did not move.) `HitPenalty` must
exceed what a whole level of maximum discomfort can accumulate (`ComfortRadii × avatar radius ×
slots`), or a plan can buy one hit with enough tight cells; at 100000 against a few thousand slots
there is about an order of magnitude of slack. And the three **grace** weights must stay well below
one comfort unit, which `WarmMathTests` asserts as an inequality rather than trusting.

---

## 9. Known limits, accepted rather than overlooked

- **The verifier steps at the LEVEL's framerate, not the display's.** A player at 165 fps takes
  smaller steps towards the same targets and the chase converges rather than diverging, so the
  positions agree to well under the avatar's own radius - but they are not identical. **This is the
  reason "zero damage" is qualified as "to within measurement error"** and not stated flat.
- **A hit is an event with a DURATION, and the replay now counts one the way the game does.**
  `GameCycleService.ProcessDamage` takes one life and then blocks damage for
  `AvatarRules.DamageTimeout` - a whole second - so a level that parks the avatar inside a wall for a
  second and a half costs one life, not ninety. The replay used to count every FRAME of every overlap
  and reported **25-31 hits on volcano where the run took 3**; the repair pass is driven by that
  count, so its three windows and their hypotheses were spent almost entirely on phantoms. With the
  timeout reproduced it reports **4**. The shove is reproduced too (`AvatarController.Damage`: away
  from the collision point, captured once, `damageTime` of answering no input) - it was left out on
  the grounds that a knockback invalidates every frame after it, which is true and is exactly the
  point: the real avatar *is* thrown, so a replay that kept following the route was measuring a
  position the game will never be in.
- **A coarse plan on a long level is a weaker promise.** Calibration and the memory cap both raise
  the stride behind the author's back; `WarmBakeReport.StrideRaised` is what says so, and it is in
  the log line.
- **A stall is bounded, not eliminated.** `RepairWindowMs` caps how long one stretch may hold the
  bake, and `MaxRepairWindows` caps how many stretches a level may spend it on - but a level made
  entirely of hard sections still pays both, and the honest signal for that is the loading percentage
  walking backwards rather than standing still. `WarmBakeReport` names it: windows against
  hypotheses, so "every stretch solved first try" and "every stretch fought over" are one glance
  apart.
- **The PLAN's reaction time is one slot, and on a wide camera that is ~180 ms.** The FOLLOWER is
  as sharp as the avatar can be - full walk speed towards the target every frame, with none of the
  heading smoothing the reflex bot deliberately applies - but the route itself can only change
  direction at a slot boundary, where the reflex bot re-decides every frame. That is inherent to a
  memory-bounded whole-level plan, and the grid is what would buy it back: the stride is resolved as
  one cell diagonal of walking, so halving the cell halves the reaction time. **It is paid for
  cubically and that is why the grid stayed at 64 × 36.** Slots scale with the resolution and cells
  with its square, so doubling both axes is roughly eight times the memory and, with the sweep
  sub-sampling on top, a bake long enough that the author asked for it back. 128 × 72 was tried and
  reverted on exactly that measurement; `SweepSubSamples` was kept, because it buys the same kind of
  accuracy for a linear cost in the sweep alone.
- **What happens BETWEEN two sampled frames is still unseen.** `SweepSubSamples` narrows the gap from
  a whole slot to a slot divided by three; it does not close it, and closing it means planning every
  frame. The verify pass walks every frame regardless, so an unseen hazard becomes a verified hit
  rather than a surprise at runtime - but a hit whose cause lies in an unsampled frame is one the
  re-planner cannot see either, which is exactly the shape "it reacts badly in randomized sections"
  had.
- **The camera edge is a comfort term, never a hit.** The avatar is clamped back into the frame every
  frame, so the border cannot damage it - but a plan that hugs it has nowhere to go when something
  arrives. Charging a hit for it would make every level with a moving camera read as unplannable.
- **Nothing is written to disk.** A route lives for the run; every launch bakes again. Persisting one
  needs a key covering the level's own content, which `WarmBakeKey` deliberately does not have.
- **Camera shake in a planned slot is not the shake that will happen** - `FrameMath.GetShake` is the
  engine's one deliberately frame-dependent draw. Colliders are world-space and unaffected; only the
  edge term is, by at most the shake amplitude. The same limit the reflex bot records.
- **No debug overlay.** `ReflexDebugOverlayService` draws a clearance field, which is that bot's own
  vocabulary. A warm bot wanting to draw its route gets its own.

---

## 10. Where it stands

**THE CURRENT NUMBERS ARE THE THREE-SEED RUN OF 2026-09-17**, the first one under the avatar
constants of that day and still at `ComfortRadii` 8 ([README.md](README.md) §5). **Five of fifteen
cases are clean**, against one level of five before.

| case | hits, seeds `1234 / 8675309 / 20260826` | seed 1234 before | plan / verified / actual, seed 1234 |
|---|---|---:|---|
| `weathergirl` | **0 / 0 / 0** | 0 | clean, all three |
| `quaternions` | 1 / 1 / 1 | 3 | 5 / 1 / 1 |
| `volcano` | 1 / 3 / **0** | not re-measured | 4 / 0 / 1 |
| `maze` | 3 / 3 / 1 | 4 | 0 / 1 / 3 |
| `party` | 3 / **0** / 1 | 6 | 2 / 3 / 3 |
| **total** | **18** over 15 cases | 13+ | - |

**The pair reads differently per level now, and the two halves have opposite fixes** (§10's own rule:
verified below actual = the FOLLOWER drifted off a line the bake had flown clean; verified at or above
it = the PLAN never had one). maze `0 / 1 / 3` and volcano `4 / 0 / 1` are follower drift;
quaternions `5 / 1 / 1` is a plan predicting five hits on a route that takes one, i.e. repair windows
spent on a line that was already good enough. That split is the next thing to chase, and it is a
trace question rather than another corpus run.

Below is the pre-change record. Measured at seed 1234, Burst off, on the corpus as re-imported on
2026-09-12. **One level is clean.**

**THE `before` COLUMN IS FROM THE PREVIOUS CORPUS AND IS NOT A BASELINE THIS ONE BEAT OR LOST TO.**
Every level was re-imported from its source that day, which normalised the copy spans an older
materializer had left one frame late and moved each level's object census by about a tenth
(`Docs/Issues/PREFAB_VIRTUALIZATION_HISTORY.md`). The old files were overwritten and cannot be
re-measured, so the column is kept only as the record of what §11's tuning was done against.

| case | result | before | plan | route | verified | repair |
|---|---|---:|---:|---|---:|---|
| `weathergirl@1234/Warm` | **pass, 0 hits** | 0 | 0 | 0+0 | 0 | none |
| `quaternions@1234/Warm` | fail, **3 hits** | 3 | 5 | 6+0 | 5 | 3 windows |
| `maze@1234/Warm` | fail, **4 hits** | 7 | 2 | 3+7 | 4 | 3 windows |
| `party@1234/Warm` | fail, **6 hits** | 2 | 3 | 3+4 | 9 | 4 windows |
| `volcano@1234/Warm` | **not re-measured** | 3 | - | - | - | - |

`route` is `RouteStandHits + RouteCrossHits` - see the section below for what each counts and for
the hypothesis they killed.

The bar is zero, and it is met on one level of five - unchanged. Read [README.md](README.md) §5 on
the noise floor before concluding anything from a count that moved, and note that this time the
content moved too.

**What the re-import did NOT do is reshuffle the plan/verified reading.** quaternions came back
identical on every column (`plan 5 / route 6+0 / verified 5`, 3 hits), which is the strongest
available evidence that the bake is reading the same level the run plays. maze improved (7 → 4) with
`verified 4` now landing exactly on `actual 4`, and party got worse (2 → 6) with `verified 9` above
its actual - so the two levels that moved are still the PLAN's problem by this file's own reading,
not the follower's.

**Where the remaining hits sit is a question the re-import re-opened.** The reading that stood
before it was maze's `plan 2 / route 2+1 / verified 10`: the route itself barely stood in or cut
across a lethal cell, so whatever the verifier's ten hits had in common, it was neither of those.
That pairing has come apart. maze now reads `route 3+7 / verified 4` - ten admitted lethal touches
against four verified hits - while party went the other way, `route 1+7 / verified 4` to
`route 3+4 / verified 9`. Two levels moving in opposite directions on one seed is not a finding; what
it does mean is that the old conclusion was measured on level files that no longer exist, and the
next search has to re-derive it rather than inherit it.

**`SweepSubSamples` 3 → 8 IS THE CHANGE THAT MATTERED, and it is worth reading as a mechanism rather
than as a number.** A slot is eight frames at the resolved stride and was sampled three times, so
everything crossing a cell between two samples was invisible to the plan - and invisible in the one
direction that lies, because the plan then called the line clean. What the corpus showed is exactly
that signature reversing: the plan's OWN predicted hits went UP (maze 0 → 3, party 2 → 3, volcano
5 → 6) while the verifier's went sharply DOWN (maze 22 → 11, volcano 4 → 2, quaternions 5 → 4). A
plan that predicts more and is wrong less is a plan that started seeing the level. Corpus 20 → 16.
The cost is linear and lands entirely in the sweep - maze 48 s → 109 s - and the verify phase gave
most of it back, because there was less left to repair.

**`SamplingMarginRadii` 2 → 1** took it 16 → 14, in the same direction and for the same reason: the
plan inflates the avatar so a cell centre may stand for its cell, and at 2 radii that is three times
the real body. The plan's prediction fell on three levels of four.

### The route's own hit counts, and what they killed

`PlanHits` is read off the DP's cost-to-end at the START CELL, before the forward walk and before
the refinement - so it says whether a clean line EXISTS in the coarse field, not whether the route
actually built is clean. That made the headline pair ambiguous: maze's `plan 2 / verified 10` was
equally consistent with "the field is blind about where the route stops" and with "the field is
blind about how it gets there", and the docs' own reading of the pair assumed the first.

`WarmBakeReport` now carries two counts of the FINISHED waypoints, computed off the grids still in
memory and changing nothing: **`RouteStandHits`**, waypoints whose own cell the plan calls lethal,
and **`RouteCrossHits`**, legs whose two ends are both clear while a cell the leg's corner passes
through is not. The second is the case the cost field cannot express at all - `PropagateWarmLayerJob
.BestNext` charges the cell a route leaves and the cell it lands on, and nothing in between, while
the reach kernel is one cell diagonal so most of every leg is uncharged. A dash leg is skipped only
when the dash's OWN i-frames cover the whole slot (`WarmBake.DashCoversSlot`, the same
`ResolveDashFraction` and `InvulnerableSlots` pair the trace and the verifier use) - the floor under a
dash is one world unit of reach, so a short dash's window can lapse inside the slot it was spent in
and its corner cut is then charged like a walk's.

**It was built to decide, in ONE run and at no risk, whether to build a crossing cost - and it
decided against.** maze came back `route 2+1` against a verifier finding 10: one corner cut in the
whole route, where the hypothesis needed six to nine. party came back `2` actual against `route
1+6` - six corner cuts and almost no damage from them, which is the correlation the hypothesis
rested on, inverted. So maze's plan is not optimistic because of where the route stands (2) or how
it crosses (1); the blindness is somewhere neither number reaches, and the next search should start
by asking what the verifier's ten hits have in common rather than by charging the plan more.

| level | plan | route stand+cross | verified | actual |
|---|---|---|---|---|
| maze | 2 | 2+1 | 10 | 7 |
| party | 1 | 1+6 | 2 | 2 |
| quaternions | 6 | 6+0 | 5 | 3 |
| volcano | 5 | 2+0 | 2 | 2 |
| weathergirl | 0 | 0+0 | 0 | **PASS** |

### Measured neutral, kept anyway

- **The replay is clamped to the camera every frame, because the game clamps it.**
  `GameAvatarService` calls `ClampToCameraView` on every simulated frame and `AvatarMovement`
  deliberately does not contain the clamp, so a replay built on it has to add the clamp back or it
  is simulating an avatar the game cannot produce. The scale is not cosmetic - a knockback runs at
  `KnockoutSpeed` for `DamageTime`, several world units, which the game spends against the
  frame border and the replay used to fly whole. It moved nothing on the corpus, for the same
  reason the frame-order fix moved nothing: the damage timeout debounces a whole second, and the
  window in which the two disagree lies almost entirely inside it.
- **A repair window's budget is accumulated BAKE time, not a stopwatch.** The bake yields the frame
  every few milliseconds, so wall time counts every frame handed back to Unity, and one flight of a
  90-slot window is a few hundred rebuilt frames: at an 8 ms slice that is seconds of wall clock for well
  under a second of work. A 2000 ms wall budget was spent before the FIRST hypothesis ever finished -
  every window on volcano closed with `0 hypotheses` and kept the route it opened on, hits and all.
  A window's saved best flight carries its CHECKPOINTS with its waypoints (a checkpoint is the replay's
  state at a slot boundary for a particular route; restoring one without the other leaves the next
  window anchoring inside it on a state that never belonged to the route it flies). The loading
  percentage is allowed to roll back: clamping it forward made a re-flown window look like a bake that
  had stopped dead for tens of seconds on a dense level.
- **The repair taboo is several marks, each carrying its slot.** It used to be ONE mark per window,
  taken on attempt 0 behind `if (!_hasTaboo)`, with no time coordinate - so it penalised that world
  point in every slot of a window (up to `RepairSlotsBefore * MaxRepairPasses + After` = 210 slots, half a
  minute of level), and attempts 1 and 2 carried a
  bit-identical taboo, differing from attempt 0 only in how far back the anchor reached. That is the
  mechanism behind "tripling `MaxRepairPasses` moved nothing": the search was not short of attempts,
  it was short of new questions. Now up to eight marks accumulate across a window's hypotheses and
  each applies within two slots of where it happened. Also measured neutral at seed 1234.

- **The replay applies the game's gates, in the game's order.** A hidden avatar keeps its radius
  (`WarmBakeContext.RadiusAt` ignores visibility, as `AvatarController.CollisionRadius` does); a dashing one has its radius zeroed by `GameAvatarService`; one inside its damage timeout has the
  collision IGNORED by `GameCycleService` rather than merely survived. Damage lands before the step, as
  in the game (`AvatarController.Damage` is called inside `Simulate` and the knockback it starts is
  spent by the step that follows in the same tick); the shove is aimed once from the collision point and
  not re-aimed per frame, since a shove that chased its source would become a pursuit and the source is
  ordinary level content that may be gone a frame later. **Still one frame off, and stated**: the game
  decides the RADIUS (zero while i-framed) at the end of the previous tick, while the replay evaluates
  these gates with this frame's clock - only a hit landing on the exact tick a dash's invulnerability
  opens or closes can differ, against a position error of up to four hitboxes before the order fix.
  The replay launches the dash through `AvatarMovement.ResolveDashFraction` exactly as the game does (a
  verifier launching a full dash where the game launches a third would certify a crossing the game cannot
  make), and counts `ExposedSinceDash` per VERIFIED frame, so a coarse `VerifyStride` counts fewer than
  the game will and the plan believes the dash returns no sooner than it does - the under-claiming
  direction. The camera used for the clamp is THIS frame's (the game reads the frame it is on) and the
  radius is the real one, not the i-frame zero: an untouchable avatar is still bounded by the frame.
- **`VerifyFrame` collides BEFORE it steps, which is the order the game keeps.** The game's tick is
  `Simulate(N)` building the geometry of frame N and immediately colliding the circle ALREADY
  STORED - written at the end of the previous tick from the position the avatar stepped to on frame
  N-1 - and only then driving the avatar to its frame-N position. So the game always tests a
  position against geometry ONE FRAME NEWER. The verifier built frame N, stepped to position N and
  collided the two together: in sync, which reads like the more correct thing and is not the thing
  being verified. At 60 fps that is one frame of `MoveSpeed` walking, or of `DashSpeed` / `KnockoutSpeed` dashing or
  knockback - each more than the avatar's collision radius.
  It moved NOTHING: every `plan / verified / actual` triple came back identical to the digit
  (maze 2/10/7, party 1/3/2, quaternions 6/2/3, volcano 5/2/2). The reason is the damage timeout -
  hits are debounced over a whole second and most verified hits are frames of sitting inside a
  hazard rather than grazes, so a one-frame shift changes WHICH frame registers and not how many do.
  Kept because the verifier's whole purpose is to reproduce the game's tick, and recorded as neutral
  rather than as a win.

- **`WarmBotDriver.ConsumeDash` asks `CanDash` before spending the index.** It used to write
  `_dashedIndex = index` and return true without asking, and `AvatarController.Dash` SWALLOWS a
  press that fails the gate while saying nothing about it - so a dash refused on the first frame of
  its slot was thrown away for good, every later frame of that slot being refused as a repeat. The
  bake's own verifier does not behave that way: it presses on the first frame where
  `!InDash && CanDash`, i.e. it WAITS for the window. The driver asked once, at the moment a
  cooldown started by the previous dash is most likely to still be running.
  It moved nothing on the corpus at seed 1234 - the same 14 hits, the same per-level split, the same
  dash counts in every bake - so the cooldown never actually landed on a slot boundary here. It is
  kept because it removes a real disagreement between the driver and the thing that verifies it, and
  recorded as neutral rather than as a win.

### What was tried in the same session and refuted

- **More repair.** `MaxRepairPasses` 3 → 8, `RepairSlotsBeforeMax` 360 → 720, `RepairWindowMs`
  2000 → 8000. Hypotheses went 11 → 28 on maze, 8 → 26 on party, 2 → 8 on volcano - and **the
  verified count did not move by one on any level**, nor did the actual. The re-planner reads the
  same grid the plan did, so more attempts at a blind stretch find the same answer more times. This
  is what pointed at `SweepSubSamples`: the constraint was never the search, it was what the search
  could see. `MaxRepairWindows` (64) has never bound either - maze opens three windows for ten
  verified hits, because one window is thirty slots wide and a cluster of hits falls inside it.
- **Shaving the sampling margin a second time.** 2 -> 1 was a real gain (16 -> 14); 1 -> 0.5 is not
  merely a smaller one, it is PATHOLOGICAL. weathergirl - the one level that bakes clean and plays
  clean - stopped terminating: 24 minutes and counting on a case that takes 3.9, against a 30-minute
  per-case timeout. The shape is the one this design warns about in its own repair header: a plan
  optimistic enough that the verifier keeps rejecting it, feeding a repair loop that keeps proposing
  it. One radius of inflation is doing real work, and it is the floor.
- **A finer plan grid.** `Resolution` 64×36 → 96×54, which is the change §9 names as the obvious one
  and which the memory cap does NOT block (131 MB of a 192 MB budget on the longest level). It cost
  party 2 → 5 and volcano 3 → 8, and it failed in BOTH directions at once: volcano's plan went from
  predicting 5 hits to predicting **27**, i.e. at stride 5 it could no longer find a clean line at
  all - and on party and volcano the verified count fell BELOW the actual, which is the follower
  signature. A route with waypoints every five frames instead of eight is one the live avatar's own
  chase cannot fly. Same verdict 128×72 already earned, now with the mechanism attached: **question
  3 in §10 is answered, and the answer is no.**

**Weathergirl is the interesting pass, not smoke.** It is the longer level of the two (15537 frames
against volcano's 14193) and the plan found a clean line through all of it **first try** - no repair
window opened, and the dash was never needed. Volcano differs in one measurable way that explains
everything above: its camera is **178 world units across against weathergirl's 107**, so at a fixed
64 x 36 grid its cells are 2.78 units against 1.67, and its resolved stride is the same 8 frames over
a frame that is two thirds larger. The bot is not worse at volcano; it is looking at volcano through a
coarser lens, and every number in the table follows from that one ratio.

Everything below was measured on that one case, in order, each figure from a full corpus run with
**Burst OFF** (the author's debugging configuration - a shipped build rasterizes about forty times
faster, so no absolute millisecond here is a budget):

| change | plan | verified | dashes | **actual** |
|---|---|---|---|---|
| starting point | 12 | 28 | - | **3** |
| `RepairWindowMs` measured in bake time, not wall clock | 12 | 26 | - | **3** |
| sub-cell refinement + dash for i-frames | 12 | 26 | 0 | **3** |
| the dash's `int.MinValue` overflow fixed | 12 | 31 | 7 | **3** |
| `SamplingMarginRadii` 12 → 2 | **5** | 25 | 3 | **3** |
| the verifier counts hits the way the game does | 5 | **4** | 3 | **3** |
| `RepairWindowMs` 2000 → 6000 (reverted: +21 s, no change) | 5 | 4 | 3 | **3** |

What that says, plainly: **the plan's own fidelity more than doubled and the verifier went from lying
by a factor of eight to agreeing with the run - and the number that matters did not move once.** The
three hits sit between 42% and 50% of the level and survive every mechanism above, which makes them a
property of the plan's resolution on a 178-unit camera rather than of any of the machinery.

### What three seeds measured, and where the bake's time goes

A full corpus run at all three seeds, **Burst OFF** like every figure above.

- **`volcano@1234` reproduced the row above exactly** - plan 5, verified 4, 3 dashes, 3 windows /
  3 hypotheses, 50 s. The bake is deterministic across sessions, so a number here is comparable to
  one taken months apart.
- **VERIFY IS THE COST CENTRE, AND IT SCALES WITH CONTENT RATHER THAN LENGTH.** Per frame it costs
  **2.13-2.15 ms on volcano against 0.60-0.74 ms on weathergirl**, while sweep (**8.1-9.1 ms per
  slot**) and plan (**2.9 ms per slot**) come out the same on both. Weathergirl is the LONGER level
  - 15537 frames against 14193 - and verifies in a third of the time. Verify is **57-61% of
  volcano's bake** against 28-33% of weathergirl's, because it is a narrowphase against however many
  colliders are live rather than a walk over frames.
- **The saving that follows is an early-out, and it carries one condition.** The slot grids are
  still in memory while the replay runs, so a stretch whose clearance stands well clear of the
  avatar's radius cannot be hit and need not be tested. What makes that a trap rather than a free
  third of the bake: the grid is a swept MINIMUM over `SweepSubSamples` samples and does not see
  what crosses a cell between two of them, so the margin has to cover what can move inside one slot
  - otherwise the skip inherits exactly the blindness the sub-sampling exists to narrow.
- **Repair costs nothing and is not worth optimising**: **18-24 ms** on every case, under **0.05%**
  of a bake, 0-3 windows. `RepairWindowMs` and `MaxRepairPasses` never came near binding.
- **`PreferredStride` never binds.** All nine cases report `(raised)` - stride 3 on smoke, 8 on both
  large levels - so calibration or the memory cap wins every time and the authored floor has never
  been the answer.
- **`plan 0` does not imply `verified 0`.** `weathergirl@8675309` planned clean and verified **one**
  hit, spending a repair window on it, so that level is clean on two seeds of three. The plan's own
  optimism is not a measurement.

**Question 3 below is what this strengthens**: at ONE grid and ONE stride, volcano planned **5 / 7 /
6** hits across the three seeds against weathergirl's **0 / 0 / 0**. That is a property of the
level, not of the seed.

The honest next questions, in order:

1. **What the bake costs with Burst ON.** Every millisecond in §8 and above is the debugging
   configuration. Until this is measured, nothing here is a budget.
2. **Whether the three hits are avoidable at all at stride 8.** A slot is 133 ms on volcano; if the
   window they sit in demands a correction inside that, no amount of repair will find it and the
   answer is a per-level stride rather than a global one.
3. **A stride and a resolution resolved PER LEVEL rather than globally.** This is now the concrete
   finding rather than a guess: weathergirl passes and volcano does not, and the two differ by a
   factor of 1.7 in camera width at one shared grid. `WarmMath.StrideForCell` already resolves the
   stride from the level's own camera; the RESOLUTION does not, and on the evidence here it should -
   a wide camera needs more cells to hold the same world detail, and the memory cap is what should
   bound that rather than a fixed number that is generous on one level and blind on another.
