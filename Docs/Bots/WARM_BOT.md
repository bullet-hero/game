# Warm Bot v1

Plays a route worked out **before** the run rather than reacting to what it sees. Its promise is the
one the reflex bot cannot make — **zero damage, to within measurement error** — and the price is a
whole extra stage in the level load, tens of seconds long, which the player is warned about before
they pay it and can cancel while they are paying it.

Read [README.md](README.md) first for what is true of every bot — the contract, the substitution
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
unchanged, which is precisely what an editor scrubbing through an edit is not — so the reflex bot
stays the one that works everywhere, and this one is the one that can be good.

**The seed is what makes a bake possible at all.** Randomness in this engine is *addressed, not
drawn*: a random value resolves to `Hash(seed, keyframe frame, effective layer, span start frame,
track, channel)`, with no generator state, so the same level plays the same on any device in any job
order. A route baked against a seed therefore replays exactly — and a route baked against a different
seed is a different route, which is why the seed is in the route's own key.

---

## 2. Where it lives

```
Assets/Code/GamePlayer/Bots/Warm/
    WarmBake.cs                 the four-phase state machine, sliced across frames
    WarmBotSettings.cs          the tunables (+ Assets/Settings/Game/WarmBotSettings.asset)
    WarmMath.cs                 slots, the memory cap, the cost function, reach
    Models/                     WarmRuntimeSettings, WarmBakeContext, WarmBakeKey, WarmSlot,
                                WarmWaypoint, WarmRoute, WarmReplayCheckpoint, WarmBakeReport
    Jobs/                       PropagateWarmLayerJob
Assets/Code/GamePlayer/Utils/AvatarStepMath.cs        the movement model, shared with the real avatar
Assets/Code/GamePlayer/Models/AvatarStep*.cs          its three value types
Assets/Code/Services/Root/Services/Bots/WarmBotDriver.cs
Assets/Code/Services/Root/Services/Bots/IBotPrebake.cs
Assets/Code/Services/Game/Services/LoadingBotPrebakeHost.cs
```

Tests: `GamePlayer.Tests`' `AvatarStepMathTests`, `WarmMathTests`, `WarmRouteTests`,
`WarmLayerPropagationTests`; `Services.Shared.Tests`' `LoadingScreenServiceTests` for the new stage.

Nothing in the simulation core references any of it, and `LevelPlayer.Simulate` did not gain a line —
the same requirement the reflex lookahead carries, for the same reason.

---

## 3. What the bake does

Five phases, in order, each sliced by a wall-clock budget (**8 ms**, `LoadingBotPrebakeHost.SliceMs`)
so the loading screen keeps animating and the Cancel button keeps answering.

### Calibrate — how big is this level, actually

Five frames spread across the level, built and thrown away, to read the camera's own size and the
avatar's own speed. **The stride is resolved from that, not authored**, and nothing is allocated
until it is — the stride decides how much memory the sweep takes.

**This phase exists because guessing froze the bot completely.** The layer transition can only step
to a cell the avatar could actually reach inside one slot; if the walk covers less than one cell, the
only reachable cell is the one it stands in, every layer, all level. The plan is then perfectly
correct and perfectly useless — a route of identical waypoints — and on screen it reads as the bot
standing still rather than as a bug. It did.

The numbers are not marginal. Levels here play on cameras tens of world units across — weathergirl's
frame is 107 — so a 64-cell grid has cells of 1.67 units, while a move speed of 10 at 60 fps covers
0.33 in a two-frame slot. **Five times too short, and worse the wider the camera.**
`WarmMath.StrideForCell` requires one cell DIAGONAL per slot, so all eight neighbours are reachable
and the route can curve rather than moving like a rook.

A median of five samples rather than one frame: a level that opens zoomed out on a title card would
otherwise be planned against that title card for its whole length. Five builds against the sweep's
thousands is nothing, and it usually SAVES far more than it costs — a stride raised from 2 to 11 is
five times fewer slots to build.

