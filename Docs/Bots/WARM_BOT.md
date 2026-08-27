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

Four phases, in order, each sliced by a wall-clock budget (`FrameBudgetMs`, **8 ms**) so the loading
screen keeps animating and the Cancel button keeps answering.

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

**The reachable set is about one cell, and that measurement is what this rests on.** At 60 fps and
stride 2 a slot is 33 ms; at a move speed of 10 the avatar covers ~0.33 world units, and on a camera
20 units wide a 64-cell grid has cells of 0.31. So the `min` is a small kernel rather than a search,
`PropagateWarmLayerJob` is an `IJobParallelFor` with no heap and no scratch, and the whole plan is
well under a second. **A bake whose reach spanned dozens of cells would need the Dijkstra and would
cost hundreds of times as much** — if the move speed, the stride or the zoom ever grows enough for
that, this is the assumption that breaks first.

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

### Repair — a local re-plan, and the only place the dash is spent

A verified hit re-plans the window `[hit − RepairSlotsBefore, hit + RepairSlotsAfter]` against the
grids already in memory, **rewinds the replay to a checkpoint at that window's start**, and carries
on. So it is one forward pass with backtracking: only what changed is re-flown, and only frames after
the window's start are rebuilt.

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
| `PreferredStride` | 2 | frames between planning slots, before the memory cap has its say |
| `InfluenceRadius` | 4 | past this a collider is not a consideration, and the field's saturation point |
| `UseTriangleDistance` | off | the OBB distance is a proven lower bound, so it errs towards caution |
| `EdgeWeight` | 0.6 | how much the camera border counts. Not 1: the edge costs mobility, a bullet costs a life |
| `SamplingMarginRadii` | 12 | inflates the avatar by half a cell diagonal, so a cell centre is honest about its cell |
| `ComfortRadii` | 9 | clearance that counts as enough, in avatar radii — the field's saturation point |
| `HitPenalty` | 100000 | what one hit costs. Must dominate a whole level of discomfort — see below |
| `MaxMemoryMb` | 192 | a hard ceiling the **stride** gives way to, never exceeded |
| `FrameBudgetMs` | 8 | how much of a frame one slice may take |
| `VerifyStride` | 1 | frames between verification steps. 1 checks every frame the level will play |
| `RepairSlotsBefore` / `After` | 60 / 30 | how wide a window a verified hit re-plans |
| `MaxRepairPasses` | 3 | how many times one window may be re-planned before the hit is accepted |
| `RepairWithDash` | on | whether repair may spend the dash |
| `Diagnostics` | on | one line per bake |

**Three of these carry a dependency nothing in the code enforces.** `ComfortRadii` is set so comfort
lands on the field's saturation point and `SamplingMarginRadii` so it resolves to about half a cell
diagonal — move `Resolution` or `InfluenceRadius` and both have to move with them. And `HitPenalty`
must exceed what a whole level of maximum discomfort can accumulate (`ComfortRadii × avatar radius ×
slots`), or a plan can buy one hit with enough tight cells; at 100000 against ~5400 slots there is
about an order of magnitude of slack.

---

## 9. Known limits, accepted rather than overlooked

- **The verifier steps at the LEVEL's framerate, not the display's.** A player at 165 fps takes
  smaller steps towards the same targets and the chase converges rather than diverging, so the
  positions agree to well under the avatar's own radius — but they are not identical. **This is the
  reason "zero damage" is qualified as "to within measurement error"** and not stated flat.
- **The replay does not knock the avatar back on a hit it finds.** A knockback would invalidate every
  frame after it, so the replay would be measuring a route nobody is going to fly. The repair pass
  answers a hit by changing the route, not by simulating the consequences of keeping it.
- **A coarse plan on a long level is a weaker promise.** The memory cap raises the stride behind the
  author's back; `WarmBakeReport.StrideRaised` is what says so, and it is in the log line.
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
