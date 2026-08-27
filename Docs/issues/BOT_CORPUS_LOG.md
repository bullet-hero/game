# Bot corpus: run log

Every corpus run, in order, with the one thing that changed and what it measured. Append-only.

`BOT_HISTORY.md` records what the bot IS; this records how it was found out. The distinction earns its
keep here because most entries below are **negative** — a hypothesis that was eliminated is worth as
much as one that landed, and re-testing an eliminated one is the main way this work gets wasted.

Levels: `weathergirl` (15537 frames), `volcano` (14193), `smoke` (600, trivial, passes).
The number quoted is the frame the bot was first touched on, as a percentage of the level.

---

## 0. The measurement was not trustworthy, and everything before this is void

Two **behaviourally identical** builds cleared 54.2% and 13.2% of weathergirl. The difference was a
narrowphase pass that its own diagnostics reported as firing on `0.0%` of ticks, i.e. one that did
nothing at all. A corpus run is a chaotic function of its early frames, so any nondeterminism at all
makes single-run comparison meaningless.

**Two sources found, both in the harness:**

1. `UnityEngine.Random` unpinned. `LevelPlayerInfo.Seed` pins everything the engine draws — that
   machinery is addressed rather than sequential — but `AvatarController` still uses
   `UnityEngine.Random` on the simulation path (`:383` blink timer, `:158` knockback bearing on a
   degenerate collision). Fixed: `Random.InitState` in `[SetUp]`, restored in `[TearDown]`.
2. **`Time.captureDeltaTime` was set AFTER the level started.** Playback begins the instant
   `InitLevel` returns, so every frame between that and the assignment advanced the level by a REAL
   delta — and how many such frames there are depends on how long the machine took to parse the file.
   Fixed: set before `Load("Game")`. The signature of the fix is that the report's `tick` and `frame`
   now agree exactly; before, they differed by the length of that prefix.

It had been moved after the wait to stop volcano being declared hung during its 19 s load. The real
answer to that was bounding the setup waits in REAL SECONDS rather than in frames, which is what they
do now.

**Every measurement above run 1 below is void.** They are not repeated here; what they claimed is
recorded in `BOT_HISTORY.md` only where a later, trustworthy run agreed.

---

## Runs

| # | change under test | weathergirl | volcano | note |
|---|---|---:|---:|---|
| 1 | fixed step from frame 0, Random pinned | 13.2% | — | `tick == frame`, first candidate for a reproducible number |
| 2 | (same build, repeat) | 6.3% | — | **not reproducible**: 13.2% then 6.3% from identical code |
| 3 | run fingerprint added (positions at fixed ticks) | 54.6% | — | `@60(1.260,-6.302)` |
| 4 | (same build, repeat) | 13.2% | — | `@60(6.362,0.909)` — **diverges before tick 60** |
| 5 | ring anchor snapped to the stride | 12.8% | — | `@60` now MATCHES run 3; divergence moved to 60-120 |
| 6 | wander phase read off the level frame, not session time | ? | — | cut off by NUnit's 180 s default; timeout raised to 30 min |
| 7 | (run 6 again, with the timeout raised) | **PASS** | — | **whole level, no damage, 224 s of wall clock** |

### Eliminated

- **`UnityEngine.Random`** — pinned in `[SetUp]`. Necessary but not sufficient; runs 2-4 still diverged.
- **`Time.captureDeltaTime` set after the level started** — real-time prefix of variable length. Fixed;
  `tick == frame` now proves the whole run is fixed-step.
- **The ring's anchor frame** — was whatever frame the bot woke up on, so a stride of 3 gave three
  different futures to sample depending on how long the level took to LOAD. Snapped to a multiple of
  the stride (`BotMath.SnapAnchor`), which moved the first divergence from before tick 60 to after it.
  This one is a real bot fix, not a test fix: the same level frame now samples the same future
  whenever it is reached.
- **The wander drift's phase** — `GameData.PlayerTime` accumulates from the root's boot, so it carried
  the load duration into the drift. Now read off the level frame, which is what every other random
  draw in this project does.

## weathergirl passes

Run 7 cleared the level end to end without being touched. Run 6 was the same build and was cut off by
NUnit's 180 s default with the bot still alive - so the fix that mattered is the LAST one, the wander
drift's phase, and the timeout was only what let the result be seen.

That is worth stating plainly, because it is not what any of the preceding analysis predicted: the
bot's steering, its routing and its dash logic were never the thing standing between it and a clean
run of weathergirl. **Three separate phase errors were**, and each of them made the bot play a
different level from the one it was looking at:

1. a real-time prefix before the fixed step engaged,
2. a lookahead window whose sampled frames depended on when the bot woke up,
3. a drift whose heading depended on how long the level took to load.

None of the three is visible in a single run. All three are obvious the moment two runs of one build
are compared at a fixed tick, which is what the fingerprint line exists for.

## volcano

smoke passes. weathergirl passes. volcano is the level still standing, and every entry below is one
variable against the frame it died on.

