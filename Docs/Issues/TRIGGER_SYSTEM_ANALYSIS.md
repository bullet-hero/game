# Trigger system - design context and options

> **Status:** context and options; NOT a plan, no decision taken and no code implied. Waits for a
> post-release generation bump, which is the author's call.

**Not a plan.** No decision is taken here and no code is implied. This is the context a future design
session needs, plus the design space as it looks today, so that session starts from what is already
known instead of rediscovering it.

**When.** After release, on a generation bump - the author's call, stated when
`PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §6 was settled. Rule 11 (no migrations before release) is what
makes waiting free: until then the format may simply break, and after release a bump plus a migrator
is the ordinary cost of a new member.

**Shape the author has in mind.** Closer to *Geometry Dash* - visual nodes - than to *Project
Arrhythmia*'s modifier lists. That is a UI shape, not yet a semantics, and the two decisions are
independent: what the nodes MEAN is the hard half and is what this file is about.

---

## 1. What "purity" is today, and what is standing on it

A level is a **pure function of (frame, seed)**. Nothing under `Models/` reads the player. Influence
runs one way only: `PlayerEvents` lets the level resize the avatar, slow it, take its controls and
turn its collision off, and there is no channel back.

Four things are built directly on that, and all four break together, not one at a time:

| What | Why it needs purity | Measured |
|---|---|---|
| Warm bot | bakes the WHOLE level before play, plans a route by DP over it, then verifies that route through the real narrowphase | verify is 57-61% of a bake on volcano; the bake walks every frame of the level |
| Reflex bot | builds FUTURE frames into a scratch state and steers against them | `RingSlots` 30 over `HorizonSeconds` 1.5 |
| Editor scrubbing | any frame is built from scratch, so the playhead is instant and paused preview works | `LevelPlayer.Simulate` rebuilds from the timeline every frame |
| Checkpoint rewind | going back means rebuilding the frame, not undoing anything | `GameCycleService` + `PlayerService` |

A fifth, weaker one: statistics and bot corpus results are comparable between clients only while a
level means the same thing everywhere.

**`MODDING_ANALYSIS.md` §5 has already closed the executable half** of this question - a script hook
inside `LevelPlayer.Simulate` is refused: non-Burstable (measured 40x on the bot rasterizer), it
breaks the determinism the corpus depends on, and it makes statistics incomparable. So whatever a
trigger system turns out to be, **it is data the engine interprets, never code the level ships.**

---

## 2. What already exists and is NOT reactivity

A design session should not re-invent these, and should not mistake them for precedent either.

- **`PlayerEvents`** - three keyframed `List<BoolKey>` tracks plus size/speed. Level → player, on the
  timeline. Pure.
- **Inframe objects** - the avatar, the cursor. They live in `LevelState` without being in the
  timeline (`InframeIds` in `BuildIdsJob`), so "a runtime object that is not authored content"
  already has a mechanism. They are not level content and nothing in a level can address them.
- **Addressed randomness** - a random value is `Hash(seed, frame, layer, span start, track, channel)`
  with no generator state (root `CLAUDE.md`). This is the model for how a future stateful-looking
  feature should be built: **address it, do not accumulate it.**
- **Checkpoints** - the run rewinds, the level does not. Content is rebuilt from the timeline.
- **`Modifications`** on prefab placements - per-instance overrides resolved at edit time, not a
  runtime condition.

---

## 3. The observation that should shape the design

**Most of what GD triggers do is not reactive at all - it only looks reactive because GD has no
timeline.** In Geometry Dash the player moves at constant speed, so a trigger placed at X position
fires at a known TIME; "when the player reaches here" and "at second 12.4" are the same statement.
Move, alpha, toggle, colour, pulse, rotate, follow, spawn, shake - all of them are, in this project's
terms, ordinary keyframed tracks addressed by group instead of by object.

*(This is GD as generally understood, from a distance. Verify it against the actual game before
building on it - the corpus of what 2.2 triggers really do is not in this repo.)*

What genuinely cannot be expressed on a timeline is the short list:

- collision / proximity to the player,
- counters and state that persist across time (item IDs, "has the player collected N"),
- anything branching on a past player action (death, damage, a completed section).

So the first design question is not "how do we add reactivity" - it is **how much of the wanted
feature is reachable without any**, and the answer is probably "most of it".

There is a second prize hiding there: a group/node layer that is pure would also shrink files. A
level that says "these 300 objects move together, thus" instead of writing 300 objects' worth of
keyframes is the same lever `PREFAB_VIRTUALIZATION_HISTORY.md` pulls for placements.

---

## 4. Three classes, and only the middle one is a real question

- **Class A - authoring-time composition.** Nodes evaluate in the editor and bake into ordinary
  keyframes. Zero runtime, zero risk, purity untouched, bots and scrub unaffected.
  `MODDING_ANALYSIS.md` tier B (scripted generators over a managed VM) is the same idea from the
  modding side, and the SDK already carries generators (`gen_level_afterbeat`, `mod_span_fit`).
- **Class B - runtime evaluation that is still a pure function of (frame, seed).** Nodes evaluated
  per frame instead of baked. Purity holds by construction - every consumer above keeps working,
  because "build frame N from scratch" is still defined. Costs a per-frame evaluation on the hot path
  and an answer to "is this Burstable".
- **Class C - reactive, a function of (frame, seed, player history).** The only class that breaks
  anything, and the only one that buys collision triggers and counters.

A design can take A, or A+B, or all three. **The mistake to avoid is taking C by accident** - one
innocent "if the player is inside this area" node turns a class-B system into a class-C one, and the
four systems in §1 have no answer prepared.

---

## 5. Design options

Each is stated with what it costs the four systems in §1, because that is the axis that actually
decides.

### D1 - Groups and timeline triggers, baked (class A)

Objects carry a group id; a "trigger" is an authored event at a frame that targets a group. The
editor bakes the result into ordinary per-object keyframes at save time.

- File: shrinks (one statement instead of N objects' keyframes), but only until it is baked - the
  baked form is what ships.
- Bots / scrub / checkpoints: unaffected, they never see it.
- Cost: an editor feature, a bake step, and an "unbake" problem - once baked, the author's intent is
  gone unless the source is stored alongside the result.

### D2 - Groups and timeline triggers, evaluated live (class B)

Same authored shape, not baked: the frame build resolves group targets per frame.

- File: stays small permanently; this is where the size prize really lands.
- Bots / scrub / checkpoints: unaffected in PRINCIPLE (still a function of the frame), but every one
  of them now pays the evaluation - the warm bake walks every frame of the level, so a per-frame node
  graph is walked tens of thousands of times per bake.
- Cost: the evaluation must be cheap and ideally Burstable, which constrains the node language hard
  (no allocations, no polymorphic dispatch, fixed-size state). This is the real engineering.

### D3 - Node graph as an expression language over (frame, seed) (class B, stricter)

Nodes are pure expressions - time, beat, index, hash, easing, arithmetic - feeding object properties,
with no mutation and no ordering between nodes.

- The strictest and the safest: it is provably a function of the frame, so nothing above needs a new
  answer, and it is the shape most likely to survive Burst.
- Buys: procedural motion, parametric patterns, per-instance variation - the bulk of what "engine,
  not a game" means.
- Does not buy: anything that reads a past state, including simple counters.

### D4 - Reactive state machine, addressed rather than accumulated (class C, disciplined)

If reactivity is genuinely wanted, this is the only shape compatible with what exists: state is a
function of (frame, seed, input history) with a **defined answer for each of the four**:

- warm bot: refuses to bake a level that uses it, and says so;
- reflex bot: falls back to the live-frame profile - this already exists, `MenuArena` forces
  `RingSlots` 1 and no lookahead at all;
- editor scrub: shows the default state for reactive objects, and says that it is doing so;
- checkpoint: reactive state resets to its initial value on rewind, because anything else means
  storing a snapshot per checkpoint.

Only a level that actually uses reactivity pays these; every other level keeps today's properties in
full. The cost is not the mechanism - it is the discipline of writing all four answers BEFORE the
first reactive node exists.

### D5 - Reactivity confined to presentation

Reactive nodes may drive only what cannot affect the outcome: colours, effects, text. Tempting
because it sounds cheap, and it is the one option to be suspicious of - a collider that stays on the
timeline while its art reacts means the picture stops telling the player where the hitbox is, which
is the defect `AVATAR_HUD_HISTORY.md` spent a whole document removing. Include it in the space; do
not start from it.

---

## 6. What a design session should settle first, in order

1. **What is actually wanted**, as a list of concrete level moments an author cannot author today.
   Not "triggers like GD" - the five or ten things. §3 predicts most of them land in class A/B.
2. **Where the group concept lives in the model.** A group id on `RectObject` is a new field, hence a
   generation bump; whether groups are a flat id space or a hierarchy decides everything downstream.
3. **Whether evaluation is baked or live** (D1 vs D2/D3) - this is the decision that sets the file
   format, and it cannot be deferred past the first prototype.
4. **Whether class C is in scope at all.** If yes, D4's four answers are part of the design, not a
   follow-up.
5. **Burst compatibility of the evaluator**, if it is live. `LevelPlayer.Simulate` is Burst jobs over
   fixed archetypes and the root `CLAUDE.md` already refuses per-feature lines in it.
6. **What the visual node editor is, separately.** UI Toolkit, in-game, and it is a large piece of
   work on its own - do not let the UI shape decide the semantics.

---

## 7. Things already known to be wrong

- **A script hook in the per-frame path.** Refused, with reasons, in `MODDING_ANALYSIS.md` §5.
- **Accumulating state in a generator.** The randomness design exists precisely to avoid it - address
  a value, do not carry it forward, or the level stops playing the same way twice.
- **Letting one exception in "just for this node".** This is what `PRE_RELEASE_STRUCTURAL_ANALYSIS.md`
  §6 is guarding against, and the reason the invariant is written down rather than assumed.
- **Designing the nodes before the semantics.** A node graph whose meaning is decided by what the UI
  made easy is how PA's modifier list became the thing this project set out to beat.

---

## 8. Where to read next

- `PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §6 - the invariant and why it is load-bearing.
- `MODDING_ANALYSIS.md` §5 and §6 - what may never be modded, and tier B (scripted generators), which
  is class A by another name.
- `Docs/Bots/WARM_BOT.md`, `Docs/Bots/REFLEX_BOT.md` - what the two bots actually do with the future,
  in numbers.
- Root `CLAUDE.md`, "Randomness is addressed, not drawn" - the template for stateless design here.
- `Docs/NAMING.md` - before any new key reaches the format.