### Sweep — where nearly all the time goes

For each planning slot, at frame `slot * Stride`: `LevelFrameStateBuilder.BuildGeometry` into one
scratch frame state, then `RasterizeClearanceGridJob` — **the reflex bot's own rasterizer, used
verbatim** — into that slot's clearance grid. Two bots planning against two subtly different fields is
exactly how one of them ends up wrong in a way nobody can reproduce in the other.

Five numbers per slot survive the frame they came from (`WarmSlot`): the camera, the level's Player
Size and Speed tracks, whether the avatar is visible, and whether the level lets anything steer.

### Plan — a DAG, not a search

The graph is time-expanded: a node is `(slot, cell)` and every edge goes one slot forward. A
three-minute level at 64×36 and stride 2 is about twelve million nodes, which no Dijkstra finishes
inside a level load — but a graph whose edges all point one way is relaxed one layer at a time with no
priority queue at all:

```
cost[s][c] = cellCost(s, c) + min over c' reachable from c in one slot of cost[s+1][c']
```

Run **backwards** from the end, so `cost` means "what the rest of the level costs from here". That
direction is what removes the predecessor array — another whole `slots × cells` buffer — because the
forward trace re-asks the same question one slot at a time.

**The reachable set is about one cell, and the bake makes sure of it** rather than hoping — that is
what the calibration phase is for. So the `min` is a small kernel rather than a search,
`PropagateWarmLayerJob` is an `IJobParallelFor` with no heap and no scratch, and the whole plan is
well under a second. A reach spanning dozens of cells would need a real Dijkstra and cost hundreds of
times as much; a reach falling short of one cell cannot move at all.