| # | change under test | volcano | note |
|---|---|---:|---|
| 8 | (weathergirl's passing build) | 48.0% | killed by `Hitbox`, span [6807, 6814) - **seven frames** |
| 9 | narrowphase on, 49 probe points | 48.0% | fired on 23.8% of ticks and changed nothing here; same frame |
| 10 | escape dash reads the AVATAR's cell, not the destination's | 48.0% | `escape 0 -> 6`: the mechanism had been dead by construction |
| 11 | reach dash stands down while something is due | 48.0% | died one frame EARLIER, on the Hitbox's first frame, dash on cooldown |
| 12 | alarm reads the 3x3 neighbourhood, not one cell | **59.7%** | past 6807; `reach 12, escape 42, time 40` |
| 13 | alarm narrowed to the avatar's own quadrant | 48.0% | **reverted** - the wider alarm is worth eleven points |
| 14 | ring slots 10 -> 30, so the stride drops to ONE frame | 34.6% | **reverted** - and it cost 2.6x the build time |

### What each of those found

- **The escape dash asked the wrong cell.** It required the hit to land inside the invulnerability
  window at the DESTINATION - and the comparison exists to hand back cells chosen for being hit as
  late as possible. It could not fire. volcano spent 22 dashes in a run and not one was an escape.
  Same shape as §9.13's stroll: a question about danger answered by looking where the bot is going.
- **A reach dash spends the cooldown survival needs.** The bot dashed to reach a better cell at 6796
  and the thing that killed it arrived eleven ticks later with four ticks of cooldown left to run.
  It now waits for a quiet moment, which is measured the same way as everything else here: nothing due
  at the ground the bot is standing on.
- **The escape dash goes at the LAST moment.** i-frames last a fixed time from the dash, so spending
  them on the first tick the hit is "within the window" covers an earlier window than the one that
  matters - and the cooldown then blocks the retry. In a dense pattern "inside the window" is true
  continuously: 15 escape dashes, still on cooldown for the real one.
- **Sampling every frame is worse than sampling every third.** The seven-frame `Hitbox` looked like a
  temporal-resolution problem, so the obvious move was a stride of 1 - same horizon, no aliasing. It
  cost 25 points and 2.6x the build time. At a slot of 1/60 s the alarm's "within one slot" window
  shrinks to two frames while the cells it reads stay five world units wide, so it fires continuously
  against nothing in particular: 24 escape dashes and a bot vibrating in place for eighty ticks. The
  time and space resolutions have to be chosen against each other, not separately.
- **The alarm is about the REGION, not the avatar.** Reading one cell let a small object arrive
  without ever touching the sampled point - the field said 0.4 s when it had 0.016. Reading the ring
  of nine fixed it; reading only the quadrant the avatar's body can overlap, which sounds strictly
  more correct, cost eleven points. The alarm's job is "this neighbourhood is about to stop being
  somewhere to stand".

### Reproducibility, demonstrated

Run 15 re-ran run 12's build after a detour through two reverted experiments and came back with the
**same death frame and the same fingerprint at every checkpoint**. That is the bar, and it is met: the
harness is deterministic, and every number in this file from run 8 onward can be compared with every
other.

One thing that looks alarming and is not: weathergirl and volcano report the SAME fingerprint at ticks
60 and 120. `LevelPlayerInfo.Seed` is pinned to the same value for both, the wander drift is seeded
from it, and both levels open with nothing near the avatar - so the bot drifts identically until the
first obstacle. Different levels, same input, same output.

## The alarm radius is a trade, and the two levels want opposite answers

| # | alarm radius | weathergirl | volcano |
|---|---|---|---:|
| 16 | 1 (the 3x3 ring) | **13.2%** | **59.7%** |
| 17 | 0 (the cell only) | **PASS** | **56.9%** |

Radius 1 is what got volcano past its `Hitbox`, and it is what stops weathergirl clearing at all. It
is now `BotSettings.AlarmRadius` rather than a constant, because a number that moves two levels in
opposite directions by forty points is a tuning decision, not a fact about the bot.

Also eliminated on the way: the **narrowphase** is not what broke weathergirl. It was switched on
after weathergirl's first pass, which made it the obvious suspect; with it off, weathergirl still
failed at 13.2%. It overruled the grid on 77.5% of that level's ticks and changed nothing about the
outcome.

**Radius 0 ships.** A whole level plus 56.9% beats 13.2% plus 59.7%, and it is not close. The three
points radius 1 buys on volcano are worth less than the level radius 1 costs.

Worth naming why the wider alarm helps one level and ruins the other, because it is not arbitrary.
The alarm feeds three gates - the escape dash, the reach dash's stand-down, and the stroll. Widening
it makes all three fire more often, which is what volcano's dense scripted hitboxes want and what
weathergirl's long open stretches cannot afford: on weathergirl the bot spends the level a cell away
from something, so a radius-1 alarm is permanently on, the stroll never engages, and the bot sprints
and dashes its way into trouble it would otherwise have walked around.

### Still open

- volcano's frame 8072, an object called `HITBOX` spanning [8031, 8916) - 885 frames, so not a
  telegraph this time.
- Whether a rule exists that gives both levels what they want, rather than a number split between
  them. The alarm is currently one radius for every situation; what it is actually asking is "is my
  ground about to go", and how far to look for that plausibly depends on how fast the bot can leave.

---

## The first-hit frame is not a measurement either, and this is the second time

Run 0 threw away every number above it because the RUN was not reproducible. The runs are
reproducible now - identical builds give identical fingerprints - and the number they produce is
still not comparable between builds, for a different reason: **the frame of the first hit is one
sample of a chaotic trajectory**, and every change perturbs it from the first ticks.

Four builds, measured in one sitting, all of volcano at seed 1234:

| # | build | volcano | died on |
|---|---|---:|---|
| 18 | baseline (alarm 0) | 56.9% | `HITBOX` [8031, 8916) |
| 19 | + reach floored at 2 cells | **12.2%** | `body` [377, 2057) |
| 20 | + comfort bonuses limited to the walk radius | 53.8% | `spread prtc` [7597, 7661) |
| 21 | + heading smoothed instead of the whole vector | 12.0% | `BODY` [377, 2057) |
| 22 | floors back to 0 (so 19 and 20 are inert) | 48.0% | `Hitbox` [6807, 6814) |

Run 22 is run 18's bot plus one change that is inert by construction and one that is a strict
improvement, and it lost nine points. Every one of these runs had already diverged from every other
by TICK 60. The spread is the level's, not the bot's.

**So the metric changed, and the pass criterion did not.** The run now plays the WHOLE level with
more lives than it can spend and counts every distinct damaging event (debounced by one second, the
same `GameSettings.DamageTimeout` the game debounces a life with). One hit still fails the case.
Eleven hits against three is a comparison that survives what the first-hit frame does not, because
it averages over the level instead of sampling it once.

The **seed** became a second axis at the same time, for the same reason - `BotCorpus.Seeds` plays
every level at three of them. It is not a repeat count: the run is deterministic, so a repeat measures
the harness. What the seed moves is the bot's own drift phase (`BotMath.WanderDirection` hashes it),
which is the one input to the bot that nothing in the level determines. A bot that clears a level at
one drift phase and not at another cleared it by luck.

### What runs 19-22 did establish

Three findings survive the metric change, because each was read off a trace rather than off a
percentage:

- **A reach filter compared against cell centres cannot mean less than a cell.** `WalkRadius` is
  `moveSpeed * horizon` = 10 * 0.5 = 5 world units, and volcano's widest camera makes a cell 5.57.
  Every neighbouring cell centre is therefore out of reach by construction, and the only candidate
  that survives the filter is the cell the avatar is already standing in.
- **But flooring it widens the WANDER, not the choice.** Above `Comfort` (0.8) every cell's score
  saturates, so in an open field the entire decision is the wander and framing bonuses - and reaching
  two cells out handed that decision to cells seconds away. The bot went from 8.4 to 14.4 world units
  a second in a field where 567 of 576 cells were already safe. Fixed by giving the two bonuses the
  honest walk radius while the filter keeps the floor: a far cell may win, but only by being CLEARER.
- **Smoothing was doubling as a brake.** `SmoothMove` lerped the whole vector, and the vector's length
  is the throttle (`AvatarController` integrates `direction * moveSpeed * dt` without normalizing), so
  the bot slowed in proportion to how sharply it was turning. A target flickering between two cells
  therefore nearly stopped it: sixty ticks emitting vectors 0.35 long, i.e. 3.5 world units a second
  with 10 available, in a bullet pattern. It smooths a UNIT HEADING now and takes the throttle from
  the decision every tick (`BotMath.SmoothHeading`).

The floors are shipped at **0** - present, tested, and off - because nothing has yet measured them as
good on a metric that can tell.

---

## Runs on the new metric (hits over the whole level), volcano @ 1234

| # | change under test | hits | dashes |
|---|---|---:|---:|
| 23 | the build runs 19-22 ended on | **18** | 118 (reach 17, escape 57, time 44) |
| 24 | a dash must LAND somewhere the field calls safe | **13** | 93 (reach 11, escape 51, time 31) |

### A dash had no destination, only a bearing

`AvatarController` reads the direction as a throttle, so a dash is emitted at full length by
construction - a tapered one covers a fraction of its designed distance and reads as the bot dashing
uncontrollably. A dash therefore always travels `dashSpeed * dashTime`, whatever it was aimed at, and
the chosen cell only ever supplied the BEARING. **Nothing evaluated the landing point.**

Two consequences, both visible in run 23's trace:

- A dash fired to cover a three-unit gap put the bot twelve units past it, somewhere nothing chose.
  `dashForTime` now also requires the target to be at least half a dash away: a fifteen-unit tool is
  not for a three-unit job.
- The repeated shape of a hit was a dash whose invulnerability expired with the bot still inside
  something - it had crossed the danger it dashed away from and landed in the next one. The landing
  point is now sampled in the collapsed window and a dash that would end somewhere lethal is not
  taken. Cornered is exempt, and has to be: with the bot's own ground already lethal there is no safe
  landing to hold out for, and refusing there would remove the one move that crosses anything.

Twenty-five of the run's dashes were suppressed and five hits went with them.

### Where run 24's thirteen hits are

- **4** against the arena's own static boundaries - and the attribution is worth reading, because it
  is a pattern this level uses everywhere: `HITBOX` 8948 is a DRAWN shape with a **Null collider**,
  and its invisible child 12451 (`ShapeId.Null` to draw, a real `ColliderId`, `anchor_min (0,0)` /
  `anchor_max (1,1)`) is the actual hitbox stretched over it. Exactly the "invisible wall" the shape
  system documents, used to separate the art from what kills.
- **6** against the rising platform `HITBOX` [8031, 8916), between frames 8072 and 8481.
- **3** singles: a `SlashWave`, one more platform child, a `Circle`.

### The camera outruns the avatar, and the horizon is shorter than the problem

Run 24's first hit reads, for ten consecutive ticks, as the bot commanding "down and left" while
travelling up and right at 1.2 world units per tick. Nothing is wrong with the steering: the avatar is
pinned against the moving view and `ClampToCameraView` is carrying it.

The numbers say it cannot be otherwise. The camera pans at about 69 world units a second there; the
avatar's own speed is 20. Inside a 0.5 s horizon the camera travels 34 units and the avatar 10 - so
every cell the bot can reach is outside the view it will be looking through, the edge term calls all
of them bad, and the choice it makes among them is arbitrary. **The bot is not failing to react. It
is being asked to react to something it can only have avoided a second earlier.**

| 25 | horizon 0.5 -> 1.5 s, ring 10 -> 30 slots, decay 0.25 -> 0.75 | **11** | 77 (reach 1, escape 26, time 50) |
| 26 | comfort 0.8 -> 3.6 world units (`ComfortRadii` 2 -> 9) | **7** | 56 (reach 3, escape 31, time 22) |

### A longer horizon that costs nothing extra

`stride = round(HorizonSeconds * framerate * |speed| / RingSlots)`, so tripling the horizon and the
slot count together leaves it at **3 frames** - the temporal resolution is untouched. Slots built per
tick is `RingSlots / (HorizonSeconds * displayFps)`, which is likewise unchanged at one per three
ticks. Measured: build mean 0.58 ms against 0.56, raster mean 2.23 against 2.20 - i.e. identical. The
whole cost is the collapse, which is three times as many slots over the same 576 cells: `decide` max
went 8.84 -> 12.30 ms, mean unmoved. Ring memory is 30 * 576 * 4 = 69 KB.

`DecaySeconds` had to move with it or the extension bought nothing: the additive slack is
`(1 - exp(-t / DecaySeconds)) * InfluenceRadius`, so at 1.5 s with a 0.25 s decay every far slot is
forgiven its entire clearance. At 0.75 s a slot half a second out keeps about half its weight and one
1.5 s out keeps an eighth.

The platform section that cost six hits in run 24 cost two in run 25. That is the camera problem
answered: the bot now sees the view it will be looking through in a second and a half, which is
the first horizon long enough to outrun a camera moving at 69 world units a second.

### Comfort was measured in units the grid cannot resolve

`Comfort` decides two things: where the score stops caring (`min(clearance, Comfort)`) and when the
bot may stroll rather than move. It was `ComfortRadii(2) * avatarRadius(0.4)` = **0.8 world units**,
against a cell 5.57 units across. Everything at or beyond 0.8 from a collider therefore tied, and the
decision fell to the wander and framing bonuses - so the bot would happily settle one unit from a wall
it could not resolve it was next to. Four of run 24's hits were the arena's own static boundaries.

Raised to the field's own saturation point, `InfluenceRadius - avatarRadius` = 3.6, the score is
informative everywhere the field can see, and only genuinely open ground counts as comfortable. Four
hits went. The trade is visible and was accepted: the bot now travels 5042 world units in a run rather
than 2734 and stands still on 10% of ticks rather than 19% - it crosses ground to reach open space,
and one of the remaining hits is a crossing that was caught in transit.

| 27 | exact narrowphase on, 16 directions / 49 points | **10** | 68 - **reverted** |
| 28 | influence radius 4 -> 8, comfort with it | **8** | 66 - reverted |
| 29 | + the honest cell-size margin (`SamplingMarginRadii` 12) | **5** | 98 |

### The narrowphase is measured, and it loses

It was rejected once already on the first-hit metric, which measured nothing. On the hits metric it
costs **three hits**, and the trace says exactly why: it overruled the grid on 30.9% of ticks and the
bot spent long stretches dithering - sixteen consecutive ticks at 27.8, 22.5, 25.1 with the heading
flipping between (+0.9, +0.4) and (-0.95, +0.3). The deflection and the grid disagree every tick, and
the bot averages the two. `ProbeHoldTicks` (8) does not stop it, because the grid keeps re-proposing
the same heading the instant the hold lapses.

It stays in the tree, off, with this recorded against it: an override that fires on a third of all
ticks is not an override, it is a second opinion, and the bot has no way to hold both.

### The field could not resolve its own cell, and saying so was worth three hits

Two numbers that had never been right at the same time.

- **`InfluenceRadius` was 4 world units against a cell 5.57 across.** The distance field therefore had
  no gradient at all beyond one cell of an obstacle: every other cell was saturated, which is what
  `best 3.6` on nearly every line of every trace was saying. Raising it alone (run 28) only lifted the
  ceiling - the structure stayed "everything ties" - and cost a hit.
- **A cell's clearance is measured at its CENTRE, and the avatar can be anywhere in the cell.** Half a
  cell diagonal is 3.94 units, ten avatar radii, so a cell reporting three units of room can hold a
  point that is touching. `SamplingMargin` says this - it inflates the avatar by half a cell diagonal,
  which is exactly "subtract from every cell what the grid cannot see". It was measured catastrophic
  before, and it had to be: with an influence radius of 4, subtracting 3.94 leaves no safe ground
  anywhere. It needed the headroom first.

Together they took eight hits to five, and the remaining five are in one band - three against the
arena's own boundary, two against the platform.

The cost that was expected and did not appear: rasterizing is almost insensitive to the influence
radius (raster mean 2.30 ms at 8, 2.21 ms at 4), so the scatter area is not what that job spends its
time on.

**What run 29 exposes** is the margin's own trade, and the trace shows it plainly: for fifty
consecutive ticks in a dense section the report reads `safe 0` and `best 0.0` - the margin has eaten
the entire field and the bot is choosing between cells that all say the same thing. A margin honest
about the cell needs an influence radius with room above it.

| 30 | influence radius 8 -> 12, comfort with it | **7** | 107 - reverted |
| 31 | `Forgive` scales towards zero instead of clamping onto it | **11** | 101 - **reverted** |

### The plateau at zero is the design, and it took a refutation to see it

`Forgive` caps a forgiven lethal cell at exactly 0, so in any section dense enough that every cell is
lethal in SOME slot the whole field lands on the same number - fifty consecutive ticks of volcano
reporting `safe 0`, `best 0.0`. That reads as a defect: a bot with nothing to choose between. The
obvious repair is to scale a lethal cell towards zero rather than clamp it onto zero, which keeps the
invariant (nothing lethal is ever positive) while preserving the ordering.

It costs **six hits**, and the reason is worth keeping:

> The magnitude of a FUTURE hit means nothing. Only its date does.

A cell that will be six units inside a wall in a second and a half is not more dangerous than one
that will barely touch it then - both are simply "not somewhere to be later". The ordering that
matters is `FirstHit`, which `BotMath.IsBetter` consults first and which carries the date exactly.
Handed the depth back, the bot starts fleeing ground that is perfectly fine now, and the trace shows
it: `best` goes from 0.0 to -1.7 and the bot crosses the arena chasing the least-negative cell.

The clamp is not an erasure either, and the test now says so: forgiveness is still added first, so a
hit deeper than the slack keeps `depth - slack`. What it erases is the difference between hits the
horizon has already discounted, which is exactly the difference that means nothing.

### Where run 29 stands

**5 hits**, the best measured. Settings: horizon 1.5 s over 30 slots, decay 0.75, influence radius 8,
comfort 19 avatar radii (3.6 world units, the saturation point), sampling margin 12 radii (resolves to
half a cell diagonal, 3.94), narrowphase off, and the dash landing check.

---

## The camera term was unbounded, and a long horizon turned that into a dead bot

Run 29's config was carried to the other two levels and the result was not what volcano suggested:

| level @ 1234 | hits |
|---|---:|
| smoke | **PASS** |
| volcano | 5 |
| weathergirl | **6** - a level that used to pass untouched |

weathergirl's trace is unambiguous. `clearance min -181`, and for hundreds of ticks the report reads
`clr -39`, `safe 0`, `best 0.0`. **The obstacle field cannot produce those numbers**: the ring encodes
it so nothing decodes below `-InfluenceRadius`. Only the camera term can, and it did - it returned the
raw signed distance to the frame rectangle, which is unbounded.

The collapse takes a MIN, so an unbounded term does not compete with the obstacles, it swamps them.
And a long horizon is what turns that from a latent flaw into a dead bot: weathergirl's camera pans at
about 69 world units a second and is 100 tall, so at a **1.5 s** horizon the last slot's rectangle
does not overlap the first one *at all*. Every cell currently on screen is tens of units outside it,
every cell collapses to about -40, and the field carries no information whatsoever. At the old 0.5 s
horizon the rectangles still overlapped and the flaw stayed hidden.

`EdgeClearance` now floors the outside branch at `-InfluenceRadius`, which is the same floor the
obstacle field already had - the two are finally on one scale. The reasoning is `Forgive`'s, one line
down the same page and for the third time in this file: **how far outside a future frame a point is
means nothing, because the avatar cannot be outside it at all.** That it is outside is the whole of
the information.

### After flooring it

| level @ 1234 | before | after |
|---|---:|---:|
| smoke | PASS | PASS |
| volcano | 5 | **4** |
| weathergirl | 6 | **5** |

The number that says the fix landed is not the hit count, it is `clearance min`: **-181 -> -8.76** on
weathergirl and **-175 -> -11.7** on volcano. The field is on one scale for the first time, and
`safe` reads in the tens through sections that used to report 0.

### The margin wants the whole half-diagonal, not half of it

| `SamplingMarginRadii` | resolves to | volcano @ 1234 |
|---|---|---:|
| 12 | 3.94 (the full half-cell diagonal) | **4** |
| 6 | 2.4 | 8 |

Halving it doubles the hits, and the `safe 0` stretches it was meant to relieve are still there at 6 -
so they are not the margin's doing. The bound is the honest one: a cell's clearance is sampled at its
CENTRE and the avatar can be anywhere in the cell, so half a diagonal is exactly what the grid cannot
see. Anything less is a guess that happens to be optimistic.

And the margin turns out to be a second parameter that moves the two levels in OPPOSITE directions,
which is the same signal the alarm radius gave:

| `SamplingMarginRadii` | volcano | weathergirl |
|---|---:|---:|
| 12 (3.94) | **4** | 5 |
| 6 (2.4) | 8 | **2** |

Whenever a number does that, it is compensating for something that should be measured rather than
tuned - and here the thing it compensates for is named in its own definition. Every constant in this
bot is compared against a CELL, and the cell is **13.9 avatar radii across**. The reach filter, the
hysteresis radius, the comfort threshold and the margin have each in turn been found to mean nothing
at that size. The next thing to measure is therefore the cell itself.

### And the cell is not the bottleneck either

| grid | cell | volcano @ 1234 | raster mean |
|---|---|---:|---|
| 32 x 18 | 5.57 (13.9 avatar radii) | **4** | 2.28 ms |
| 64 x 36 | 2.78 (7.0 radii) | 8 | **8.74 ms** |

That is the surprise of the session, and it is worth as much as any of the fixes. Four separate
constants have been found meaningless at a 5.57-unit cell, so halving the cell looked like the
structural answer to all of them at once. It costs four times the rasterizing (and `decide` max goes
to 22 ms) and it makes the bot WORSE.

Reading run 29's traces against this one says why: the deaths left are not perception. The bot's own
cell is lethal, it knows (`impact 0.000`), the field shows it hundreds of safe cells, it runs at full
speed towards one - and the thing catches it in transit. A finer grid answers a question the bot has
already answered correctly.

**32 x 18 ships.** The remaining failures are about how fast the bot can leave and how early it
commits, not about what it can see.

### Harness note: never stop play mode to abort a corpus run

Calling the editor's `stop` from outside kills the player, and the console says so
(`Playmode tests were aborted because the player was stopped`) - but the TEST RUNNER does not find
out. It sits on the case's own `[Timeout(1800000)]`, so the Editor stays "busy" for the **remaining
half hour**, `run_tests` answers `busy/tests_running` to everything, `refresh_unity` refuses, and
`mcpforunity://editor/state` stops refreshing (its `observed_at_unix_ms` freezes while `staleness`
climbs). `clear_stuck` clears the SERVER's job record and changes none of it.

What tells the two apart - a wedged Editor from a busy one - is that `read_console` keeps answering,
and the process is responding and burning more than a core. Both were true here: Unity was working,
just not on anything useful.

What actually happens is worse than a wait. Unity's Test Runner never receives its `RunFinished`, so
`tests.is_running` stays true **for the rest of the session** - it is not the case's own timeout, and
outlasting that changes nothing. Everything downstream is gated on it:

- `run_tests` answers `busy/tests_running` to every mode, including EditMode;
- `refresh_unity` refuses, in every mode, so the Editor never imports anything written from outside;
- `run_tests(clear_stuck)` clears the SERVER's record and reports "no running job to clear" - a
  different flag entirely;
- `mcpforunity://editor/state` stops refreshing for a while (`observed_at_unix_ms` frozen while
  `staleness` climbs), which makes it look like a hung Editor. It is not: `read_console` keeps
  answering and the process responds and burns a core.

A play/stop cycle revives the state resource but not the flag - "Reload Domain" is off in this
project, so entering play mode does not reload the domain. Writing a real change through
`apply_text_edits` schedules a refresh that never runs, for the same reason.

**Only a domain reload clears it, and only the author can trigger one from the Editor**: focus the
Unity window and Ctrl+R (Assets > Refresh), or stop the run in the Test Runner window.

So: a corpus case is four to six minutes, aborting one is meant to save that, and it costs the
session instead. Wait it out.

---

## Where the session ended

Shipped settings (`Assets/Settings/Game/BotSettings.asset`): horizon **1.5 s** over **30 slots**,
decay **0.75**, grid **32 x 18**, influence radius **8**, comfort **9 avatar radii** (3.6 world
units, the field's saturation point), sampling margin **12 radii** (resolves to 3.94, half a cell
diagonal), narrowphase **off**, alarm radius **0**, reach and hold floors **0**.

Code changes that stay, all four measured:

1. `PickBotTargetJob` - a dash must LAND somewhere the collapsed window calls safe, and a time dash
   must be worth at least half its own travel.
2. `BotMath.SmoothHeading` - the response time smooths a UNIT HEADING; the throttle comes from the
   decision every tick, unsmoothed.
3. `BotMath.EdgeClearance` - the outside branch is floored at `-InfluenceRadius`, the same floor the
   obstacle field has.
4. `PickBotTargetJob` - the comfort bonuses (wander, framing) apply only within the honest walk
   radius, so a far cell can win by being clearer but never by being nicer.

| level @ 1234 | at the start | now |
|---|---:|---:|
| smoke | PASS | PASS |
| volcano | 18 | **4** |
| weathergirl | (passing, then 6 once the horizon grew) | **5** |

### What the remaining hits are, and what they are not

They are **not** perception. Every one of the last traces reads the same way: the bot's own cell is
lethal, it knows (`impact 0.000`), the field is showing it dozens to hundreds of safe cells, it is
running at full speed towards one, and the thing catches it in transit. Doubling the grid resolution
makes it worse, which is the cleanest evidence available that the field is no longer the limit.

What is left is a question about COMMITMENT: the bot goes to the NEAREST cell that is safe over the
window (`Comfort` saturates, so among safe cells only distance decides), which means it habitually
stands at the boundary of the safe region rather than in the middle of it, and a sweep that eats the
boundary catches it. That is the next thing to try, and it is a change to `BotMath.IsBetter`'s
tie-break rather than to any number.

---

## Two harness defects the seed axis exposed

**`CorpusLoadTimeTests` shared the corpus' case source and broke silently.** Adding the seed made
`BotCorpus.Cases` yield two arguments; that fixture's method takes one, so NUnit built no cases at
all and a filtered run reported **zero tests passed** rather than an error. `BotCorpus` now has two
sources - `Cases()` with the seed for anything that PLAYS a level, `Levels()` without it for anything
that only OPENS one. Separate rather than one source with an ignored argument, because a case's NAME
is what a filter selects on and `volcano@1234` naming a load-time measurement would be a lie.

**The same teardown hazard as the corpus, one fixture over.** A screen still live when the scene is
destroyed tears down in the wrong order and `ViewManager.Clear` walks a `VisualElement` tree Unity has
already released. `CorpusLoadTimeTests` tried to answer that with `LogAssert.ignoreFailingMessages`,
which cannot work: the flag is cleared in `[TearDown]` and the scene dies after that, so the
`NullReferenceException` escaped into whichever case ran next - weathergirl failed for something
volcano did. It now unloads the `ScopeManager` in `[TearDown]`, exactly as `BotCorpusTests` does.

### Loading, for the record

| level | opens in | objects | deserialize | peak native |
|---|---:|---:|---:|---:|
| smoke | 0.49 s | 2 | 1 ms | +4.9 MB |
| volcano | **14.33 s** | 19341 | 9965 ms | +189.9 MB |
| weathergirl | 3.50 s | 4151 | 2089 ms | +1393 MB |

---

## Two defects found by WATCHING, not by the corpus

Both were reported by the author from play, and both are things the hit count could never have named:
it says a hit happened, not that the bot did something absurd on the way to it.

### The conservatism disarmed the dash checks exactly where a dash cannot fit

> "a segment where by the level's own logic he should stand between the lasers, there IS room for
> that, and he dashes and misses"

`FirstHit` - "when does this become lethal" - was computed with the **padded** avatar radius, the one
carrying the sampling margin (3.94 units, ten avatar radii). So a corridor narrower than about nine
units gives the avatar's own cell a finite `FirstHit`; that makes `cornered` true; and `cornered`
**waived** the check that a dash has to land somewhere safe. Permission to leap blind was being handed
out precisely where a fifteen-unit burst cannot fit.

Two corrections were tried together. **One of them is wrong and was reverted**, which is worth as
much as the one that stands.

- **"A date is not a place" - REVERTED.** The argument is good: the margin answers "where in this cell
  might the avatar be", the right pessimism for how much ROOM there is and the wrong one for WHEN
  something arrives, so `FirstHit` should be answered by the real body. Measured: volcano 4 -> **9**,
  weathergirl 5 -> **6**.

  `FirstHit` is not only a date. It is what `cornered` is made of, and `cornered` arms the escape dash
  and lifts the route's veto - so narrowing it made the bot far less alarmed everywhere. Escape dashes
  over a volcano run fell from 48 to 19 and `impact` read as infinity through stretches that then
  killed it. The padding is doing real work on that side too.
- **Cornered relaxes the landing check rather than waiving it - KEPT.** A dash out of somewhere lethal
  has to land somewhere no worse than where it started. Every crossing move the exemption existed for
  survives; the one it never meant to allow does not. This is the half that answers what was watched,
  and it needed none of the other.

### After a hit the dash is CHEAP, and that is a fact about the game

> "after taking damage he gets lost and takes damage again - let the dash's value rise after damage so
> he gets out of the situation"

Two facts make this more than a preference. `GameSettings.DamageTimeout` means the next collision
inside a second costs **no life at all**, so crossing a hazard to get clear of it is free. And the
knockback window ignores every input including the dash, so by the time the bot can act it has been
moved somewhere it did not choose - usually further into whatever hit it - and walking out is what it
was already too slow to do.

`AvatarController.SinceDamage` is the new reading, and it had to be new: `InDamage` covers the
knockback, so a consumer that wants to act on "I have just been hit" cannot use it - by the time it
can act, the flag is already false. It reaches the bot through `BotFrameContext.SinceDamage` and
becomes `PickBotTargetJob.Recovering`, which for `BotSettings.RecoverySeconds` (1 s, matching the
game's own timeout) makes the dash cheaper rather than the bot braver: the urgency test stops
discounting, the reach dash stops waiting for a quiet moment, and a dash no longer has to be worth
half its own travel.

### And a process defect that had been quietly costing measurements

`BotSettings.ToRuntime` passes thirty-odd positional arguments to `BotRuntimeSettings`. Two of them
went in in different orders and the mismatch only became a COMPILE ERROR one field later, when a
`float` finally landed on an `int`. Until then it type-checked and every measurement in between was
made on whichever build Unity last managed to produce.

The check that catches this is the one already written down for stale assemblies: **the test count has
to move**. 411 -> 417 for six new tests is what confirmed the build was finally real.

---

## The field is read between the cells now, and the rasterizer got cheaper for free

### Rasterizing: the same answer, a fifth less of it

`RasterizeClearanceGridJob` was calling `transform.LocalToGlobalFast` once per **(cell, triangle)** -
transforming three points anew for a shape whose transform does not vary across its own footprint. A
32-gon outline is 64 triangles and an ordinary collider covers a handful of cells, so that is several
hundred transforms to produce sixty-four distinct results.

Hoisted: the soup is transformed once per shape into a stack buffer and every cell reads it. A soup
longer than the buffer (128) falls back to the old path, since a level-authored composite shape has no
bound and a job has no allocator.

| level | raster mean before | after |
|---|---:|---:|
| volcano | 2.30 ms | **1.80 ms** |
| weathergirl | 3.72 ms | **2.87 ms** |

Nothing about the answer changes, so this needed no corpus evidence - but it got some anyway.

### Reading the field between the cells

Nearest-neighbour throws away most of what a distance field knows: its whole content is sub-cell
distance and the read quantised it to 5.57 world units. `BotMath.BilinearWeights` + `SampleUv` bound
the error by the field's CURVATURE over a cell instead of by the cell.

What it cannot do is invent a gap the rasterizer never sampled - a corridor falling between four
centres without touching any of them is not in the data, and no interpolation recovers it.

### And the target is a POINT now, which took two attempts

Everything up to the refinement chooses between 576 cell centres, so the bot could ask to stand in a
REGION and never at a POINT - the whole of "it cannot hold a gap only it fits in". The old
`RefineTarget` was a clearance-weighted centroid of the neighbouring cell CENTRES, which lands inside
their convex hull: it slides towards open space smoothly and can never sit between two things.

**First attempt - take the best sub-cell sample - was wrong, and the trace says why.** The aim point
snapped between equally good samples tick after tick, its y alternating between two values on
consecutive frames. Replacing a smooth centroid with a discrete argmax reintroduced exactly the
fidgeting the centroid existed to prevent.

**Second attempt keeps both properties**: a centroid again, but over the sub-cell samples on the
interpolated field rather than over cell centres. Weights move continuously with the field, so the aim
point slides; and the samples are dense enough, on a field that interpolates, that the weighted middle
of a corridor's cross-section IS its middle.

Bounded to half a cell either way, with the outermost sample strictly inside it: ranging a whole cell
lets the refinement cross into the next one, and then it is re-choosing the region rather than placing
a point inside one - arguing with the comparison and the reach filter, which have already decided that.

| build | volcano | weathergirl |
|---|---:|---:|
| centroid over cell centres, nearest-neighbour reads | 4 | 5 |
| best sub-cell sample, interpolated reads | 7 | **4** |
| centroid over sub-cell samples, interpolated reads | ? | ? |

## The dash is not a lunge, and every rule written as if it were had to be re-argued

Watched by the author: *"the bot is unresponsive during a dash - it should turn sharply, and it
should manoeuvre rather than fly straight, because a dash is not a lunge, it is a speed increase
without the ability to stop."* Verified in `AvatarController.GetTargetMove`: the dash branch takes
`direction` **every frame** and only falls back to the idle angle when there is no input at all.

That is a correction to the model three separate pieces of code were written against, so the
measurement below exists to answer one question the author asked directly - **does the dash landing
check still earn its keep, now that the premise it was argued from is false?**

### What changed

- **No heading smoothing while `InDash`.** `SteeringResponse` is a fixed 0.09 s; at dash speed that
  is about nine world units spent mid-turn, which is precisely "unresponsive" at the moment it can
  least afford to be. The turn limit is lifted for the duration of the dash and only then.
- **A dash never emits an empty vector.** Sitting on the target leaves `unit` at zero, and zero
  mid-dash hands the avatar back to its idle angle - the drift takes over, and the bot flies straight
  exactly as described. It falls back to the wander direction instead.
- **The two comments arguing from a fixed burst were rewritten**, not deleted: the landing probe is
  now stated as *where this bearing would carry it*, and the "no dash for a gap shorter than the
  dash" rule is re-argued from the property that is actually true - a dash cannot stop, so the
  arrival taper is disabled exactly where it was needed.

### The measurement the author asked for

Both runs at seed 1234, the two levels that still fail, one bit apart. The check became
`BotSettings._dashLanding` so that the only difference between the two builds is an asset value.

| build | volcano | weathergirl | total |
|---|---:|---:|---:|
| before this section (baseline) | 4 | 5 | 9 |
| sharp dash, landing check ON | **2** | 4 | **6** |
| sharp dash, landing check OFF | 3 | **3** | **6** |

**The sharpness is worth three hits. The landing check is now a wash** - it moves two hits between
the two levels and none in total. Its original -5 was real, and it was real *under the old dash
model*: back then a refused dash meant the bot walked instead, and walking kept the taper. Now that
the dash steers, a dash it does not take is a dash it did not need, and one it does take can be
aimed away from the trouble on the way. It still gates a great many of them - weathergirl 163 -> 112
dashes, of which reach 63 -> 20 - so it is doing exactly what it says; the outcome simply no longer
depends on it.

**Kept, on a tie.** A tie is not evidence for removal any more than for keeping, and the check is
the only thing that asks about the one part of a dash the bot cannot take back. `_dashLanding`
stays in `BotSettings` so the question can be re-opened with an asset value rather than a diff.

### The sharp turn exposed a two-cycle, and the fix is what a player does

volcano frame 7032, in the run above: four consecutive ticks alternating between exactly two
positions 1.7 units apart, the emitted direction flipping a full 180 degrees each tick. The target
never moved and nothing about it was wrong - the bot was *inside* `ArriveRadius` of it.

A dash has no arrival taper (it cannot slow down, so a tapered vector buys nothing), so a target
closer than one dash step is a target it must overshoot; before the turn limit came off, the
smoothing hid this by taking several ticks to turn around, which is the same defect spread thin.

**A dash that cannot stop goes AROUND.** Inside `ArriveRadius`, mid-dash, the bot now steers along
the tangent to its own heading - the perpendicular still pointing at the target, so it curves in
rather than away. It keeps the speed, stays near the point it wants, and converges by itself the
tick the dash ends and the taper returns. The decision therefore needs one new input, the heading
the bot is already carrying (`BotFrameContext.Heading`): during a dash that is momentum the decision
has to reckon with, not history.

| build | volcano | weathergirl | total |
|---|---:|---:|---:|
| sharp dash, landing check ON | 2 | 4 | 6 |
| + circles a target it cannot stop at | **0 - CLEARED** | **2** | **2** |

**volcano clears at seed 1234 for the first time.** Nine hits down to two across the section, and
two thirds of that is this one rule - which is the strongest single result the corpus has produced,
and worth being precise about why: the two-cycle was not a rare edge. It fired every time a dash
ended near its target, i.e. on the good outcome, and every one of those was a tick and a half of
the bot moving in the wrong direction at 42 units a second.

### Then the sharpness was taken back down from infinite to nearly-none

Author, watching it: *"give the dash a minimal, near-zero smoothing so it does not twitch like mad
during a dash, and halve it for ordinary movement."* Both halves are the same observation from the
two sides. `alpha = 1` is not "responsive", it is "the heading IS whatever the field said this
frame" - and a field that disagrees with itself between two frames then reads as convulsing rather
than dodging. Meanwhile the walking number, 0.09 s, was tuned before any of this and is simply slow.

So there are two response times now, `SteeringResponse` (0.09 -> **0.045**) and
`DashSteeringResponse` (**0.02**), and the dash no longer bypasses the smoother at all.

| build | smoke | volcano | weathergirl | total |
|---|---:|---:|---:|---:|
| dash unsmoothed (alpha = 1), walk 0.09 | pass | **0** | 2 | **2** |
| dash 0.02, walk 0.045 | pass | 2 | **1** | **3** |

**One hit apart, and the two levels disagree about which way.** weathergirl reaches its best number
yet and volcano loses a clean run; on one seed that is not a difference this metric can resolve, and
the log has said since the seed axis went in that a single run's hit count moves under changes that
are neutral. What the numbers do rule out is the thing worth ruling out: near-zero smoothing does
NOT cost the sharpness the tangent rule bought - dash counts stay in the same band (volcano 67,
weathergirl 84) and neither level went back to the two-cycle.

Kept, on the author's own criterion rather than on the corpus: `alpha = 1` was measured against a
defect the author could see, and the corpus cannot see twitching at all - it counts hits, and a bot
that convulses between two equally survivable headings is not punished for it.

The tuning is `_steeringResponse` **0.045** and `_dashSteeringResponse` **0.02**, both in
`BotSettings.asset`. At 60 fps those are per-frame blends of 0.31 and 0.57 - the dash turn lands
inside about two frames, the walk inside about four.


### The whole corpus, all three seeds

The seed axis exists to tell "cleared it" from "cleared it at one drift phase" (see `BotCorpus`),
so the section is not finished until every level has been played at all three.

| seed | smoke | volcano | weathergirl | total |
|---|---|---:|---:|---:|
| 1234 | pass | 2 | 1 | 3 |
| 8675309 | pass | 1 | 3 | 4 |
| 20260826 | pass | 1 | 1 | **2** |

**Nine hits across all three seeds, against nine on ONE seed when the section opened.** smoke clears
everywhere; neither volcano nor weathergirl is clean at any seed yet, so the goal is not met - but
what is left is one or two episodes a run rather than a handful.

Against the four and five volcano and weathergirl opened this section with, the level of the problem
has changed rather than the problem being solved: nine hits a seed became three or four.

**What the remaining hits ARE has changed, and that is the more useful signal.** Through the whole
session the dominant verdict was `IT KNEW` - the bot saw the danger, ran at it at full speed and was
caught in transit, which is a steering question, and steering is what this section spent itself on.
weathergirl's surviving first hit is `NOWHERE TO GO` at BOTH new seeds: the best REACHABLE cell was
itself lethal, at -1.16 and -5.13. No amount of steering answers that one - it is a horizon, a
reach, or a stretch of level that is not passable at this width of view. volcano's are still
`IT KNEW`, but one apiece instead of four.

So the two levels now fail for two DIFFERENT reasons, and the next measurement should not treat
them as one problem.

### Where these runs happen now

In the **ParrelSync clone**, not the main Editor - a corpus run locks the Editor it runs in for
about four minutes a level and cannot be aborted (below). Two things the clone needed, both once:

- a junction for `TestLevels` (ParrelSync links only `Assets`, `ProjectSettings` and `Packages`,
  while `BotCorpus.Root` is `<project folder>/TestLevels/BotCorpus`), and
- a domain reload afterwards, since NUnit builds the test tree at load.

Without the first, a run reports `total: 0, resultState: Passed` - the empty-corpus SENTINEL case,
i.e. a green result that executed nothing. **A corpus run that passes in under a second found
nothing; it did not clear anything.**

`ProjectSettings` is symlinked, so both Editors share one `persistentDataPath` and therefore one
`levels/__bot_*` staging folder. Never run the corpus in both at once.

### Harness note, again: a corpus run cannot be interrupted at all

Recorded once already for "stop play mode", and it is broader than that: **exiting Play mode by hand
does not release the case either**. `editor/state` freezes with `tests.is_running` stuck true and
every later `run_tests` answers `busy`, until the case's own 30-minute `[Timeout]`. The only fast
release is the Test Runner window's own stop button, which is a UI action nothing here can perform.
`read_console` still answering while the state is frozen is what distinguishes BUSY from HUNG.

## Optimising the rasterizer, and first replacing the instrument that was going to judge it

Target set by the author: **raster max under 4 ms**, without giving up the clearing.

### Milliseconds could not answer the question, and one run proved it

The first hypothesis went in, and the corpus reported `raster max 20.5 -> 56.83 ms`, `build max
1.6 -> 25.31`, `decide max 10 -> 40.44`. Every phase tripled or worse under a change that can only
ever SKIP work - including two phases the change does not touch at all.

The mean did not move (1.23 -> 1.27 ms), and that is the tell. The runs had moved to the ParrelSync
clone, which sits **unfocused**: Unity throttles a background Editor, so the per-tick MAXIMUM of a
wall-clock measurement reports how the OS scheduled the worker threads, not how much the job did.
The mean averages that away; the max is made of it.

**So the max in milliseconds is not a build-to-build measure at all, and chasing 4 ms with it would
have been chasing noise.** It is still the number the goal is stated in, so it is measured once, at
the end, in a focused Editor - the same split as "the cheap test lane is the iteration loop, not the
final word".

### What replaced it

`RasterizeClearanceGridJob.Work` - two counters, `cells entered` and `closest-point solves`,
accumulated with ONE `Interlocked.Add` per shape rather than per test, so the counting cannot distort
what it measures. Both are a function of the level, the seed and the tick alone, so two builds are
comparable whatever the machine was doing, and the solve count is what the milliseconds are made of.
`BotRunTrace` reports `work raster cells max/mean, solves max/mean`, and the report says on the line
itself which of the two numbers to compare builds on.

### Hypothesis 1: a cell no shape can improve is not paid for

The grid is an atomic MIN, so the only thing a shape can do to a cell is LOWER it - and until now
every shape paid the full price (box distance, then the triangle walk) for cells whose answer it
could not possibly beat. Two skips, cheapest first:

- **at the floor** - encoded 0 IS `clearance == -InfluenceRadius`, so nothing can lower it and not
  even the box distance is worth computing;
- **the lower bound already loses** - the OBB contains the shape, so its distance is a lower bound on
  whatever the triangles would refine it to, outside (refinement only grows it) and inside
  (`InsideBoxDistance` returns that same depth or a positive hole distance).

Behind `BotSettings._skipSettledCells`, so it is measured on its own rather than argued about.

**It is not bit-exact, and that was claimed wrongly at first.** `EncodeClearance` stores
`clearance + InfluenceRadius`, so decoding is a float32 round trip and the comparison can be a ULP
off. Physically nothing - it is a distance field in world units - but the run is chaotic, so the two
arms land on different trace fingerprints and the hit counts are not comparable at that granularity.

**Measured on weathergirl@1234, one bit apart:**

| arm | cells max | cells mean | solves max | solves mean | raster max ms |
|---|---:|---:|---:|---:|---:|
| skip off | 8656 | 536 | 4909 | 308 | 20.73 |
| skip on | **7686** | **427** | **3840** | **280** | 19.74 |

A fifth of the triangle solves in the worst tick and a fifth of the cell visits on average, for three
compares. Both arms produced identical trace fingerprints to the last digit, so the ULP caveat above
did not bite on this level.

### And the same measurement says the rasterizer is not the problem

**A fifth of the work came off and the millisecond maximum moved by one.** Put the two numbers side
by side and the arithmetic cannot be what those twenty milliseconds are:

- the worst tick does **8656 cell visits and 4909 closest-point solves**. A solve is tens of
  nanoseconds of managed code and a cell visit is a `UvToWorld` plus a distance to an OBB, the same
  order - call the whole worst tick one to two milliseconds, which is exactly what the MEAN says
  (1.25 ms);
- a tick issues **two** `Schedule().Complete()` pairs, the live slot and one built slot.

So the ~19 ms above the arithmetic is the job system waiting on worker threads in a throttled
Editor - dispatch latency, not work. Optimising the arithmetic further can honestly cut the
deterministic counters and move the millisecond maximum by nothing at all.

**The 4 ms goal therefore cannot be measured where these runs happen**, and the next measurement has
to be one of: a focused Editor, or `Application.runInBackground`. Recorded rather than worked around,
because the alternative is a series of hypotheses that all look like they failed.

### The throttle theory was wrong, and the harness change stays anyway

`Application.runInBackground = true` went into the corpus harness' `SetUp` (restored in `TearDown`,
beside the pinned `captureDeltaTime` and the muted audio - it is what this harness needs to be a
measurement, not a Player Setting). Then the same case was re-run.

| | raster max | build max | decide max |
|---|---:|---:|---:|
| throttled | 19.74 | 7.47 | 14.04 |
| not throttled | **22.09** | **2.83** | 14.11 |

**`build` halved and `raster` did not move.** So the throttle was real and was costing the BUILD, and
the rasterizer's twenty milliseconds are something else entirely. The harness change is kept: it made
one of the three numbers honest, and it costs nothing.

That leaves the contradiction sharper than before: the worst tick counts **7686 cell visits and 3837
solves** and takes **22 ms**, i.e. 2.8 us per cell visit, which no amount of arithmetic explains.

Three candidates, and counting is what tells them apart rather than reasoning:

- **The two maxima are different ticks.** `MaxRasterizeMs` and `MaxRasterCells` are independent
  maxima over the run, so the expensive tick need not be the busy one.
- **Dispatch.** The job is an `IJobParallelFor` over `ShapeSpace.ScheduleCount`, and that space is
  PARTITIONED - opaque at one end, transparent at the other, dead slots between (see
  `ShapeIndexSpace`). A parallel job pays for its whole index space whether or not the indices are
  live, and every dead one still runs four guards on a worker.
- **Contention.** Many overlapping shapes hammer the same 576 cells from eight workers, and
  `AtomicMin`'s CompareExchange spins on every loss. That is time no count of WORK can show, which is
  exactly why the first two counters could not explain it.

So the tally grew two more entries - `shapes` (survivors of the four guards) and `CAS retries` - plus
`scheduled`, taken straight off the dispatch. The report line is `dispatch shapes max, scheduled max,
CAS retries max/mean`.

### Four hypotheses, four refutations, and the arithmetic error underneath all of them

`peaks at raster tick 10799 of 15538` and `warm cost raster 19.51` - the same as the overall maximum.
So the spike is a single tick in the MIDDLE of the run:

- **contention: refuted.** `CAS retries max 1`. Not one shape in the run ever lost a compare-exchange
  twice.
- **dispatch: refuted.** `scheduled max 2556` against 177 live shapes. Microseconds.
- **warm-up: refuted.** The peak is at tick 10799, and excluding the first sixty ticks changes the
  maximum by nothing.
- **throttling: refuted** (above). It was costing the BUILD, not this.

**And then the peak was made to report its own work, which is what should have been measured first.**
Comparing INDEPENDENT maxima is not a comparison at all: "the worst tick does 7686 cells and takes
22 ms" was two different ticks the whole time.

```
at the peak  cells 7414, solves 2696, shapes 18, scheduled 1566, retries 0
```

**Eighteen shapes, and the cost is exactly linear in cells after all.** 427 cells in the mean tick is
1.20 ms; 7414 cells in the peak tick is 22.20 ms. Both are **2.8 us per cell**, the same number twice.
There was never an anomaly to explain - the error was mine, in estimating a cell visit at a hundred
nanoseconds when managed `Unity.Mathematics` in a job, with struct copies and `NativeSlice` bounds
checks, costs nearly thirty times that.

### So the answer is the compiler, and the project-wide gate was never about these jobs

At 2.8 us a cell, **4 ms is 1400 cells against 7414** - a 5.3x gap. Skipping cells took 11% off the
peak; nothing of that shape closes five times.

`BH_USE_BURST` is switched off by RENAMING it (`BH_USE_BURST_` in ProjectSettings). The reason
written on it - a VFX bug in `EffectMath.SetEffect` - **was out of date**: the author confirms that
bug was fixed long ago, and the define is off **for debugging**, because Burst-compiled code is what
a debugger cannot step into. A shipped build has Burst ON.

That correction changes what this whole section was measuring, and it is worth stating plainly:
**every millisecond above was the DEBUGGING configuration.** The rasterizer's twenty milliseconds
are not what the game pays; they are what the author's debugging session pays. The four hypotheses
spent chasing them were chasing a number that does not ship.

**It changes the numbers, and that is the price.** `FloatMode.Fast` reassociates, so the field differs
from the managed one by ULPs - physically nothing in a world-unit distance field, but the run is
chaotic, so trace fingerprints move and hit counts before and after Burst are not comparable
line-by-line. All three seeds have to be re-measured rather than one.

`Rasterize_InParallel_MatchesTheSerialAnswer` had to stop comparing BITS for the same reason:
`Schedule` runs the compiled job and `RunSerial` calls `Execute` directly, which does not, so the two
sides are Burst-fast against managed IEEE and disagreed by one ULP. It compares decoded world units
with a tolerance now - which is what it was always about, since a lost update under contention is a
whole cell's worth of clearance, not a ULP.

### The result

weathergirl@1234, the same case, one attribute apart:

| | raster max | raster mean | decide max | build max |
|---|---:|---:|---:|---:|
| managed | 22.20 | 1.20 | 13.85 | 2.41 |
| **Burst** | **0.56** | **0.06** | **0.53** | 2.93 |

**Forty times on the rasterizer and twenty-six on the decision.** The 4 ms target is met with a
factor of seven to spare, and the peak tick still does the same 7545 cell visits - the work did not
change at all, only what a cell visit costs.

What remains is `build`, at 2.93 ms max and 0.26 mean: that is the future-frame SIMULATION, which
runs through `BuildInstancesJob` - the one job the gate is actually for - so it keeps the managed
cost by necessity rather than by oversight. The three maxima are at three different ticks (8597,
10733, 950), so no single frame pays their sum.

**The optimisation that mattered was not an optimisation** - it was a compiler the measurement had
been taken without. Skipping settled cells is kept and is worth its 11-20%.

### And the exemption was reverted at the author's instruction

The four jobs are back behind `#if BH_USE_BURST`, like every other job in the project. Exempting
them was the wrong shape even though the number it produced was right: the define is a DEBUGGING
switch, and a job that ignores it is a job the author cannot step into when they need to. The
measurement stands as the answer to "what does this cost in a build" - **0.6 ms against 22** - and
that answer is now recorded in `CLAUDE.md` beside the define, so the next person to measure the bot
knows which configuration they are in before they draw a conclusion.

**What this closes.** The 4 ms budget was never in danger in a shipped build; it was violated only
with Burst off, where nothing else in the game meets a frame budget either.

### Four times the cells saw much more and died just as often

With Burst on, a finer grid was affordable for the first time, and both surviving verdicts pointed at
it: `NOWHERE TO GO` is "no reachable cell was safe", `THOUGHT IT WAS SAFE` is "the field was wrong",
and a cell measuring **13.9 avatar radii** is a plausible cause of either. 32x18 -> 64x36.

| | volcano@1234 | weathergirl@1234 |
|---|---:|---:|
| hits | 1 -> **2** | 3 -> 3 |
| cell, in avatar radii | 13.9 -> **7.0** | 13.9 -> **6.9** |
| safe cells seen in the trace | 0 | 75-113 |
| ticks with negative clearance | 6.4% -> **2.8%** | 4.4% -> **2.4%** |
| raster max | 0.38 -> 0.92 | 0.57 -> 1.91 ms |

**Every perception number improved and not one hit was prevented.** The field is measurably better -
half the cell size, half the lethal ticks, and a hundred safe cells where the coarse grid found none -
and the bot died the same number of times. That is the log's own standing conclusion arriving again
from a new direction: **what kills this bot is not what it cannot see.**

Reverted, and the cost is the second reason: four times the cells with the define OFF is four times
22 ms, which is the author's debugging session rather than the game.

**This is the second refutation of a finer grid** (see "And the cell is not the bottleneck either").
The first was taken before the route, before the dash corrections and before Burst made it cheap; the
question was worth re-opening and the answer did not move. Treat resolution as settled.

## Seeing further, not seeing better

Two independent refutations now say the same thing - a finer grid saw much more and prevented
nothing, and every earlier attempt to sharpen the field did the same - so the remaining verdicts were
re-read for what they say rather than for what is easy to act on:

- **`NOWHERE TO GO`** (weathergirl, dominant): the best REACHABLE cell was itself lethal.
- **`IT KNEW`** (volcano): the bot's own cell was already lethal and the escape was too slow.

Neither is a perception complaint. **Both are about being LATE**, and the horizon is where late lives.

### The far half of the horizon was almost invisible

`SlotSlack = (1 - exp(-ahead / DecaySeconds)) * InfluenceRadius`. At `HorizonSeconds` 1.5 and
`DecaySeconds` **0.75**, the last slot carries `exp(-2) = 0.135` - so it is forgiven 6.9 of 8 units.
The ring builds a second and a half of future and the decision is made off roughly its first third.
The other two thirds are paid for on every tick and then discounted almost to nothing.

Matching the decay to the horizon (**0.75 -> 1.5**) leaves the last slot at `exp(-1) = 0.368`,
forgiven 5.06 instead of 6.9. The hard rule is untouched: a lethal cell is still never forgiven past
zero (`BotMath.Forgive`), so this does not restore the DEPTH of a future hit - the thing that was
measured at eleven hits against five - it only stops the far half of the window being discounted into
irrelevance.

| weathergirl@1234, Burst off | hits | standing still | negative clearance |
|---|---:|---:|---:|
| decay 0.75 | 3, **six runs in a row** | 32.0% | 4.4% |
| decay 1.5 | **2** | 28.3% | 3.7% |

Six identical results and then a different one is worth more than the usual single-run comparison.
And the two side numbers say it did not simply make the bot timid, which was the risk: it moves MORE
and spends less time in danger.

### And the two levels want opposite things, which is the actual finding

| decay 0.75 -> 1.5, Burst off | volcano | weathergirl |
|---|---:|---:|
| seed 1234 | 2 -> **1** | 3 -> **2** |
| seed 8675309 | 1 -> **5** | 3 -> **1** |

Nine hits against nine - a wash in total, and not a wash at all in structure. **weathergirl improved
at both seeds; volcano collapsed at one.** That split lines up exactly with the verdicts each level
fails on:

- weathergirl fails `NOWHERE TO GO` - the best REACHABLE cell was lethal, which is a complaint about
  knowing too late, and a longer effective window is precisely the fix;
- volcano fails `IT KNEW` - the bot's own cell was lethal and the escape was too slow, which a longer
  window does not help and can hurt: on 8675309 the escape dashes went 19 -> 38 and the ticks spent
  in danger 6.1% -> 8.2%. The bot began leaving early for a threat a second and a half out and
  arrived in one that was not there before.

That is the multiplicative-decay failure from section 1 arriving from the other side: **the horizon's
job is to say WHEN, and any setting that lets distance-in-time read as danger-now buys one level and
sells another.** The additive slack conflates them by construction, which is the deeper thing to fix
if this keeps recurring.

Probing 1.0 as the compromise: the direction is confirmed twice for weathergirl, and the question is
whether it can be had without volcano's price.

### Refuted, and the refutation is about the METRIC rather than about the knob

Three values, four cases each, Burst off throughout:

| DecaySeconds | volcano@1234 | volcano@8675309 | weathergirl@1234 | weathergirl@8675309 | total |
|---|---:|---:|---:|---:|---:|
| **0.75** (shipped) | 2 | 1 | 3 | 3 | **9** |
| 1.0 | 4 | 3 | 3 | - | >=10 |
| 1.5 | 1 | 5 | 2 | 1 | **9** |

**Non-monotone on both volcano seeds** - 2, 4, 1 and 1, 3, 5 - across a single parameter moved in one
direction. Nothing that responds like that is responding to the parameter. The incumbent 0.75 is
tied-best, so the knob was already at its measured optimum and the "six runs at 3, then a 2" that
made 1.5 look promising was one chaotic trajectory, not an effect.

**The real finding is the noise floor.** A corpus run is deterministic by construction - same build
plus same seed gives the same number, so repeats are worthless and the only axis is SEEDS. With
three, a level's hit count moves by 1-3 under changes that are provably neutral (the ULP shift from
Burst did exactly that), and there is no way to tell a real 1-2 hit improvement from a different
trajectory.

**So single-run tuning has reached its limit, and some earlier conclusions in this log inherit that
caveat** - anything whose whole evidence was one seed moving by one or two. The ones that stand are
the ones with a MECHANISM visible in the trace rather than only a count: the two-cycle at volcano
frame 7032 (four ticks alternating between two positions), the camera term's -181 clearance, the
plateau of sixty identical ticks. A number that only moved is not the same as a defect that was seen.

**What it would take to keep tuning honestly**: more seeds in `BotCorpus.Seeds` - eight or ten rather
than three - at roughly nine minutes per level per seed with Burst off, or about one minute with it
on. That is the prerequisite for the next tuning pass, not another guess at a parameter.
