# Reflex Bot v1

Reads the level a fixed span of real time ahead, every frame, and walks towards whatever room it can
find. It knows nothing about the level before it starts and nothing about it afterwards.

Read [README.md](README.md) first for what is true of every bot - the contract, the substitution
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
grids is a few hundred kilobytes. One scratch frame state is unavoidable - a Build has to write
somewhere - and K is not.

1. **Build** one future frame into the scratch state (`MaxBuildsPerTick` **1**), then
2. **Rasterize** (`RasterizeClearanceGridJob`) every collider into a clearance grid: each cell holds
   the distance to the nearest hazard, floored at `-InfluenceRadius`, written with an atomic MIN.
3. **Collapse** (`CollapseClearanceWindowJob`) the ring into one grid: the worst case across
   everything the window can see, each slot forgiven by its own distance in time.
4. **Route** (`RouteClearanceGridJob`) an octile Dijkstra out from the avatar's cell, so reach is a
   route rather than a bearing - a cell behind a wall is not reachable just because it is near.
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
rebuilds, and the ring refills at `MaxBuildsPerTick` per tick - so a scrub costs no frame time, at
the price of playing worse for a moment afterwards. Once a session has switched the bot on, the ring
and the scratch live until the driver is disposed.

---

## 3. The shipped configuration

`Assets/Settings/Game/ReflexBotSettings.asset`. **Several features are shipped OFF** - that is the
measured configuration, not an oversight, and the entries below say so where it applies.