**Comfort is a CEILING, so an open stretch is a flat field** — every reachable cell costs exactly the
same and the plan has nothing to choose between them. Left flat, the trace takes whichever cell the
scan reached first, which is a corner, and the bot sits there. Three continuous **grace** terms shape
those regions instead (`WarmMath.GraceReward`): **openness** (prefer room beyond comfort, so the
route leaves a wall before the wall becomes dangerous), **camera bias** (prefer a place in the frame
worth idling at — the middle has the most ways out of it), and **wander** (a slow drift hashed from
the level's own seed, so it is movement that replays rather than randomness). Their sum is bounded by
`WarmMath.GraceCeiling` and is an order of magnitude below one comfort unit: **they reorder cells
that already cost the same and can never reorder a safe cell against a lethal one.**

The kernel is built in **world space** and every candidate is resolved through the *next* slot's own
camera, because a cell index means a different place in every slot. It tests the **disc**, not the
box: a square kernel lets the plan cut a corner the avatar cannot, by up to √2, and every one of those
is a waypoint the follower then fails to reach on time.

### Trace — the field becomes waypoints

Walk forward from where the avatar starts, taking the reachable cell with the lowest cost-to-end and
resolving it to a world point through that slot's camera. One kernel scan per slot; single-digit
milliseconds, so it is not sliced.

### Verify — the only reason the bot may claim anything

Replay the route through **`AvatarStepMath`** — the same function the player's own avatar is moved by
— against **`OverlapDetectionProvider.CollideShapes`**, the same narrowphase the damage path asks, one
level frame at a time. A second Build pass, and the honest half of the cost.

A hit found here is ground truth, not a grid reading. `WarmBakeReport` carries both counts, and the
pair is the diagnostic: **plan 0 with verified 3** means the grid is too coarse for this level, while
**plan 3 with verified 3** means the level has no clean line through it. Only the pair separates them.

### Repair — several hypotheses, and the best one is kept

A verified hit **opens a window** rather than triggering an immediate re-plan. The window is then
flown several ways against the grids already in memory, each flight **scored by the hits it takes**,
and the best-scoring one is kept. Two triggers, and they are the whole of the loop:

- **A flight that was hit moves to the next hypothesis.** It is flown to the window's END first — a
  hypothesis hit twice is worse than one hit once, and abandoning at the first hit cannot see that.
- **Running out of hypotheses OR of clock keeps the optimum of everything found** and walks on.
  `MaxRepairPasses` bounds the count, `RepairWindowMs` bounds the wall time; the clock matters as
  much as the count, because a window whose every hypothesis is expensive is exactly the one that
  holds the loading screen still.

**Each hypothesis reaches one whole `RepairSlotsBefore` further back than the last**
(`WarmMath.RepairAnchor`), to a floor. A hit is usually the consequence of a decision taken well
before it — the route committed to the wrong side of something a second earlier — so widening is what
lets the planner unmake that decision instead of rearranging the last few slots in front of a wall it
cannot avoid. It also **rolls the loading percentage back further each time**, which is the honest
reading of what is happening.

Each also carries a **taboo** around where the last flight was hit, widening with the attempt. It is
a PENALTY the size of a hit rather than a ban: banning the cells around a hit can make a window
unsolvable — a corridor the route must pass through is exactly where a hit happens — and an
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
window a few hundred slots wide can pay for it, and it is where the dash is actually worth having —
crossing the one thing the walk could not get around. The cooldown is rounded **up** into slots, so
the plan can never ask for a dash the avatar would swallow; the replay launches those dashes for real,
i-frames included, or verification would report the hit the dash exists to avoid.

After `MaxRepairPasses` the hit is counted and the replay walks on. **Giving up is an outcome, not a
failure**: the bot still plays the route and the report says how many times it expects to be touched.

---

## 4. Playback

`WarmBotDriver` emits `AvatarInput.FromTarget(position, dash)` — **target mode, the opposite of the
reflex driver's choice, for the opposite reason**. Reflex has a heading and no destination; this has a
destination and no opinion about heading, and handing the avatar a target lets its own chase, step
clamp and arrival snap absorb the difference between the frame rate the route was verified at and the
one the player is running. Nothing announces a cursor either way — a bot is substituted in above
`ControlService`, so `HasCursor` stays false for a player who is not there.

The target is **interpolated** between the two bracketing waypoints. A target that jumped a whole slot
would have the avatar sprinting at each new point and stopping dead on it, several times a second.

**A dash flag belongs to the slot that LEAVES a waypoint**, which is what makes `WarmRoute.IsDashing`
stateless — the frame-to-waypoint division already lands on the point a frame is leaving. Turning that
span into one press is the driver's job (`_dashedIndex`), because only the driver knows which frames it
has already answered; a display running faster than the level asks about the same frame twice.

**`false` only when there is no route at all** — cancelled, failed, or belonging to a different level.
A frame with no instruction is `AvatarInput.None` with `true`, a deliberate stand-still: handing the
avatar back on the frames it has nothing to say about reads as the player's controls flickering.

---

## 5. What invalidates a route, and what deliberately does not

`WarmBakeKey` is three fields — **seed, framerate, frame duration** — and the driver re-checks it
against the live level **every frame** rather than trusting an event to have arrived. A stale route is
worse than no route: it plays confidently into a hazard.

**A level being restarted is not a level changing.** `IBotDriver.Invalidate` fires on a load, a start,
a stop, an edit and a reseed, because for a lookahead all five mean "the frame you planned for is not
the frame that will play". For a route only some of them mean anything, so this driver's `Invalidate`
drops the per-playback bookkeeping and leaves the route standing — and a restart replays it exactly.

**The price is stated rather than hidden:** an in-place EDIT changes the level without changing any of
those three, so a route baked before it would go on being played after it. That is precisely why this
bot bakes on the game screen only and declines in the editor's own preview — the one place a level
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
whether or not a screen is drawn — so without the pause the player would arrive thirty seconds into
their own level. The restart is in a `finally`, because a cancelled bake must leave the level exactly
as playable as a finished one; calling it twice is safe, since `ObserveStart`/`ObserveStop` are guarded
by `IsStarted` and `GameCycleService.Start` only re-reads the life count.

**`IBotPrebake` is an optional capability, not a second half of `IBotDriver`.** Putting `PrepareAsync`
on the contract would make the reflex bot implement an empty method to say it has nothing to prepare,
and would invite the next bot to do work there because the hook exists. `BotService.PrepareAsync`
type-checks; a kind that does not implement it costs one `is`.

---

## 7. The loading screen grew a percentage and a Cancel — for this stage alone

`LOADING_HISTORY.md` decision 3 says no percentage anywhere, and the reason still holds for every
other stage: each is one sweep over a whole level with no honest halfway point, so a bar over it would
either lie or tick once per stage. **Baking is the first stage that genuinely counts something**
(slots swept out of slots to sweep), so `ILoadingProgress` lets a stage *offer* a number and every
other stage declines by never calling. An ordinary load looks exactly as it did.

Cancel is `LoadingScreenService.Begin(stage, Action)`: the offer arrives with the session and leaves
with it, so the button cannot outlive the operation it cancels. Pressing it cancels the **bake**, never
the level load around it — the player asked to start playing sooner, not to go back to the menu — and
the driver then has no route, declines every frame, and they steer.

**The player is also warned before they choose.** `Services.Shared`'s `BotWarningLabel` puts one line
under the bot dropdown on both launch pickers (`root_bot_warm-warning`), shown for this kind alone. A
hint window behind a `?` is not enough: the wait lands whether or not anyone opened it.

---

## 8. The shipped configuration

`Assets/Settings/Game/WarmBotSettings.asset`.

| Group | Value | What it is |
|---|---:|---|
| `Resolution` | 64 × 36 | the grid. Bounds the rasterizer quadratically and the memory linearly |
| `PreferredStride` | 2 | a FLOOR, not the value. Calibration and the memory cap both raise it |
| `InfluenceRadius` | 4 | past this a collider is not a consideration, and the field's saturation point |
| `UseTriangleDistance` | off | the OBB distance is a proven lower bound, so it errs towards caution |
| `EdgeWeight` | 0.6 | how much the camera border counts. Not 1: the edge costs mobility, a bullet costs a life |
| `SamplingMarginRadii` | 12 | inflates the avatar by half a cell diagonal, so a cell centre is honest about its cell |
| `ComfortRadii` | 9 | clearance that counts as enough, in avatar radii — the field's saturation point |
| `HitPenalty` | 100000 | what one hit costs. Must dominate a whole level of discomfort — see below |
| `OpennessWeight` | 0.02 | per world unit of clearance beyond comfort |
| `CameraBiasWeight` / `SweetSpot` | 0.15 / 0.5 | where in the frame it would rather idle |
| `WanderWeight` / `Period` | 0.1 / 2.5 | the seeded drift that keeps an open stretch moving |
| `MaxMemoryMb` | 192 | a hard ceiling the **stride** gives way to, never exceeded |
| `FrameBudgetMs` | 8 | how much of a frame one slice may take |
| `VerifyStride` | 1 | frames between verification steps. 1 checks every frame the level will play |
| `RepairSlotsBefore` / `After` | 60 / 30 | how far the FIRST hypothesis reaches either side of a hit |
| `RepairSlotsBeforeMax` | 360 | how far the widening may reach back; the effective floor is the smaller of this and `Before × MaxRepairPasses` |
| `MaxRepairPasses` | 3 | how many different hypotheses one window gets |
| `RepairWindowMs` | 2000 | how long one window may hold the bake before the best answer so far is kept |
| `RepairWithDash` | on | whether repair may spend the dash |
| `Diagnostics` | on | one line per bake |

**Four of these carry a dependency nothing in the code enforces.** `ComfortRadii` is set so comfort
lands on the field's saturation point and `SamplingMarginRadii` so it resolves to about half a cell
diagonal — move `Resolution` or `InfluenceRadius` and both have to move with them. `HitPenalty` must
exceed what a whole level of maximum discomfort can accumulate (`ComfortRadii × avatar radius ×
slots`), or a plan can buy one hit with enough tight cells; at 100000 against a few thousand slots
there is about an order of magnitude of slack. And the three **grace** weights must stay well below
one comfort unit, which `WarmMathTests` asserts as an inequality rather than trusting.

---

## 9. Known limits, accepted rather than overlooked

- **The verifier steps at the LEVEL's framerate, not the display's.** A player at 165 fps takes
  smaller steps towards the same targets and the chase converges rather than diverging, so the
  positions agree to well under the avatar's own radius — but they are not identical. **This is the
  reason "zero damage" is qualified as "to within measurement error"** and not stated flat.
- **The replay does not knock the avatar back on a hit it finds.** A knockback would invalidate every
  frame after it, so the replay would be measuring a route nobody is going to fly. The repair pass
  answers a hit by changing the route, not by simulating the consequences of keeping it.
- **A coarse plan on a long level is a weaker promise.** Calibration and the memory cap both raise
  the stride behind the author's back; `WarmBakeReport.StrideRaised` is what says so, and it is in
  the log line.
- **A stall is bounded, not eliminated.** `RepairWindowMs` caps how long one stretch may hold the
  bake, and `MaxRepairWindows` caps how many stretches a level may spend it on — but a level made
  entirely of hard sections still pays both, and the honest signal for that is the loading percentage
  walking backwards rather than standing still. `WarmBakeReport` names it: windows against
  hypotheses, so "every stretch solved first try" and "every stretch fought over" are one glance
  apart.
- **The PLAN's reaction time is one slot, and on a wide camera that is ~180 ms.** The FOLLOWER is as
  sharp as the avatar can be — full walk speed towards the target every frame, with none of the
  heading smoothing the reflex bot deliberately applies — but the route itself can only change
  direction at a slot boundary, where the reflex bot re-decides every frame. That is inherent to a
  memory-bounded whole-level plan: halving the slot doubles the memory and the sweep. The verify pass
  is what catches the places where it matters, and the repair pass is what answers them.
- **The camera edge is a comfort term, never a hit.** The avatar is clamped back into the frame every
  frame, so the border cannot damage it — but a plan that hugs it has nowhere to go when something
  arrives. Charging a hit for it would make every level with a moving camera read as unplannable.
- **Nothing is written to disk.** A route lives for the run; every launch bakes again. Persisting one
  needs a key covering the level's own content, which `WarmBakeKey` deliberately does not have.
- **Camera shake in a planned slot is not the shake that will happen** — `FrameMath.GetShake` is the
  engine's one deliberately frame-dependent draw. Colliders are world-space and unaffected; only the
  edge term is, by at most the shake amplitude. The same limit the reflex bot records.
- **No debug overlay.** `ReflexDebugOverlayService` draws a clearance field, which is that bot's own
  vocabulary. A warm bot wanting to draw its route gets its own.

---

## 10. Where it stands

Not yet measured against the corpus. `BotCorpusTests` is the instrument and it is not reflex-specific
— a case is a level and a seed, and the pass criterion is one hit. **The bar this bot is judged
against is not the reflex bot's 2/1/3/3; it is zero.** Read [README.md](README.md) §5 on the noise
floor before concluding anything from a count that moved.

The first numbers worth having, in order:

1. **What the sweep actually costs per slot, Burst ON**, on volcano and weathergirl. Every default in
   §8 is written against an estimate until then, and the Reflex file's §5 records what happens when a
   rasterizer is judged by wall-clock in an unfocused editor.
2. **Whether the plan-only route is already clean.** If verify finds nothing on the corpus, the repair
   pass is smaller than budgeted for and `MaxRepairPasses` can come down.
3. **How far plan hits and verified hits diverge.** That gap is the honest measure of whether 64×36 is
   fine enough, and it is the number that decides resolution — not taste.
