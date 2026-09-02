# Reflex Bot v1

Reads the level a fixed span of real time ahead, every frame, and walks towards whatever room it can
find. It knows nothing about the level before it starts and nothing about it afterwards.

Read [README.md](README.md) first for what is true of every bot — the contract, the substitution
point, and the corpus this one is measured on.

**Facts and measured results only.** Where a value is quoted it is the value in
`Assets/Settings/Game/ReflexBotSettings.asset`, which is the shipped configuration and outranks the
field defaults written in `ReflexBotSettings.cs`.

---

## 1. Where it lives

```
Assets/Code/GamePlayer/Bots/Reflex/
    ReflexLookahead.cs          the ring of grids, and the decision made out of it
    ReflexBotSettings.cs        the tunables (+ Assets/Settings/Game/ReflexBotSettings.asset)
    ReflexMath.cs               every pure function the jobs and the host share
    Models/                     ReflexRuntimeSettings, ReflexProfile, ReflexRingKey, ReflexSlotMap,
                                ReflexTickContext, ReflexFrameContext, ReflexDecision,
                                ReflexDashReason
    Jobs/                       RasterizeClearanceGridJob, CollapseClearanceWindowJob,
                                RouteClearanceGridJob, PickReflexTargetJob,
                                ProbeExactCollisionJob
Assets/Code/Services/Root/Services/Bots/ReflexBotDriver.cs
Assets/Code/Services/GameEditor/Services/ReflexDebugOverlayService.cs   (+ ReflexDebugOverlayMath)
```

Tests: `GamePlayer.Tests`' `ReflexMathTests`, `ReflexSteeringTests`, `ReflexRingKeyTests`,
`ReflexProfileTests`, `ClearanceGridTests`, `RouteClearanceGridTests`, `ReflexRingRollTests`.
The last one is the only one that drives the LOOKAHEAD rather than a job or a formula, and it asks
the single question the ring exists to answer: a window that has rolled onto a frame sees exactly
what a window freshly anchored on it sees.

Nothing in the simulation core references any of it, and `LevelPlayer.Simulate` did not gain a line.
That separability is a requirement: the editor simulates while paused, so a lookahead folded into
`Simulate` would cost a Build per frame on the one screen where the bot is off by default.

---

## 2. What it does each tick

**A ring of GRIDS, not of frame states.** A `LevelFrameState` is every per-frame buffer at the
level's own capacity, so K of them is K times the working set of the whole simulation; K clearance
grids is a few hundred kilobytes. One scratch frame state is unavoidable — a Build has to write
somewhere — and K is not.

1. **Build** one future frame into the scratch state (`MaxBuildsPerTick` **1**), then
2. **Rasterize** (`RasterizeClearanceGridJob`) every collider into a clearance grid: each cell holds
   the distance to the nearest hazard, floored at `-InfluenceRadius`, written with an atomic MIN.
3. **Collapse** (`CollapseClearanceWindowJob`) the ring into one grid: the worst case across
   everything the window can see, each slot forgiven by its own distance in time.
4. **Route** (`RouteClearanceGridJob`) an octile Dijkstra out from the avatar's cell, so reach is a
   route rather than a bearing — a cell behind a wall is not reachable just because it is near.
5. **Pick** (`PickReflexTargetJob`) the best cell that is reachable inside the horizon, and decide
   whether the dash is worth spending to get there.

`ReflexBotDriver` turns the resulting `ReflexDecision` into one `AvatarInput` in **direction mode**,
so no cursor is ever announced and `ControlService.HasCursor` stays false for a player who is not
there.

**The stride floats with playback speed.** The horizon is fixed in real seconds
(`HorizonSeconds` **1.5** over `RingSlots` **30**), so slots consumed per tick is
`RingSlots / (HorizonSeconds * displayFps)` at every speed, negative included. Halving the slot count
doubles the stride and keeps the same reach; what changes is how often a future frame has to be
BUILT, which is the one expensive thing here.

**Rebuild is lazy, and memory is taken lazily and never given back.** A scrub invalidates rather than
rebuilds, and the ring refills at `MaxBuildsPerTick` per tick — so a scrub costs no frame time, at
the price of playing worse for a moment afterwards. Once a session has switched the bot on, the ring
and the scratch live until the driver is disposed.