| Group | Value | What it is |
|---|---:|---|
| `HorizonSeconds` | 1.5 | how far ahead the window reaches, in real seconds |
| `RingSlots` | 30 | future frames held; with the horizon, this sets the stride |
| `EditorHorizonScale` | 0.5 | the editor keeps half the ring - it scrubs constantly, so most of a full one is rebuild that is thrown away |
| `MenuHorizonSeconds` | 0.35 † | the menu arena's horizon. With no future to read it sizes the reach and nothing else |
| `MenuResolution` | 24 × 14 † | the menu arena's grid. Rasterizing the live frame is its whole per-tick cost |
| `MenuTargetDeadband` | 1 † | must clear a whole grid cell - see below |
| `MenuDashSteeringResponse` | 0.12 † | a near-zero response reads as the avatar spinning mid-dash |
| `MenuWanderWeight` | **0** † | the idle drift is what a watched avatar spends most of its life doing |
| `Resolution` | 32 × 18 | the grid. Bounds the rasterizer quadratically |
| `InfluenceRadius` | 8 | past this a collider is not a consideration, and it is the floor the field saturates at |
| `UseTriangleDistance` | off | the OBB distance is a proven lower bound, so it errs towards caution |
| `DecaySeconds` | 0.75 | how fast a future slot is forgiven |
| `EdgeWeight` | 0.6 | how much the camera border counts as an obstacle. Not 1: the edge costs mobility, a bullet costs a life |
| `ComfortRadii` | 9 | clearance that counts as "enough", in avatar radii - 3.6 world units, the field's saturation point |
| `SamplingMarginRadii` | **1** | caps how far the avatar is inflated when a cell centre is read, in avatar radii. **Was 12, which is above every half-diagonal any corpus camera produces, so the whole margin applied and the bot rasterized itself at up to 13x its real size** - volcano's camera is 252 units wide, giving cells of 7.9 units against a hitbox radius of 0.3, so a lone small object painted a lethal disc some 4 units across and a screen of small objects painted the field solid red. The re-measurement `ReflexMath` had been owing since the ring was fixed was made on 2026-09-17 and confirmed it - §7. At 1 the cap is under every half-diagonal, so inflation is `2r` **whatever the resolution is**, which is what makes this knob and `Resolution` independent. The cost is that the field's own sampling error is no longer absorbed anywhere; pricing it as a term rather than as a radius is the real fix |
| `ProbeDirections` | **0** | the exact narrowphase pass is OFF |
| `AlarmRadius` | 1 | the "something is coming" check asks the avatar's cell and the eight around it |
| `MinReachCells` / `MinHoldCells` | 1.5 / **1** | floors under the candidate filter and the hysteresis radius, in CELLS. **The hold floor is the one that was doing damage at 0**: `AtLeastCells` returns the radius untouched there, so `HoldRadius` was 1.5 WORLD UNITS against a cell of 2.78-5.56 - the bonus reached the cell holding the previous target and no neighbour, which is the single-cell bonus this job's own comments reject twice. The reach floor never binds at the shipped horizon (1.5 cell diagonals is 5.9-11.8 units against a walk radius of 15) and is kept as a guard rather than as a live number |
| `ErodeCells` | 1 | a candidate is only comfortable if its neighbourhood is |
| `SwitchMargin` | 0.1 | how much better a challenger must be before the target changes |
| `HoldRadius` / `ArriveRadius` | 1.5 / 1.2 | hysteresis, and where it slows down instead of overshooting |
| `DashGainThreshold` | 0.5 | clearance a dash must buy to be worth spending |
| `DashUrgency` | 0.75 | fraction of the time left it will spend walking before it dashes instead. **0.6 was tried and refuted** - see the refuted list |
| `DashLanding` | on | a dash must land somewhere the collapsed window calls safe |
| `RecoverySeconds` | 1 | after a hit the dash is spent freely - a second collision inside `AvatarRules.DamageTimeout` costs no life, so crossing a hazard to get clear is free. It was also sized as the walk-back: the knockback throws the avatar `KnockoutSpeed` x `DamageTime` world units, and the second was what covering that at `MoveSpeed` cost when this value was set - those constants have moved since, so re-derive it before retuning |
| `SteeringResponse` / `DashSteeringResponse` | 0.04 / **0.03** | how long the heading takes to turn, walking and mid-dash. The dash value **was 0.01**, which is not "near zero" but zero: `SmoothingAlpha` is `1 - exp(-dt / response)`, so at 60 fps that is an alpha of **0.81 per frame** - a pass-through, not a limit. It measured worse as well as looking worse (at 0.02 maze's longest unbroken lethal run was 651 ticks against 180 at 0.03) |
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
`AvatarController` calls the avatar TRAVELLING - trail, squish, eyes, heading - at a fifth of walking
speed, so at an arrive radius of 1.2 the look switches on at `d = 0.52`. One cell of the menu grid is
0.74 across, so **every single-cell hop of the target played a full walk cycle over a step nobody
could see** - and the field never settles while hazards cross it. `(0.74 − D) < 0.2 × (1.2 − D)`
gives `D > 0.625`. A first attempt at 0.35 only halved the symptom.

**Three profiles resolve this table, and only one of them is a run.** `ToRuntime` takes a
`ReflexProfile` - `Game` (the table as written), `EditorPreview` (`EditorHorizonScale` applied) and
`MenuArena` (the two rows above, plus **`RingSlots` forced to 1**). Which one a session takes is read
off `LevelPlayerInfo.LaunchSource` by `ReflexBotDriver.ProfileFor` and from nowhere else, so no
new state is plumbed through: a launch already says which screen it belongs to.

**THE PROFILE IS RE-ASKED EVERY TICK, AND FOR A WHILE IT WAS NOT.** `BotService` keeps one driver
per kind for the whole session, and `EnsureLookahead` resolved the profile once - on the tick it
built its ring - so whichever screen asked for a reflex bot FIRST decided how every later one
played. `UserSettings.Interface.MenuBackground` defaults to `Bot`, so the ordinary session is menu
then level, and **every run inherited `MenuArena`**: a 24×14 grid, `RingSlots` 1, a menu deadband of
a whole world unit, and no lookahead at all on the one screen whose whole design is that it has one.

Nothing said so, and that is what made it expensive. A one-slot ring fills on the tick it is asked
for, so `IsHorizonFull` read true on 100% of ticks and every diagnostic looked healthy; the bot
simply played badly. Measured, seed 1234, five corpus levels: **maze 87, party 17, quaternions 3,
volcano 17, weathergirl 10** - with the trace reporting `horizon 1 slots, warm True` and
`grid 24x14` on all five. `Invalidate` could not be the hook (it fires on a level starting, whether
or not the screen changed, and deliberately keeps the buffers), so the question is asked where the
answer is used and the ring is rebuilt only on the ticks the answer moved. `Services.Root.Tests`'
`ReflexProfileResolutionTests` pins the mapping; `BotCorpusTests` asserts the live profile of every
reflex case.

`RingSlots = 1` is not a tuning choice and deliberately has no field. The menu's hazards are inframe
objects, which hold exactly one keyframe per field, so they stand in the same place in every built
future frame - a future there carries no information at all. At one slot `ReflexLookahead.BuildTail`
finds its target already met by the head slot, which is rasterized from the LIVE frame, so **no
future frame is ever built and the ring allocates one grid instead of `RingSlots` of them**. The
`_key.IsFrozen` path already forced the same `target = 1`, so this is an exercised branch rather than
a new one. `GamePlayer.Tests`' `ReflexProfileTests` pins all three profiles, `Game` first.

**One of these carries a dependency nothing in the code enforces**, and it is now only one.
`ComfortRadii` is set so comfort lands on the field's saturation point, so it has to move when
`InfluenceRadius` or the avatar's radius does. `SamplingMarginRadii` used to be the second, aimed at
half a cell diagonal - **that pairing is what made it a 12, and it is deliberately broken now**: at 1
the cap decides instead of the grid, the inflation is `2r` at any resolution, and `Resolution` is
free to move without it. Measured 2026-09-17, §7.

---

## 4. Rules that stand, each with a mechanism behind it

Every one of these was found by watching a real level rather than by a red test, and every one was
silent: nothing logged, nothing on screen, the bot simply played badly in a way that looked like bad
tuning.

**A magnitude that means nothing must never drown out a fact that means everything.** That is the
shape most of the rules below share.

- **A lethal cell is never forgiven past zero** (`ReflexMath.Forgive`). Decay says a hit is FURTHER
  AWAY, never that it is less lethal - otherwise the horizon is decorative.
- **Damage minimisation is not a second mode.** Zero clearance is lethal, and the same comparison
  picks the least bad cell when every cell is bad.
- **The field is not flat inside a collider.** Depth is signed, so a big collider is not uniformly
  "as bad as anywhere else in it" - otherwise the bot lives in big ones.
- **There is no per-shape footprint cap.** One existed on top of the grid and was a correctness bug:
  it trimmed a screen-filling collider to its middle and left the rest reading as clear. The grid
  resolution is the only bound the rasterizer has.
- **The goal has a ceiling.** Above `ComfortRadii` a cell is not a better place to stand, only a
  different one. Without it the bot spends the level trying to migrate somewhere roomier, and
  oscillates on the boundary wherever the migration is blocked.
- **The camera edge is a constraint, not an attractor**, and its term keeps its sign - an edge
  weight that erased it meant the camera could not move the bot at all.
- **Reach is a ROUTE.** A cell is reachable when a path to it is, which is what `RouteClearanceGridJob`
  answers. The check is still one route per tick, so a pocket reachable only by going the wrong way
  first remains invisible.
- **A dash is a speed boost you can steer, not a lunge you commit to.** `AvatarController` takes
  `direction` every frame during a dash, so the bot keeps full control of where it is going and
  loses only the ability to stop. Hence the separate, near-zero dash steering response: zero makes
  it convulse on a field that disagrees with itself between two frames, the walking value spends
  about nine world units mid-turn at dash speed.
- **A dash the bot is not going anywhere with is not pressed at all.** The bot steers in DIRECTION
  mode (`AvatarInput.FromDirection`), and the engine refuses a dash carrying no direction outright -
  see `DocsPublic/en/docs/1_game/6_avatar.md`, "The dash". So a press riding an empty vector does not fail, it
  *vanishes*, after the diagnostics have already counted it. `ReflexDecision`'s constructor is where
  that cannot happen: `DashPressed` is false, and `DashReason` `None`, whenever `Direction` is zero,
  whatever the job or `Deflect` asked for. Inventing a bearing so the press survives was rejected -
  it fires a dash down a heading the `DashLanding` pass never saw, and a refused dash costs nothing.
- **Dash length is not the bot's problem.** `AvatarMovement.ResolveDashFraction` (floored at
  `AvatarRules.MinDashFraction`) sizes CURSOR dashes only; a direction dash is always the full reach (`DashSpeed * DashTime`), so the bot has no minimum-distance question to
  answer. `dashForTime`'s own `DashTravel * 0.5` floor is a bot policy
  about what a dash must be worth, not the engine's threshold.
- **A deadband is an animation decision, and it may only be paid for out of safety the bot has.**
  Holding still inside the deadband is what keeps a sub-cell hop from playing a whole walk cycle, and
  it costs the dodge exactly the fraction of a second it needed the moment something is due. So the
  deadband applies only while `settledGround` - nothing arriving at the avatar's cell or the ring
  around it inside the horizon. In a run this changes nothing measurable (the deadband is 0.05 world
  units); in the arena, which ships 1.0 against a reach of one cell and no future to read, it is the
  difference between dodging and posing. A corpus run under that profile stood perfectly still on
  24-88% of its ticks.
- **The heading is smoothed; the throttle is not.** The response time smooths a UNIT heading, and
  the fraction of full speed comes from the decision every tick. Smoothing them together made the
  smoothing double as a brake.
- **Anchors on the ring are exact.** The ring rolls by whole slots and a stride change invalidates
  it, which is what stops a window silently mixing two cadences.
- **A slot's cell base, its camera map and its decay slack are answers about THIS tick, so the whole
  table is rebuilt every tick** (`ReflexLookahead.RefreshSlotMaps`). All three move under a slot that
  did not: rolling changes which physical grid a logical slot names, the head camera it is mapped
  from moves every frame on any scroller, and a slot the ring rolled onto is nearer in time than it
  was. Written once per slot as the slot was built - which is what it used to do - the ring is only
  correct on the tick it filled, and the failure is invisible: the head slot comes off the live frame
  and stays exact, so the bot goes on dodging what is on screen while its future is noise. That is
  the most expensive bug this bot has had, and it is what §5's warning is about.

---

## 5. Verified negatives - do not re-open these without new evidence