---

## 3. The shipped configuration

`Assets/Settings/Game/ReflexBotSettings.asset`. **Several features are shipped OFF** — that is the
measured configuration, not an oversight, and the entries below say so where it applies.

| Group | Value | What it is |
|---|---:|---|
| `HorizonSeconds` | 1.5 | how far ahead the window reaches, in real seconds |
| `RingSlots` | 30 | future frames held; with the horizon, this sets the stride |
| `EditorHorizonScale` | 0.5 | the editor keeps half the ring — it scrubs constantly, so most of a full one is rebuild that is thrown away |
| `MenuHorizonSeconds` | 0.35 † | the menu arena's horizon. With no future to read it sizes the reach and nothing else |
| `MenuResolution` | 24 × 14 † | the menu arena's grid. Rasterizing the live frame is its whole per-tick cost |
| `MenuTargetDeadband` | 1 † | must clear a whole grid cell — see below |
| `MenuDashSteeringResponse` | 0.12 † | a near-zero response reads as the avatar spinning mid-dash |
| `MenuWanderWeight` | **0** † | the idle drift is what a watched avatar spends most of its life doing |
| `Resolution` | 32 × 18 | the grid. Bounds the rasterizer quadratically |
| `InfluenceRadius` | 8 | past this a collider is not a consideration, and it is the floor the field saturates at |
| `UseTriangleDistance` | off | the OBB distance is a proven lower bound, so it errs towards caution |
| `DecaySeconds` | 0.75 | how fast a future slot is forgiven |
| `EdgeWeight` | 0.6 | how much the camera border counts as an obstacle. Not 1: the edge costs mobility, a bullet costs a life |
| `ComfortRadii` | 9 | clearance that counts as "enough", in avatar radii — 3.6 world units, the field's saturation point |
| `SamplingMarginRadii` | 12 | inflates the avatar by half a cell diagonal (3.94 units), so a cell centre's value is honest about the cell |
| `ProbeDirections` | **0** | the exact narrowphase pass is OFF |
| `AlarmRadius` | 1 | the "something is coming" check asks the avatar's cell and the eight around it |
| `MinReachCells` / `MinHoldCells` | **0** / **0** | no floor under the candidate filter or the hysteresis radius |
| `ErodeCells` | 1 | a candidate is only comfortable if its neighbourhood is |
| `SwitchMargin` | 0.1 | how much better a challenger must be before the target changes |
| `HoldRadius` / `ArriveRadius` | 1.5 / 1.2 | hysteresis, and where it slows down instead of overshooting |
| `DashGainThreshold` | 0.5 | clearance a dash must buy to be worth spending |
| `DashUrgency` | 0.75 | fraction of the time left it will spend walking before it dashes instead |
| `DashLanding` | on | a dash must land somewhere the collapsed window calls safe |
| `RecoverySeconds` | 1 | after a hit the dash is spent freely — a second collision inside `AvatarRules.DamageTimeout` costs no life, so crossing a hazard to get clear is free |
| `SteeringResponse` / `DashSteeringResponse` | 0.04 / 0.01 | how long the heading takes to turn, walking and mid-dash |
| `WanderWeight` / `Period` / `Speed` | 0.05 / 2.5 / 0.35 | the drift that breaks ties between equally comfortable cells |
| `CameraBiasWeight` / `SweetSpot` | 0.08 / 0.5 | where in the frame it would rather idle |
| `SkipSettledCells` | on | the rasterizer skips a cell no shape can improve |
| `MaxBuildsPerTick` / `MaxAdvanceSlotsPerTick` | 1 / 4 | the budget, and where a fast playhead is treated as discontinuous |
| `DiagnosticsInterval` | 0 | silent |

† The five menu rows are the FIELD defaults, not asset values: `ReflexBotSettings.asset` predates
them and will only carry them once Unity next re-serializes it. Every other row is the asset.