> **Every number in this section and in §7 was measured against a MIS-INDEXED RING, and none of them
> stands until it is taken again.** `ReflexLookahead` wrote each slot's cell base, its affine map
> into the head camera and its decay slack once, as the slot was BUILT - and once the ring is full,
> the only slots it ever rewrites are the head and the tail. Every interior slot therefore kept the
> base, the map and the slack of the tick it was created on, while `_head` rotated one place per
> roll underneath it: the window read a rotating permutation of its own grids, through camera
> transforms belonging to an earlier second, and only came back into phase once every `RingSlots`
> rolls (about 1.5 s). Slot 0 was always right - it is re-rasterized from the LIVE frame every tick
> - so the bot saw the present exactly and the future as noise, which is the shape of a bot that
> dodges what is on screen and walks into what is not. Fixed in `ReflexLookahead.RefreshSlotMaps`,
> which rebuilds the whole table every tick; `GamePlayer.Tests`' `ReflexRingRollTests` is what fails
> if a slot ever keeps any of it again.
>
> **Read the three negatives below in that light** - each of them concludes that a change which
> should have improved the horizon did nothing, which is exactly what a scrambled horizon produces,
> and one of them says so in its own words ("nothing that responds like that is responding to the
> parameter"). They are OPEN QUESTIONS again, not settled ones.

- **A finer grid sees much more and prevents nothing. Refuted twice.** 32×18 → 64×36: cell size fell
  from 13.9 to ~7.0 avatar radii, ticks with negative clearance roughly halved on both levels, and a
  hundred safe cells appeared where the coarse grid found none - and the hit counts were 1→2 and
  3→3. **What kills this bot is not what it cannot see.** Treat resolution as settled.
- **`DecaySeconds` is at its measured optimum, and it responds non-monotonically.** 0.75 / 1.0 / 1.5
  over four cases gave 9 / ≥10 / 9 total hits, with volcano going 2, 4, 1 on one seed and 1, 3, 5 on
  another. Nothing that responds like that is responding to the parameter.
- **A shorter stride was measured and is worse**, on the same reasoning as the grid.
- **Multiplicative decay was rejected**: it lets distance-in-time read as a smaller danger, and the
  horizon's job is to say WHEN.
- **Scattering per triangle was rejected** in favour of the per-shape footprint with an atomic min.
- **Wall-clock milliseconds cannot judge a rasterizer change here.** A change that can only ever skip
  work tripled the per-tick MAXIMUM in an unfocused editor while the mean stayed flat - an unfocused
  Unity is throttled, so the max measures the OS scheduler. `RasterizeClearanceGridJob.Work` - cells
  entered, closest-point solves, one `Interlocked.Add` per shape - is the deterministic instrument
  that replaced it: a function of the level, the seed and the tick alone.
- **`SkipSettledCells` is worth keeping and is worth 11-20%.** On weathergirl@1234 it took the worst
  tick from 8656 to 7686 cell visits and 4909 to 3840 solves, for three compares. It is **not**
  bit-exact - `EncodeClearance` stores `clearance + InfluenceRadius`, so the decode is a float32
  round trip that can be a ULP off. Physically nothing; enough to send a chaotic run down a different
  trajectory.
- **The rasterizer is not what the milliseconds are.** A fifth of the work came off and the
  millisecond maximum moved by one. With Burst on the same job costs **0.6 ms against 22 ms** with
  the define off - so the 4 ms budget was never in danger in a shipped build, and was violated only
  in a configuration where nothing else in the game meets a frame budget either.
- **The bot's jobs stay behind `BH_USE_BURST` like every other job here.** Exempting them produced
  the right number and was the wrong shape: the define is a debugging switch, and a job that ignores
  it cannot be stepped into.

---

## 6. Known limits, accepted rather than overlooked

- **Camera shake in a lookahead slot is not the shake that will happen.** `FrameMath.GetShake` is
  the engine's one deliberately frame-dependent draw. Colliders are world-space and unaffected; only
  the edge term is, by at most the shake amplitude. **Do not "fix" this by disabling shake in the
  lookahead** - that would make the lookahead camera disagree with the live one on the frames where
  they coincide.
- **The OBB metric is very pessimistic OUTSIDE a sliced shape.** Expect more room given to sliced
  shapes than a human would give. `UseTriangleDistance` is the escape hatch and costs about four
  times the rasterization.
- **A slot is several frames.** A small, fast bullet can cross a cell between two samples, so the
  field can report room the bot does not have.
- **The bot knows future colliders, not patterns.** A beam drawn with a Null `ColliderId` that turns
  solid later is dodged only once the collider exists - correctly, since that is when it becomes
  dangerous.
- **`InfluenceRadius` is a world-unit constant**, and it is the tunable most likely to be wrong: a
  level zooming the camera from 20 units wide to 4 changes what "8 units of clearance" means by 5×.
  Expressing it as a fraction of the camera height is the obvious next change.
- **The conservatisms add up.** The sampling margin removes half a cell diagonal and the erosion
  removes a cell, and neither knows about the other. In a corridor narrower than their sum the bot
  goes blind.
- **`NativeQuickIntervalTree.Query` is assumed not to mutate the tree.** Two builders over one
  `LevelState` is only sound if it does not. Nothing has misbehaved, but this was reasoned about
  rather than read - if bot playback ever produces frames the live simulation disagrees with, that
  is the first place to look.

---

## 7. Where it stands

`BotCorpusTests`, shipped settings, Burst off, on the five-level corpus.

**THE CURRENT NUMBERS ARE THE THREE-SEED RUN OF 2026-09-17**, the first one under the avatar
constants of that day (`CollisionScale` 0.3, `DashInvulnerabilityTime` 0.3, `KnockoutSpeed` 50 - see
[README.md](README.md) §5). 45 cases, 2 h 41 min, 9 passed.

| level | Reflex, 3 seeds | clean | ReflexNoPredict, 3 seeds | seed 1234 before |
|---|---:|---|---:|---:|
| maze | 10 / 12 / 10 | none | 34 / 37 / 49 | 54 |
| party | 4 / 5 / 4 | none | 12 / 13 / 8 | 14 |
| quaternions | 0 / 0 / 0 | **all three** | 3 / 3 / 4 | 3 |
| volcano | 0 / 2 / 3 | seed 1234 | 20 / 31 / 18 | 27 |
| weathergirl | 4 / 2 / 3 | none | 7 / 4 / 5 | 12 |
| **total** | **59** over 15 cases | **4 / 15** | **248** over 15 cases | 110 |

Seed order is `1234 / 8675309 / 20260826`. At seed 1234 alone that is Reflex **18** against the
**30** in the table below and ReflexNoPredict **76** against **110** - a drop far outside the ±7
floor, repeated on all three seeds, and **none of it is tuning**: the avatar's hitbox lost 44% of its
area and its i-frames now cover the whole dash cooldown. The pre-change table is kept below because
every tunable in this file was chosen against it.

**The verdict census is what the run is actually read for**, and it did not move: of eleven Reflex
failures, six report `NOWHERE TO GO` and five `IT KNEW`. `_dashUrgency` 0.75 -> 0.6 was aimed at the
second and is **refuted** - see the refuted list.

### The margin was rasterizing the avatar at up to 13x its size, and that is now measured

Found by watching the editor's clearance overlay: a small object claimed a large area, and a screen
of small objects turned the whole field red. The arithmetic agrees - `SamplingMargin` is half a cell
diagonal capped at `SamplingMarginRadii * r`, the cap shipped at `12r = 3.6` units, and no corpus
camera produces a half-diagonal under that, so the cap never bound. On volcano (camera 252 units
wide, cells 7.9) the bot rasterized itself at radius `0.3 + 3.6 = 3.9` against a real hitbox of 0.3.

Measured at seed 1234 on volcano and weathergirl, six cases per configuration, `Warm` carried along
as a control and **identical to the digit in all four runs**:

| | `margin` 12, 32x18 | `margin` **1**, 48x27 | `margin` **1**, 32x18 |
|---|---|---|---|
| Reflex, hits | 0 + 4 = **4** | 3 + 1 = **4** | **1 + 1 = 2** |
| in danger, % of ticks | 4.6 / 3.9 | 2.7 / 1.1 | 2.7 / 1.2 |
| longest lethal run, ticks | 128 / 154 | 122 / 86 | 124 / 86 |
| escape dashes | 61 / 41 | 23 / 11 | 32 / 16 |
| `raster max`, ms | - | 17.7 / 45.9 | **9.7 / 21.6** |

**The grid buys nothing here and costs twice as much.** One radius is under every half-diagonal, so
inflation is `2r` at any resolution - 48x27 measured WORSE on hits (4 against 2) while doubling the
raster. That is the whole reason the two knobs are independent now.

**The arena is the opposite case, and it is why `MenuResolution` stayed at 24x14.** With one ring
slot there is no future at all, and a coarse cell was serving as its stand-in: on volcano finer cells
help monotonically (24x14 -> 16 hits, 36x21 -> 6, 40x24 -> 5) while on weathergirl they hurt just as
monotonically (4 -> 5 -> 9, `clearance min` -0.22 -> -4.29). A bot with no lookahead threads a gap
that a precise field calls open and an imprecise one does not, and then the gap closes. Totals over
the two levels: 20 / 11 / 14 against 27 before the margin fix. **No optimum is claimed** - the trends
point opposite ways, it is two levels at one seed, and the arena is a menu background where the
frame budget outranks the hit count (`raster max` 7.0 at 24x14 against 16.4 and 24.4).

**THE CORPUS WAS RE-IMPORTED ON 2026-09-12, AND THE TWO SIDES OF THAT ARE NOT COMPARABLE.** Every
level was brought in again from its source, which normalised the copy spans an older materializer had
left one frame late and moved each level's object census by about a tenth -
`Docs/Issues/PREFAB_VIRTUALIZATION_HISTORY.md` carries that measurement. The `before` columns are
kept because they are the only record of what the tuning in this file was done against, NOT because a
difference between the two says anything about the bot. The old level files were overwritten, so
nothing can re-measure them.

| level | Reflex | before | ReflexNoPredict | before |
|---|---:|---:|---:|---:|
| maze | 20 | 12 | 54 | 75 |
| party | 2 | 2 | 14 | 13 |
| quaternions | 1 | **PASS** | 3 | 3 |
| volcano | 4 | 1 | 27 | 31 |
| weathergirl | 3 | 1 | 12 | 11 |
| **total** | **30** | **16** | **110** | **133** |

Against the old 16, a later round that gated the hysteresis bonus measured 22 and was reverted; see
the refuted list.

**The two columns moved in opposite directions**, which is the one observation here worth keeping:
Reflex got worse on four levels of five and lost the clean one, while ReflexNoPredict got better
overall. Read [README.md](README.md) §5 on the noise floor before making anything of it - one seed
over five levels is exactly the sample size that section warns against, and maze alone is eight of
the Reflex column's fourteen. If it is worth chasing, the question is whether the lookahead's future
frames changed shape when the copy spans moved, and the cheap form of that question is a verdict
census against the old traces rather than another corpus run.

The `ReflexNoPredict` column was already older than the rest of the table before the re-import, and
is kept for the ORDER of magnitude it shows rather than for its digits.

**Excluding maze the reflex bot takes ten hits over four levels**, none of them clean. maze is a
named wall (below) and drowns the rest.

**THE PROFILE BUG IS THE HEADLINE, AND IT DWARFS EVERY TUNABLE IN THIS FILE.** The same corpus, on
the same build, with the driver resolving `MenuArena` for a RUN because the menu had asked first:
**134 hits**. Fixing which profile a run resolves took it to **18** on the first measurement. Every
number below that is tuning; that one was a defect. See §3.

**maze is the level nobody claims.** It is a lattice of thin corridors built for abstract reasoning
about where a route has to be a second from now, which is the one thing a reactive bot has no
representation for. It is in the corpus as a NAMED WALL rather than as a target, and two thirds
of the total above is it. Excluding it the reflex bot takes ten hits over four levels.

**The verdict split is what the traces are read for:**

- **`IT KNEW`** - the bot's own cell was already lethal and the escape was too slow. Four levels of
  five report this now. A steering or dash-urgency question, not a perception one.
- **`NOWHERE TO GO`** (weathergirl) - even the best REACHABLE cell was lethal. A complaint about
  knowing too late.

**A longer effective horizon buys one and sells the other**, measured: at `DecaySeconds` 1.5
weathergirl improved at both seeds and volcano collapsed at one, its escape dashes going 19 → 38 and
its time in danger 6.1% → 8.2%. The additive slack conflates "far in time" with "less dangerous" by
construction, and that is the deeper thing to fix if this keeps recurring.

**THE SINGLE-SEED NOISE IS ±7 ON THE TOTAL, and that bounds what this table can settle.** Two of the
configurations measured in one session differed on two levels by nothing at all and on a third by
five, under changes that touch neither. Treat a move under three hits on one level as unmeasured,
and read [README.md](README.md) §5 before concluding anything from a count that moved. **The next
honest step is more seeds, not another parameter.**

### What was tried in the same session and refuted

Each of these was reasoned, implemented, measured on the corpus, and reverted. They are here so the
reasoning is not re-run.

- **`DashUrgency` 0.75 → 0.6, i.e. dashing for TIME earlier.** The reasoning was sound and remains
  true: with `DashInvulnerabilityTime` now equal to `DashCooldown` there is no longer a window in
  which a spent dash leaves the avatar touchable before the next one returns, so `PickReflexTargetJob`
  deleted the guard built on that gap, and an early time dash no longer starves the escape. The
  mechanism answered exactly as named - time dashes rose on every level that dashes at all (maze 54 →
  61, party 68 → 84, volcano 52 → 62, weathergirl 73 → 83) while escape dashes stayed put. **What it
  bought was a hang.** Over two seeds the corpus went 39 → 43, and all of it sat in one case:
  `maze@8675309` went 12 → 17 hits with its longest unbroken lethal run at **809 ticks against 133**
  and its time in danger 3.9% → 8.3%, while spending 40 MORE dashes to get there. A long run is being
  stuck, not being unlucky - the earlier commitment walks the bot into places the escape cannot then
  undo. The `IT KNEW` verdict it was aimed at did not move either.
- **Widening the clearance encoding past one influence radius.** Inside a collider thicker than 2R
  every cell encodes to the same floor, ties on clearance AND on FirstHit, and `IsBetter` falls
  through to the distance tie-break - which picks the cell the bot is already standing in. Giving
  the field four radii of depth (with the horizon floored back so it was bit-identical) made it
  WORSE: maze's longest unbroken lethal run went 180 → 778 ticks and its lethal ticks doubled. The
  leak is that `IsBetter` compares a SCORE, and the score comes from `Eroded()`, a minimum over the
  neighbourhood - so a safe cell beside a thick collider scored far below zero and the "either is
  lethal" rung began firing between two safe cells. Recorded in `ReflexMath.EncodeClearance`.
- **Requiring a dash to BUY clearance when its own ground is lethal.** Flat (always) cost maze
  15 → 22 hits; conditional on `bestAnywhere > 0` cost maze 15 → 20 AND took the collider time the
  wrong way, 180 → 329 ticks. In a tight section the way out is THROUGH and the i-frames are what
  make it survivable. Recorded in `PickReflexTargetJob`.
- **Gating the hysteresis bonus on the cell being worth holding.** `hold` is the one comfort in
  this job that is NOT gated on anything, while the wander and the camera bias both are - and the
  arithmetic says it should be: `Forgive` puts a lethal cell at exactly zero, `IsBetter`'s first
  rung reads `scoreA <= 0` to decide whether to order by WHEN a cell dies, and `hold` (0.1 on the
  incumbent's cell, ~0.03 on its orthogonal neighbours) lifts both sides above zero, so between two
  doomed cells the rung is skipped and the incumbent beats a neighbour that lasts longer. That is
  the same defect a survival-time term was retired for, shipped since the beginning. Gating it
  measured 16 -> 22, maze 12 -> 15, with the collider time unchanged: the target flicker the
  hysteresis suppresses costs more than the rung buys. Recorded in `PickReflexTargetJob`.
- **A survival-time field.** `S[c] = min(Own[c], step + max over neighbours S[n])`, relaxed over the
  grid - how long the bot lasts if it LEAVES from a cell, as against `FirstHit`, which says when the
  cell dies if it STANDS there. The gap between those two is what "the escape was too slow" means,
  so this was the best-motivated idea of the session. Measured in three forms and refuted in all
  three: as a rung in `IsBetter` it never fired (that function compares the SCORE, which carries the
  continuous wander and camera terms, so two cells never tie); as a score term gated on the comfort
  ceiling it moved 24 → 25 with four levels bit-identical; ungated it stayed at 25. Worse, it BROKE
  the lethality rung - `Forgive` puts a lethal cell at exactly 0 and any positive term lifts it
  above, so `IsBetter` stopped comparing `FirstHit` for every cell whose hit was not immediate.
  The reason it had nothing to say: in open space survival saturates at the horizon for nearly every
  cell, so the plateau it was meant to break is a plateau in it too. Recorded in `ReflexMath.IsBetter`.
- **Gating the arrival taper on settled ground.** Every other comfort in `PickReflexTargetJob` is
  gated on nothing arriving - the deadband, the reach dash, the stroll - and the taper was not,
  though it is the same kind of thing. And it is paid for at the worst moment: when everything in
  reach is lethal, `IsBetter` runs out of separating power and falls through to the distance
  tie-break, which elects the cell the bot is ALREADY IN, so `travel` becomes the distance to its own
  cell centre and the taper's 1.2 radius covers much of it - the bot crawling into the middle of a
  cell that is about to kill it. Collapsing the radius while `!settledGround` did exactly what it
  promised to the numbers that describe MOVEMENT - distance travelled rose - and it made the bot
  worse: 25 -> 28, and maze's longest unbroken lethal run went 221 -> 324 ticks, which was the
  stated falsification. It overshoots and comes back. The luxury was buying something after all.
- **Making `RouteStep` actually do something.** It was a NO-OP and had always been one: it walks
  back down the route until `RouteDistance <= lookahead`, and it was handed `WalkRadius` - the same
  number the candidate filter had just used to admit the cell, so the very first test passed and it
  returned the destination unchanged. Two mechanisms were dead behind it: steering along the route
  rather than at the destination (which its own header requires), and `RefineTarget`'s sub-cell
  point, which never reached the emitted vector at all. Handing it one cell diagonal instead - a
  real step - turned both on, and the bot played WORSE: 24 → 30 with two other fixes in the same
  run, and 30 → 25 when this one alone was reverted, volcano 5 → 3. **The finding stands and the fix
  does not**: the mechanism has never run in this bot's life, and switching it on is switching on
  untested behaviour rather than repairing tested behaviour.

### What stands

- **The profile is re-resolved every tick** (§3). The one defect, and the one large number.
- **The route asks WHEN a cell closes, not WHETHER it ever does**, and that was a defect rather than
  a tuning choice. `ReflexMath.Forgive` caps a lethal cell at exactly zero - deliberately, since the
  magnitude of a future hit means nothing and only its date does - and `RouteClearanceGridJob` used
  to block on `Collapsed[index] <= 0f`. The ceiling of the forgiveness and the threshold of the
  route were THE SAME NUMBER: at `DecaySeconds` 0.75 over a 1.5 s horizon the slack a far slot is
  forgiven is 6.84 of 8, so a cell whose only problem is a hit 1.45 seconds away collapses to
  exactly 0.0, and `0.0 <= 0.0` is true. **A cell that closed in a second and a half walled a route
  off exactly as hard as one the avatar was standing inside.** The horizon was erased from every
  path decision by arithmetic.
  It is asked as a date now - `FirstHit * SecondsPerSlot <= arrival + one slot`, where the arrival
  comes from the `Distance` the wave already carries. Only the "closes" direction is modelled, which
  is what keeps the heap correct; the opposite ("lethal now, open by the time I arrive") needs
  waiting as a move and is deliberately refused. Measured: 27 -> 24 overall, **12 -> 7 excluding
  maze**, quaternions clean, and party's verdict moved from `IT KNEW` to `THOUGHT IT WAS SAFE` -
  which is the point. The bot stopped failing to escape and started failing to be right, and those
  two want different fixes.
  It also explains three things the docs had recorded as mysteries: why a finer grid sees much more
  and prevents nothing (the route threw the extra sight away), why `DecaySeconds` answers
  non-monotonically (the slack only ever moved the positive branch), and why weathergirl reported
  `NOWHERE TO GO` on ticks whose own `safeCells` was not zero.
- **`SmoothHeading` turns by an ANGLE, and lerping the vector had a fixed point at the one angle
  that matters.** The blend `current + (goal - current) * a` is, at 180 degrees, exactly
  `(1 - 2a) * current` - collinear with the old heading, so normalising it hands the old heading
  back and the achieved turn is ZERO. Worse, the turn rate peaked around 100-120 degrees and
  collapsed towards 180, so the bot turned slowest when the threat came from the direction it was
  already walking. Over a 170-degree reversal the vector lerp nets 0.045 world units of progress
  across nine frames against 0.72 for the angle turn. The response time is unchanged for small
  corrections - the two agree to first order - so 0.04 s still means 0.04 s.
  `ReflexMathTests.SmoothHeading_Reversal_IsNotAFixedPoint` is what fails if it comes back.
- **The time dash used to spend what the escape dash was about to need, and the BALANCE closed that
  window rather than the bot.** Three reasons share one cooldown (`DashCooldown`) and only two had any
  discipline about when to spend it; unfolded on the shipped numbers, `dashForTime`'s test reduces
  to `distance > firstHit * 0.375` above a floor of one cell, which holds for essentially every hit
  inside half a second. Measured, escape against time: quaternions 1 against 24, volcano 23 against
  48, weathergirl 29 against 55. The guard was a WINDOW with two physical edges - a hit sooner than
  `DashInvulnerabilityTime` is COVERED by dashing now (an escape under another name, and blocking it
  gutted the mechanism in a first attempt that two tests caught), a hit later than `DashCooldown` is
  one the cooldown returns for - and only the dead zone between them was refused. **That zone is now
  empty**: `DashInvulnerabilityTime` was raised until it EQUALS `DashCooldown`, so the
  two edges meet and the guard was a permanently false conjunct. It is gone from
  `PickReflexTargetJob`, with no change to what the bot does. What is left of the zone is one
  sampled frame - the next dash needs the cooldown AND a frame observed touchable
  (`AvatarMovement.ExposedSinceDash`) - which is not representable in a slot-quantized comparison.
  If the two constants ever part again, the guard comes back with them.
- **The dash landing check runs AFTER every override of the heading**, so it judges the vector that
  actually leaves the job rather than one the escape hatch then discards.
- **A reach dash may not pick a DESTINATION on a cold ring either.** `dashForReach` had no
  `IsHorizonFull` term while the press below it did, so on a refilling ring the bot chose a cell
  beyond its walking reach - chosen precisely because a dash could cover it - and then declined to
  dash and walked there at full speed across whatever the dash was for. The gate was true of the
  button and false of the plan. It is the first thirty ticks after every level start, every
  `Invalidate` and every scrub, and permanent below about 20 fps.
  `ReflexSteeringTests.Pick_ColdRing_NeitherDashesNorAimsWhereOnlyADashReaches` used to assert the
  defect and now asserts the fix.
- **`MinHoldCells` ships at 1, not 0**, which is what the field's own default always said. At 0
  `AtLeastCells` returns the radius untouched, so `HoldRadius` was 1.5 WORLD UNITS against a cell of
  2.78-5.56 - the hysteresis bonus reached exactly the cell holding the previous target and no
  neighbour, which is the single-cell bonus two comments in that code explicitly reject.
- **The deadband is a luxury of a quiet moment** (§4), which is a fact about the arena rather than
  about a run.
- **The mid-dash circling is a continuous ramp** rather than a switch with a per-frame sign flip
  (§4).
- `DashSteeringResponse` **0.03**, not 0.01: the old value was an alpha of 0.81 per frame, i.e. no
  filter at all, and it measured worse as well as looking worse - at 0.02 maze's longest lethal run
  was 651 ticks against 180 at 0.03.

---

## 8. Debug overlays

Settings → Game Editor → Player → **Show What The Bot Sees**. A master switch that is OFF with three
parts that are ON: opening the master is meant to show the whole picture at once, and the parts exist
to take pieces of it away again.

`ReflexDebugOverlayService` **computes nothing** - every number is read back off the lookahead the
decision came from, so what is on screen and what the bot acted on cannot disagree. It draws the
reflex bot only, and nothing at all while another kind plays. Band `ValueRules.MinLayerBotDebug`
(1450), above every layer level content can reach.

`ReflexBotSettings.DiagnosticsInterval` (0 = silent) prints one throttled line carrying the four
things that separate the failure modes: where the cost went (build / rasterize / decide), how full
the horizon actually is, how safe it thinks it is and how long until impact, and how much of its dash
it is spending and why.