**Three of those five are about being WATCHED rather than played**, which is a different question
from cost and the reason they do not reach a run. `MenuTargetDeadband` is the one worth the
arithmetic: `ReflexMath.ArrivalMagnitude` tapers as `(d − deadband) / (arriveRadius − deadband)`, and
`AvatarController` calls the avatar TRAVELLING — trail, squish, eyes, heading — at a fifth of walking
speed, so at an arrive radius of 1.2 the look switches on at `d = 0.52`. One cell of the menu grid is
0.74 across, so **every single-cell hop of the target played a full walk cycle over a step nobody
could see** — and the field never settles while hazards cross it. `(0.74 − D) < 0.2 × (1.2 − D)`
gives `D > 0.625`. A first attempt at 0.35 only halved the symptom.

**Three profiles resolve this table, and only one of them is a run.** `ToRuntime` takes a
`ReflexProfile` — `Game` (the table as written), `EditorPreview` (`EditorHorizonScale` applied) and
`MenuArena` (the two rows above, plus **`RingSlots` forced to 1**). Which one a session takes is read
off `LevelPlayerInfo.LaunchSource` by `ReflexBotDriver.ResolveProfile` and from nowhere else, so no
new state is plumbed through: a launch already says which screen it belongs to.

`RingSlots = 1` is not a tuning choice and deliberately has no field. The menu's hazards are inframe
objects, which hold exactly one keyframe per field, so they stand in the same place in every built
future frame — a future there carries no information at all. At one slot `ReflexLookahead.BuildTail`
finds its target already met by the head slot, which is rasterized from the LIVE frame, so **no
future frame is ever built and the ring allocates one grid instead of `RingSlots` of them**. The
`_key.IsFrozen` path already forced the same `target = 1`, so this is an exercised branch rather than
a new one. `GamePlayer.Tests`' `ReflexProfileTests` pins all three profiles, `Game` first.

**Two of these carry a dependency nothing in the code enforces.** `ComfortRadii` is set so comfort
lands on the field's saturation point, and `SamplingMarginRadii` so it resolves to half a cell
diagonal — so if `InfluenceRadius` or `Resolution` moves, both of these have to move with it.

---

## 4. Rules that stand, each with a mechanism behind it

Every one of these was found by watching a real level rather than by a red test, and every one was
silent: nothing logged, nothing on screen, the bot simply played badly in a way that looked like bad
tuning.

**A magnitude that means nothing must never drown out a fact that means everything.** That is the
shape most of the rules below share.

- **A lethal cell is never forgiven past zero** (`ReflexMath.Forgive`). Decay says a hit is FURTHER
  AWAY, never that it is less lethal — otherwise the horizon is decorative.
- **Damage minimisation is not a second mode.** Zero clearance is lethal, and the same comparison
  picks the least bad cell when every cell is bad.
- **The field is not flat inside a collider.** Depth is signed, so a big collider is not uniformly
  "as bad as anywhere else in it" — otherwise the bot lives in big ones.
- **There is no per-shape footprint cap.** One existed on top of the grid and was a correctness bug:
  it trimmed a screen-filling collider to its middle and left the rest reading as clear. The grid
  resolution is the only bound the rasterizer has.
- **The goal has a ceiling.** Above `ComfortRadii` a cell is not a better place to stand, only a
  different one. Without it the bot spends the level trying to migrate somewhere roomier, and
  oscillates on the boundary wherever the migration is blocked.
- **The camera edge is a constraint, not an attractor**, and its term keeps its sign — an edge
  weight that erased it meant the camera could not move the bot at all.
- **Reach is a ROUTE.** A cell is reachable when a path to it is, which is what `RouteClearanceGridJob`
  answers. The check is still one route per tick, so a pocket reachable only by going the wrong way
  first remains invisible.
- **A dash is a speed boost you can steer, not a lunge you commit to.** `AvatarController` takes
  `direction` every frame during a dash, so the bot keeps full control of where it is going and
  loses only the ability to stop. Hence the separate, near-zero dash steering response: zero makes
  it convulse on a field that disagrees with itself between two frames, the walking value spends
  about nine world units mid-turn at dash speed.
- **The heading is smoothed; the throttle is not.** The response time smooths a UNIT heading, and
  the fraction of full speed comes from the decision every tick. Smoothing them together made the
  smoothing double as a brake.
- **Anchors on the ring are exact.** The ring rolls by whole slots and a stride change invalidates
  it, which is what stops a window silently mixing two cadences.
- **A slot's cell base, its camera map and its decay slack are answers about THIS tick, so the whole
  table is rebuilt every tick** (`ReflexLookahead.RefreshSlotMaps`). All three move under a slot that
  did not: rolling changes which physical grid a logical slot names, the head camera it is mapped
  from moves every frame on any scroller, and a slot the ring rolled onto is nearer in time than it
  was. Written once per slot as the slot was built — which is what it used to do — the ring is only
  correct on the tick it filled, and the failure is invisible: the head slot comes off the live frame
  and stays exact, so the bot goes on dodging what is on screen while its future is noise. That is
  the most expensive bug this bot has had, and it is what §5's warning is about.

---

## 5. Verified negatives — do not re-open these without new evidence

> **Every number in this section and in §7 was measured against a MIS-INDEXED RING, and none of them
> stands until it is taken again.** `ReflexLookahead` wrote each slot's cell base, its affine map
> into the head camera and its decay slack once, as the slot was BUILT — and once the ring is full,
> the only slots it ever rewrites are the head and the tail. Every interior slot therefore kept the
> base, the map and the slack of the tick it was created on, while `_head` rotated one place per
> roll underneath it: the window read a rotating permutation of its own grids, through camera
> transforms belonging to an earlier second, and only came back into phase once every `RingSlots`
> rolls (about 1.5 s). Slot 0 was always right — it is re-rasterized from the LIVE frame every tick
> — so the bot saw the present exactly and the future as noise, which is the shape of a bot that
> dodges what is on screen and walks into what is not. Fixed in `ReflexLookahead.RefreshSlotMaps`,
> which rebuilds the whole table every tick; `GamePlayer.Tests`' `ReflexRingRollTests` is what fails
> if a slot ever keeps any of it again.
>
> **Read the three negatives below in that light** — each of them concludes that a change which
> should have improved the horizon did nothing, which is exactly what a scrambled horizon produces,
> and one of them says so in its own words ("nothing that responds like that is responding to the
> parameter"). They are OPEN QUESTIONS again, not settled ones.

- **A finer grid sees much more and prevents nothing. Refuted twice.** 32×18 → 64×36: cell size fell
  from 13.9 to ~7.0 avatar radii, ticks with negative clearance roughly halved on both levels, and a
  hundred safe cells appeared where the coarse grid found none — and the hit counts were 1→2 and
  3→3. **What kills this bot is not what it cannot see.** Treat resolution as settled.
- **`DecaySeconds` is at its measured optimum, and it responds non-monotonically.** 0.75 / 1.0 / 1.5
  over four cases gave 9 / ≥10 / 9 total hits, with volcano going 2, 4, 1 on one seed and 1, 3, 5 on
  another. Nothing that responds like that is responding to the parameter.
- **A shorter stride was measured and is worse**, on the same reasoning as the grid.
- **Multiplicative decay was rejected**: it lets distance-in-time read as a smaller danger, and the
  horizon's job is to say WHEN.
- **Scattering per triangle was rejected** in favour of the per-shape footprint with an atomic min.
- **Wall-clock milliseconds cannot judge a rasterizer change here.** A change that can only ever skip
  work tripled the per-tick MAXIMUM in an unfocused editor while the mean stayed flat — an unfocused
  Unity is throttled, so the max measures the OS scheduler. `RasterizeClearanceGridJob.Work` — cells
  entered, closest-point solves, one `Interlocked.Add` per shape — is the deterministic instrument
  that replaced it: a function of the level, the seed and the tick alone.
- **`SkipSettledCells` is worth keeping and is worth 11–20%.** On weathergirl@1234 it took the worst
  tick from 8656 to 7686 cell visits and 4909 to 3840 solves, for three compares. It is **not**
  bit-exact — `EncodeClearance` stores `clearance + InfluenceRadius`, so the decode is a float32
  round trip that can be a ULP off. Physically nothing; enough to send a chaotic run down a different
  trajectory.
- **The rasterizer is not what the milliseconds are.** A fifth of the work came off and the
  millisecond maximum moved by one. With Burst on the same job costs **0.6 ms against 22 ms** with
  the define off — so the 4 ms budget was never in danger in a shipped build, and was violated only
  in a configuration where nothing else in the game meets a frame budget either.
- **The bot's jobs stay behind `BH_USE_BURST` like every other job here.** Exempting them produced
  the right number and was the wrong shape: the define is a debugging switch, and a job that ignores
  it cannot be stepped into.

---

## 6. Known limits, accepted rather than overlooked

- **Camera shake in a lookahead slot is not the shake that will happen.** `FrameMath.GetShake` is
  the engine's one deliberately frame-dependent draw. Colliders are world-space and unaffected; only
  the edge term is, by at most the shake amplitude. **Do not "fix" this by disabling shake in the
  lookahead** — that would make the lookahead camera disagree with the live one on the frames where
  they coincide.
- **The OBB metric is very pessimistic OUTSIDE a sliced shape.** Expect more room given to sliced
  shapes than a human would give. `UseTriangleDistance` is the escape hatch and costs about four
  times the rasterization.
- **A slot is several frames.** A small, fast bullet can cross a cell between two samples, so the
  field can report room the bot does not have.
- **The bot knows future colliders, not patterns.** A beam drawn with a Null `ColliderId` that turns
  solid later is dodged only once the collider exists — correctly, since that is when it becomes
  dangerous.
- **`InfluenceRadius` is a world-unit constant**, and it is the tunable most likely to be wrong: a
  level zooming the camera from 20 units wide to 4 changes what "8 units of clearance" means by 5×.
  Expressing it as a fraction of the camera height is the obvious next change.
- **The conservatisms add up.** The sampling margin removes half a cell diagonal and the erosion
  removes a cell, and neither knows about the other. In a corridor narrower than their sum the bot
  goes blind.
- **`NativeQuickIntervalTree.Query` is assumed not to mutate the tree.** Two builders over one
  `LevelState` is only sound if it does not. Nothing has misbehaved, but this was reasoned about
  rather than read — if bot playback ever produces frames the live simulation disagrees with, that
  is the first place to look.

---

## 7. Where it stands

> **These numbers pre-date the ring fix in §5 and are a BASELINE to beat, not a current result.**
> They were produced by a bot whose window past slot 0 was a rotating permutation of its own grids.
> The whole table has to be re-run before anything is concluded from a comparison against it, and
> the verdict split below has to be re-read too: `NOWHERE TO GO` and `IT KNEW` are both read off the
> collapsed field, which is the thing that was wrong.

`BotCorpusTests`, shipped settings, Burst off:

| level | seed 1234 | seed 8675309 |
|---|---:|---:|
| smoke | **PASS** | — |
| volcano | 2 | 1 |
| weathergirl | 3 | 3 |

The two levels fail on different verdicts, and the distinction is what the traces are read for:

- **`NOWHERE TO GO`** (weathergirl) — the best REACHABLE cell was itself lethal. A complaint about
  knowing too late.
- **`IT KNEW`** (volcano) — the bot's own cell was already lethal and the escape was too slow. A
  longer window does not help this and can hurt it.

**A longer effective horizon buys one and sells the other**, measured: at `DecaySeconds` 1.5
weathergirl improved at both seeds and volcano collapsed at one, its escape dashes going 19 → 38 and
its time in danger 6.1% → 8.2%. The additive slack conflates "far in time" with "less dangerous" by
construction, and that is the deeper thing to fix if this keeps recurring.

**The next honest step is more seeds, not another parameter** — see the noise floor in
[README.md](README.md) §5.

---

## 8. Debug overlays

Settings → Game Editor → Player → **Show What The Bot Sees**. A master switch that is OFF with three
parts that are ON: opening the master is meant to show the whole picture at once, and the parts exist
to take pieces of it away again.

`ReflexDebugOverlayService` **computes nothing** — every number is read back off the lookahead the
decision came from, so what is on screen and what the bot acted on cannot disagree. It draws the
reflex bot only, and nothing at all while another kind plays. Band `ValueRules.MinLayerBotDebug`
(1450), above every layer level content can reach.

`ReflexBotSettings.DiagnosticsInterval` (0 = silent) prints one throttled line carrying the four
things that separate the failure modes: where the cost went (build / rasterize / decide), how full
the horizon actually is, how safe it thinks it is and how long until impact, and how much of its dash
it is spending and why.
