# Pre-release structural analysis

> **Status:** closed, recorded 2026-09-11: all eight items answered - four built, four settled as
> decisions. Nothing here is waiting to be started.

**CLOSED - all eight items are answered, and each section's own first line says how.** Four were
built (§2 modification field ids, §3 forward compatibility, §4 prefab virtualization, §7 surrogate-
safe text), four were settled as decisions rather than changes (§1 the sampling rate stays, §5 gamma
stays, §6 purity stays with the reactive shape reserved, §8 the random bands moved and are pinned).
Three of the four builds turned out to be sitting on a live bug rather than a latent risk - an int
override that never applied, a prefab copy one frame late, a mask character that could never render.
Nothing here is waiting to be started; what each one deliberately left undone is written into its own
section, and the per-subject records are the `*_HISTORY.md` files it names.

It began as feasibility with no code written. The question asked: **which decisions in this project
are still open, are structural rather than additive, and stop being changeable once the game ships.**

The filter used, and it excludes most of the backlog:

- A new field, a new enum case, a new polymorphic variant, a new setting - **out**. Those are a
  `[ModelGeneration]` bump and a migrator, and Rule 11 makes them free until release and cheap after.
- A change that alters **what an already-authored level means, how it plays, or whether an older
  client can read it at all** - **in**. Those cannot be migrated, because the thing that would have
  to change is not the file.

Two changes of that class already landed this week: the frame origin moving to 1
(`FRAME_ORIGIN_HISTORY.md`) and per-domain generations replacing the old version field
(`Docs/Plans/VERSIONS_PLAN_COMPLETED.md`). What follows is the rest of that list, ranked by how irreversible it is
after release rather than by how much work it is.

---

## 1. The simulation has no fixed step, and the collision pass is a point sample

**SETTLED - the rate stays, and all three cures are rejected.** Collision is sampled once per
rendered frame while content is authored at the level's own `Fps`, so a device rendering below that
rate never tests part of the level at all: `BuildIdsJob` asks `Frame2Id.Query(Data.Frame)` for one
whole frame number and `ProcessFrame` picks that number once per rendered frame, so at 20 fps
against a 60 fps level two level frames in three do not exist. A `FrameSpan` of `Duration = 1` is
legal authored data, and such an object reaches the player with probability
`rendered fps / level fps`. Collision stays consistent with the picture - a skipped object is not
drawn either, so nothing hits out of nowhere - and the loss is always in the direction of *easier*.

**Accepted rather than repaired, because all four things it forecloses turned out not to be project
goals.** Replays are a recording of `RunData`, not a re-simulation (~16 bytes a frame, ~170 KB for
three minutes; the only thing such a replay cannot survive is an edit to the level it was taken on).
Leaderboards are not planned. Multiplayer is local co-op replicating STATE rather than input, and
`MULTIPLAYER_PLAN.md` never assumed lockstep. Fairness across platforms is real but points the other
way: a weaker device loses content and therefore plays an easier level, which for a project whose
phones are first-class is leniency rather than injustice. **More fps means more accurate collision**
is the rule here - a property to state, not a defect to close.

**A fixed step could not have delivered determinism anyway.** `FloatPrecision.Low` +
`FloatMode.Fast` sits on the whole frame-building path - `BuildIdsJob`, `BuildInstancesJob`,
`BuildCameraJob`, `BuildPlayerJob`, `BuildInstancesParentingJob` - and on the narrowphase and both
bots. `AvatarMovement` is managed SDK code and is reproducible; the SCENE it is tested against is
not. A fixed step would therefore have bought a deterministic avatar against non-deterministic
geometry, and restoring the rest means taking `FloatMode.Fast` off the path it is there to speed up.

**And it would have cost the one thing the player holds.** Content is continuous in time already -
`FrameMath.GetLerpT` interpolates by SECONDS between keyframes, the frame number only locating the
neighbours - so content stays smooth at any step, and the only thing a fixed step makes stepped is
the avatar. Interpolating its pose costs one step of input latency; extrapolating it snaps on every
change of direction, and a dash IS a change of direction at 50 u/s from a standstill. There is also
nothing to repair in the movement itself: `AvatarMovement.Step` is `targetSpeed * deltaTime` plus a
snap onto the target - linear in dt, with exponential smoothing only in the LOOK (`RotateLerpSpeed`,
the squish, the eyes). **The avatar's position is already frame-rate invariant.**

**A swept hitbox buys nothing in the shipped balance.** `DashInvulnerabilityTime` 0.2 > `DashTime`
0.15 and `InInvulnerability` zeroes the radius, so the narrowphase does not run for the whole of a
dash - tunnelling at 50 u/s costs nothing, because there is nothing there to hit. The knockback is
covered from the other side by `DamageTimeout` = 1 s. That leaves walking: 10 u/s is 0.167 u per
frame at 60 fps against a hitbox 0.4 u across, so the step exceeds the hitbox only below **25 fps**.
That threshold is independent of avatar size - `GetSpeedScale` scales speed by size and the radius is
proportional to it - but the authored `Speed` track scales speed alone and has no maximum, which
moves it. §13's *"tunnels past thin content"* was measured on the REJECTED balance where the i-frames
were shortened to 0.15, not on what shipped.

**A collision catch-up buys accuracy in the wrong place.** Re-running `BuildGeometry` plus the
narrowphase over skipped level frames is exactly what `WarmBake.VerifyFrame` already does offline,
and in a running game it engages only when the renderer is below the level's rate - i.e. only on the
device that cannot pay for it. At 20 fps against a 60 fps level it adds two frame builds on top of a
frame that is already late, so the rate drops further and three frames are skipped instead of two.
Capping it switches the guarantee off exactly where it was wanted.

**Two smaller properties, written down so they are not "fixed" later.** The narrowphase always tests
the circle `UpdateOverlap` stored at the END of the previous tick, so a position from frame N-1 meets
geometry from frame N - up to 0.83 u of dash against a 0.2 u radius - and `WarmBake` reproduces that
offset deliberately, because without it the verifier disagreed with the run in both directions. And
`CollisionCircleShapeJob` early-outs on `HitCounter` with an `Interlocked` claim, so WHICH of two
simultaneous colliders supplies `CollisionPoint` - and therefore which way the knockback throws - is
the thread scheduler's answer.

**What is left of this item belongs elsewhere.** A count of the level frames a run never simulated
(`GameStatisticsService` already tracks `frameLevel` and `AddSimulatedFrames`, so the difference is
free) is what turns "no damage" into an honest claim. And a validation warning on a span short enough
to be missed catches the authoring mistake where it is cheap - in the editor, at no runtime cost.

What follows is the question as it was asked.

**The state today.** `PlayerService.ProcessTime` advances the level clock as
`timeLevel += Time.deltaTime * speedModifier`, and `PlayerService` ticks the avatar as an ordinary
`ITickable` on that same raw delta - `MOVEMENT_HISTORY.md` §10 states it outright: *"no fixed step
anywhere in the avatar path"*. Collision follows: an invulnerable frame is expressed by sizing the
collider to zero, so whether a hit happens is decided by **whether a rendered frame landed inside the
window**, not by whether the window was open.

**What that already cost, measured, in this repo.** §10's own table: at 20 fps 7.9% of dash cycles
contained no touchable sample at all, at 15 fps 42.7%, at 6 fps 100% - dash spam was literal
immunity on a throttling phone, and *"nothing reported it, because a run that takes no damage looks
exactly like a run played well."* §13 records the other half: at 37.5 u/s one 60 fps frame covers 0.6
world units, so the avatar **tunnels past thin content**. Both were treated symptomatically -
`ExposedSinceDash` counts samples instead of seconds, `DashCooldown` was widened - and §10 says why
the root was left alone: *"fixed-stepping the avatar was rejected as the right answer to a different,
much larger question."*

**Why this is the largest item on the list.** Level content is already a pure function of the frame
(the whole `Build*Job` chain rebuilds from the timeline every frame). The avatar is the only stateful
half, and it is the half that runs on wall-clock. That single fact forecloses four things at once:

- **Replays.** There is no run to record, because the same inputs at a different frame rate produce a
  different run. The bot corpus works only because `Time.captureDeltaTime` pins the delta
  (`Docs/Bots/README.md`) - i.e. determinism exists exactly where a fixed step was faked.
- **Verified leaderboards**, and with them most of what the planned osu!-style website is for. A
  score from a 144 Hz desktop and a score from a throttling phone are not the same measurement.
- **Netcode.** `MULTIPLAYER_PLAN.md` assumes an avatar lifecycle driven by messages; a variable-rate
  local sim has nothing to reconcile against.
- **Fairness across the two first-class platforms**, which is the project's stated differentiator.
  A mobile frame rate is not a graphics setting here, it is a difficulty setting.

**Why it cannot wait.** Fixing it changes how every existing level plays - that is the same category
as §13's one-constant balance change, which the repo already treats as *"settled before release
rather than after"*, only much wider. After release it additionally invalidates every record and
every player's muscle memory.

**Shape of the change.** A fixed simulation tick (the level's own `Fps` is the obvious candidate,
since the timeline is already frame-addressed and `FrameSpan`/keyframes count in exactly those units;
a fixed 120 Hz sub-step is the alternative if 60 proves too coarse for the dash), with the avatar
step, the input sample and the narrowphase inside it, and rendering interpolated between ticks.
Content evaluation needs no change at all - it is already exact at any frame.

**What it costs now.** Re-tuning the movement constants once (§2 forbids exposing them, not moving
them), re-baselining the bot corpus (§13 already accepts this cost for far less), and a spiral-of-
death guard on the tick loop. `WarmBake.StepReplay` and `AvatarController.UpdateAvatar` are already
the two consumers that must agree, so the seam exists.

**What it costs later.** Everything above, permanently.

---

## 2. `ModificationKey.Path` is a JSON key spelling stored in level files

**BUILT - `MODIFICATION_FIELD_IDS_HISTORY.md`.** A stable numeric field id, banded by declaring type
in one flat append-only space, written by hand at the member and enforced by a generator; the address
becomes `(ObjectId, Field, Index)` and the whole reflective path apparatus goes with the string. Two
things this section did not know, both found while designing it and **both since confirmed by test**:
**three of the twenty-eight live paths fail to resolve** (`Active`, `Layer` and `Pivot` record the
long `Names` spelling where the model declares the short one - five sites), and an **int override
never applies at all**, while an enum and an id stop applying once they have been through the
serializer, because `Modification.Value`'s widening defeats `Apply`'s own type check. So this is not
format hygiene ahead of a rename - the failure §2 predicted has already happened, without a rename,
and per-instance prefab overrides are substantially broken today.

**The state today.** A prefab override is addressed by `(template-inner ObjectId, string Path)`, the
path being dotted/indexed JSON property names - `"pos[0].v"` - resolved by reflection through
`[JsonProperty]` at read time (`Models/Primitives/ModificationKey.cs`,
`Services/ModificationService.cs`). `IDENTIFIERS.md` already names it: *"This is the most fragile
address in the format - more so than any id"*, and *"The realistic long-term risk to this format is
not the id types. It is `ModificationKey.Path`."*

**Why it is structural.** `NAMING.md` explicitly permits renaming a key. Doing so silently voids
every override written against the old spelling in every file on disk, and `ModificationService`
answers an unresolvable path with `null`/`false` - no throw, no validation finding, no log. So the
format's own naming rule and its override system contradict each other, and the contradiction is
resolvable only while no file exists that anyone cares about.

**Shape of the change.** Give every overridable member a **stable numeric field id**, assigned
append-only and emitted by `ModelGenerator` alongside the codecs it already writes (the generator
already refuses a member it cannot encode - `BHS1003` - so it is the right place to refuse an
unregistered id too). A path becomes a short int sequence rather than a string: renaming a wire key
then costs nothing, the override survives, and the path shrinks in both wire forms. The alternative -
declaring overridable members' `[JsonProperty]` names frozen and checking it in an analyzer - is
cheaper and buys strictly less: it freezes exactly the keys `NAMING.md` most wants free.

**Why not later.** Both options are additive to the *code*, but the stored form changes; and after
release the failure has already happened invisibly in files this project cannot see.

---

## 3. There is no forward compatibility of any kind

**BUILT - `FORWARD_COMPATIBILITY_HISTORY.md`.** The answer taken is degrade rather than refuse, under
one guarantee: a file opens, with no unhandled exception, and every loss is reported. The
preserved-unknowns bucket below was costed and rejected - it protects only the case the plan's
`min_generation` warning prevents. Two things this section did not know: an unknown type tag is 18
converters and the generator's own dispatchers rather than one, and `.blob` had no BACKWARD
compatibility either (every generated root read `generation != N` as a throw). Both are closed;
`min_generation` ships in `LevelMeta`, and the backward half is exact wherever a migration chain
exists. What follows is the question as it was asked.

Three separate mechanisms, all of which fail closed, and all of which stop being changeable the
moment a client is in a player's hands:

- **Unknown members are dropped.** No `[JsonExtensionData]` anywhere in the model tree (the only one
  in the repo is `Interop/AfterBeat/Models/ABNode.cs`). This is currently *relied on* - the post-
  processing colour change deliberately used it to shed a fourth channel with no migration. The other
  side of it is data loss: an older client, or a third-party tool built on the open SDK, that opens a
  newer level and saves it **silently destroys everything it did not understand**.
- **An unknown object type throws.** `ObjectConverter.GetType` ends in
  `throw new ArgumentOutOfRangeException`, so one object of a future type fails the whole level load,
  not that object.
- **A future generation throws.** `VersionedTypeRegistry.Resolve` →
  `NotSupportedException("Unsupported generation N for domain 'X'")`. Correct as a refusal; but it is
  a technical exception, not a statement a store page or a website can act on.

**Why this is a release-shaped decision and not an engineering one.** The project ships an open SDK,
a folder-is-a-level portability promise, and eventually a website that hands levels between clients
of different versions. Every one of those distributes a file across a version gap by design. The
policy for that gap is a permanent property of the format.

**Three decisions to take, in order of cost:**

1. **A preserved-unknowns bucket per aggregate root.** Trivial in JSON; in `.blob` it needs a
   length-prefixed unknown-chunk region - which is cheap *now*, because the blob codec is generated
   for all 203 models by `ModelGenerator` and can grow the region in one place, and impossible later,
   because the byte layout would change under files already written.
2. **Degrade rather than refuse, per element.** An unknown `ObjectType` becomes a plain inert
   `RectObject` (or is skipped) and is reported as a graph finding; the level still opens. Weigh
   against §2's own principle that a half-migrated document is worse than a refusal - the answer
   differs for a *whole domain* (refuse) and for *one object* (degrade).
3. **A minimum-client statement in `LevelMeta`.** Already the file a browser reads without opening
   the level, already denormalising `LevelDuration` for exactly this reason.

---

## 4. Prefab placements are flattened into the file, permanently

**BUILT - `PREFAB_VIRTUALIZATION_HISTORY.md`**, which carries the before/after measurement and the
one-frame materializer bug the work uncovered. Measured, and the question below was answered the way
it feared rather than hoped: copies are **13% of volcano's bytes but 62-82% of the other four corpus
levels'**, with one template placed 340 times, and gzip does not absorb it. A placement now keeps
`pfid` + `ids` + `mod` and writes none of its copies; the expansion happens at load. JSON stays
the default format deliberately (a level a person can read and repair by hand), which is what made
the change worth making at all - `Blob` is already 7.7-10.3x faster at 0.34-0.41x the size and is
each author's own choice. What follows is the question as it was asked.

**The state today.** `Core/Services/PrefabMaterializer.cs`, in its own header: *"Placing (or editing)
a prefab instance writes real, permanent, positively-id'd copies of the referenced Prefab template's
objects directly into the hosting scope ... there is no load-time resolution step anywhere, only
these edit-time operations."* A placement of a 300-object template writes 300 ordinary objects into
`GameLevel.Objects`, plus the `ObjectIds` remap table, plus the `Modifications` dictionary.

**What it buys, and it is real.** Every other system - selection, hierarchy, timeline, `LevelState`,
the job pipeline - sees ordinary objects and needs no special case at all. No load-time cost, no
runtime indirection on the hot path.

**What it costs.** The file grows with (placements × template size) rather than with placements, and
so does the parse, the `LevelState` build and the per-frame instance count. `IDENTIFIERS.md` measured
`level.json` at 14.55 MB on volcano and spent a whole document establishing that id types are worth
at most 6% of that; template duplication is a lever an order of magnitude larger on any level that
uses prefabs the way an "engine, not a game" expects. It is also the reason the override system has
to exist in the shape it does - `ObjectIds` + `Modifications` + `Resync` are all machinery for
keeping a copy behaving like a reference.

**The alternative.** Placements stay virtual in the file and are expanded at load, into exactly the
same flat `Objects` map the runtime sees today - the flattening moves from save time to load time.
The editor keeps materializing for editing; the file keeps the placement.

**Why now.** The file's shape changes, and the choice is between two shapes only one of which can be
the released one. Worth a measurement before committing: build a level with heavy prefab reuse and
compare its `level.json` and its peak `FrameCapacities` against the same content authored flat. If
duplication turns out to be under a few percent on realistic content, record that and close the
question forever.

---

## 5. The project renders in Gamma colour space, and nothing says why

**SETTLED - `COLOR_SPACE_HISTORY.md`.** Gamma stays, now as a decision with its evidence written
down, and the pipeline was audited end to end for anything disagreeing with it (one no-op
inconsistency found and fixed). What follows is the question as it was asked.

`ProjectSettings/ProjectSettings.asset:49` - `m_ActiveColorSpace: 0`. No document in `Docs/` or
`Assets/Code` mentions colour space at all, so this reads as a default that was never revisited
rather than a decision (Unity 6's URP templates ship Linear).

**Why it belongs on this list.** Every authored colour, every alpha blend between overlapping
bullets, every post-processing result and every theme matrix means something different in the two
spaces. Switching after content exists changes how every level looks - and unlike a balance constant,
it cannot be re-tuned per level. It is also the one item here that is a single field flip plus a
visual pass, so the cost is entirely in *when*.

Adjacent, already decided and consistent with either answer: HDR off everywhere, MSAA, no TAA
(root `CLAUDE.md`).

---

## 6. "A level is a pure function of the frame" is an unwritten architectural promise

**SETTLED - `TRIGGER_SYSTEM_ANALYSIS.md`.** The second of the two answers below was taken: the shape
is reserved rather than the door closed. Purity holds for the released format, and a reactive layer
is post-release work on a generation bump, designed closer to *Geometry Dash*'s visual nodes than to
PA's modifier lists. That file carries what such a session needs - what the four dependent systems
(both bots, scrubbing, checkpoints) cost in numbers, the observation that most GD-style triggers are
not reactive at all once a timeline exists, five design options with their price per system, and the
four questions to settle before any of it. What follows is the question as it was asked.

Nothing in the model can react to the player. There is no trigger, condition, or modifier concept
anywhere under `Models/` - `PlayerEvents` is three keyframed `List<BoolKey>` tracks, and every
`Build*Job` derives the frame's state from the timeline alone.

**This is load-bearing, not incidental.** It is what makes editor scrubbing instant, checkpoint
rewind exact, and - most of all - what makes the reflex bot's lookahead possible at all: it
simulates *future frames* of level content, which is only defined if content does not depend on what
the player did.

**Why it is a decision rather than a fact.** The project's stated goal is more functionality than
*Project Arrhythmia* and *Just Shapes & Beats* combined, and PA's modifiers/triggers are exactly the
reactive layer this excludes. `MODDING_ANALYSIS.md` settles *executable* mods (tier 3 "ruinous"), but
data-driven reactivity is a different question and is not answered anywhere.

**Two ways to close it, and the point is to close it:**

- **Declare purity permanent** - write it into the root `CLAUDE.md` invariants beside the frame
  convention, so no future feature erodes it one exception at a time. This is the cheap answer and
  probably the right one.
- **Reserve the shape now** - if reactivity is ever wanted, it has to be a deterministic per-frame
  state machine whose state is a function of (frame, seed, input history) and is rewindable at a
  checkpoint, with the bot lookahead given a defined answer for it. Retrofitting that after release
  breaks bots, seek, editor preview and checkpoints simultaneously.

---

## 7. Text is indexed in UTF-16 code units

**BUILT - answer (1), and the mask went further than the analysis expected.** Every cut now happens
on a character boundary: `TextComposeJob` steps by character while both counts stay code-unit counts,
`SurrogateUtils` (SDK) is the single implementation every truncation site shares, and
`FontCharacterService` accumulates code points so no surrogate half can reach a `level.json` at all.
The mask was NOT frozen BMP-only as recommended below - the same iteration serves it, so a hidden
character is replaced by one whole mask character and an astral mask simply works; a BMP mask draws
exactly the character it used to, so no existing level changes by one pixel. What did not change is
the quantization: `keep` and `hidden` are still a fraction of the code-unit length, so a combining
mark is still its own index, exactly as option (2) below is declined for.

**Two of the three things this section originally asserted turned out to be wrong.** Shaping is NOT
foreclosed - the vendored UniText shapes with HarfBuzz *after* this job hands it characters, so
ligatures, BiDi and colour emoji already work for any text the two effects leave alone. The mask was
not "sometimes wrong" either: before this, a non-BMP mask character could never render at all. What
follows is what was found.

**The state today, in six places.** `TextComposeJob` resolves both effects over `char`:
`hidden = floor(appearing * length + 0.5)` and `keep = floor(fillment * length + 0.5)`, `length`
being `SourceLengths[i]` - a count of UTF-16 code units; `Keep`/`IsHidden` are predicates over a
code-unit index; a hidden character is replaced by `mask[...] % maskLength`, **one** code unit out of
a mask itself capped at `TextRules.MaxAppearingMask` = 16 code units. Three more truncate on the same
unit: `TextsProvider.CopyInto` clamps a string to `ValueRules.MaxGameString` (1024),
`RuleStringMaxAttribute.FixInternal` repairs with `Substring(0, MaxLength)`, and `RuleIStringMax`
with `[..MaxLength]`. The sixth is advisory: `FontCharacterService` accumulates into a
`SortedSet<char>` capped at `TextRules.MaxFontBufferSize` = 512 code units, so a non-BMP level warms
surrogate halves - harmless, since an unwarmed glyph still rasterizes on demand, but useless.

**What it actually does, worked.** `"👍👍👍"` is six code units. `Appearing` 0.5 gives `hidden = 3`,
so `Forward` hides indices 3-5: the low half of the second pair, then the whole third pair. The
second emoji reaches UniText as an unpaired high surrogate followed by a mask character - and UniText
answers an unpaired surrogate with `U+FFFD`, consuming one unit (`UnicodeData`), so the failure mode
is a replacement box, never a crash or a garbled buffer. Combining sequences split the same way and
are the case with no invalid character in it at all: `"e" + U+0301` is two units, so an `Appearing`
of 0.5 masks the base letter and leaves the acute stranded on the `X`. `ToCenter` is the worst of the
four fills, because it writes its two kept ends PACKED - a split pair's surviving half lands against
whatever the other end begins with.

**Shaping is not foreclosed, and nothing here has to change for it.** UniText carries full OpenType
shaping through HarfBuzz (`Shaper`), UAX #29 grapheme breaking (`GraphemeBreaker`, plus a Burst
kernel `UniTextGraphemeBurst` covering Indic conjuncts, emoji ZWJ sequences and regional-indicator
pairing), BiDi, per-script line-break dictionaries for CJK/Thai/Khmer/Lao/Myanmar and a colour-emoji
backend; Arabic and Hebrew faces ship in its defaults. All of it runs downstream of `TextComposeJob`,
which only rewrites a `char[]` slot and reports a length. So *"per-character composition in a Burst
job forecloses it by construction"* was wrong twice over: composition does not shape, and the job
being Burst is not what bounds any of this.

**Measured, on the corpus.** 997 text objects across four of the five levels (quaternions has none),
130 487 authored characters, 3 149 of them non-ASCII - and **every one of those is BMP**: 2 933
`U+25CF BLACK CIRCLE`, 160 `U+2588 FULL BLOCK`, then a scatter of CJK ideographs and geometric
shapes. **Zero non-BMP code points, zero combining marks, zero localized text objects, and zero
`fill`/`appr` tracks authored at all**; every mask is the default `"X"`. The defect is latent rather
than live, and the unit is still free to change.

**How structural it really is, which is less than this section claimed.** No key, no value and no
model member moves: `Fillment` is a FRACTION, and a fraction is already invariant to the string's
length - that is exactly what lets one track drive a `StringLocalized` whose languages differ in
length. Changing the unit changes the QUANTIZATION, not the meaning: it moves which frame shows how
much, and only on a string whose cluster count differs from its code-unit count. Today that is no
string in the corpus. After release it is a visible change to any level using either effect on
non-BMP or combining text, and it cannot be migrated, because the thing that would have to change is
the renderer rather than the file. That is the whole of its claim on this list.

**Three answers, priced.**

1. **Surrogate-safe boundaries only.** Never let a fill or a mask split a pair: a high surrogate and
   its low half are kept or hidden together, and a hidden pair emits ONE mask character instead of
   two. The predicates stay code-unit indexed, the counts stay code-unit counts, and the test is pure
   arithmetic over `0xD800..0xDFFF` - Burst-clean, no table, no Unicode version to track. It closes
   every invalid-character case and leaves combining marks quantized exactly as they are now.
2. **Full UAX #29 clustering.** Correct for combining marks, ZWJ emoji, flags and Indic - and the
   cost is a Unicode table inside the game plus a Unicode version to keep current. UniText already
   has that table AND a Burst kernel over it, but both are `internal` to `LightSide.UniText` (its
   `InternalsVisibleTo` names only its own editor and test assemblies), so this means either a public
   API asked for upstream or a second copy of the tables here. **Not worth it on its own evidence**:
   everything it adds over (1) is quantization, and no corpus string carries a combining mark.
3. **Hand both effects to UniText.** `RevealModifier` (`unit = TextUnit.Cluster`, a percentage
   frontier, `collapse` deciding whether hidden text leaves the layout) is `Fillment`, and
   `ScrambleModifier` (`progress`, `phase`, `charset`) is `Appearing` - both grapheme-correct by
   construction, and `TextComposeJob` disappears entirely. What it costs is every property this
   project chose deliberately: the four `TextFillDirection`s (UniText reveals in text order only),
   the three `TextAppearingMode`s, and addressed randomness - `ScrambleModifier` draws from its own
   `HashNoise(cluster, step, 7)` and churns with `phase`, where this engine's draw is pinned at
   `FrameRules.NoFrame` precisely so the hidden set is a property of the OBJECT rather than noise.
   Its `charset` is documented BMP-only as well, so it does not even fix the mask. Rejected - but
   worth knowing it is there, and worth reading before any future text effect is written by hand.

**The mask looked like a separate, smaller decision, and the build folded it in instead.** The
analysis read it as unfixable under any of the three answers - a character picked one code unit at a
time out of a 16-code-unit field - and proposed freezing it BMP-only with a validation finding. That
was a miscount of what (1) costs: the mask is walked by the same iteration as the text, so picking a
whole character out of it is the same branch again, and a mask with an astral character in it now
works rather than being refused. No new rule, no new message key, no localization pass, no Roslyn
rebuild - all of which the BMP-only route would have needed. The only thing the mask still cannot do
is carry more than `TextRules.MaxAppearingMask` code units, which is the field's size rather than a
Unicode question.

**What was built, and what holds it.**

- `BH.SDK.Utils.SurrogateUtils` - `IsLead`/`IsTrail`/`IsPair`/`ClampLength`/`Truncate`, the one
  implementation of "where may this be cut". Burst-callable (plain `char` arithmetic), so the job
  shares it rather than restating it.
- `TextComposeJob` steps by CHARACTER: every predicate is asked about the lead code unit's index and
  the whole character follows that answer, so **a new `TextFillDirection` or `TextAppearingMode`
  inherits the guarantee without knowing it exists**. A hidden character costs one whole mask
  character. Writes are bounded by `Output.SlotLength` rather than by the source length, because an
  astral mask is the one path that can make the output longer than its input.
- `TextsProvider.CopyInto`, `RuleStringMax.Fix` and `RuleIStringMax.Fix` all clamp through
  `SurrogateUtils`, so no truncation site can end inside a character whatever the ceiling becomes.
  A fourth was found on review and joined them: `RawValueCodec.Truncate`, which cuts a Raw row's
  preview text. It writes nothing, so its damage was cosmetic and therefore the kind nobody reports.
- `FontCharacterService` accumulates `SortedSet<int>` code points, and its cap counts code units with
  a character taken whole or not at all - a hint written into `level.json` can no longer carry a
  surrogate that pairs with nothing.
- Tests: five new fixtures in `TextComposeJobTests` (the pair kept whole, one mask character per
  hidden character, an astral mask, the `ToCenter` packed split, and one enumerating **every**
  direction × mode × fill × appearing × mask that asserts no lone surrogate ever reaches the output),
  eleven in `SurrogateUtilsTests` (including every ceiling over a mixed string, so the guarantee is
  independent of `MaxGameString`), six truncation/atlas fixtures across the rule and font suites, and
  one in `RawValueCodecTests` for the fourth site.
  Verified after the fact at every difficulty: **2 183** across `BH.SDK.Tests` +
  `BH.SDK.UnityExtensions.Tests` and **4 353** across the nine project assemblies, 0 failures, plus
  **2 068** under `dotnet test` with no Unity anywhere.

**Still open, deliberately.** Combining marks, ZWJ sequences, flags and Indic conjuncts remain
quantized per code unit - option (2), declined on the evidence above. If it is ever wanted, it is
additive: a `TextUnit` choice on the track, defaulting to what ships now, so no existing level moves.

---

## 8. `RandomTracks` bands overlap, and the constants are append-only after release

**SETTLED.** The player band moved to `0x0701-0x0703` (audio was there first, so the player band was
the one that broke append-only), the band allocation is written into the file's own header, and
`Core.Tests`' `RandomTracksTests` now fails on any repeated track id - including the computed effect
band growing into its neighbour. No corpus re-baseline was needed: no level in `TestLevels/BotCorpus`
draws a random value on any player track. What follows is the question as it was asked.

`Core/Utils/RandomTracks.cs` - `Player_Size = 0x0401` / `Player_Speed = 0x0402` collide numerically
with `Audio_Volume = 0x0401` / `Audio_StereoPan = 0x0402`, in a file whose own header says the bands
*"are spaced so a whole family can grow without colliding with the next one"* and that the constants
are **append-only** because renumbering one *"silently reshuffles every random value on it in every
existing level."*

**Not currently a live defect**, and the reason is an accident: a player track draws from
`RandomSource.Global` (layer 0, start frame 0) while an audio track draws from
`ForTrack(seed, audioLayer, startFrame)`, and a `FrameSpan` start is never below
`FrameRules.MinFrame` = 1. So the full keys differ today by the start frame alone. Give an audio
track a level-global source, or any future feature a frame-0 anchor, and two unrelated tracks start
drawing identical numbers with nothing to report.

Renumbering the player band (or the audio one) into its own free range costs one edit and one corpus
re-baseline **now**, and is frozen forever the day a level ships.

---

## Considered and deliberately left out

Each of these is a real gap; none survives the filter at the top of this file, because each is a new
member or a new setting and therefore a generation bump.

| Gap | Why it is out |
|---|---|
| No authored difficulty on `LevelMeta` | New field. `RunProfile` (lives/speed/checkpoints/bot) already makes difficulty contextual, so the interesting part is the *scale*, and a scale can be added with the field |
| No audio-offset / latency calibration in `UserSettings.Audio` | New setting. Matters far less here than in a note-hitting game - collisions are visual - and Android output latency is a device property, not a format one |
| `"txid":0` written 9 351 times on volcano | Writer-side default skipping, and the only item on this list that is still worth doing. Measured in `IDENTIFIERS.md` as worth more than any id change, needs no migration, so it is free at any time. It was 12 029 before §4 - virtualizing the placements took a quarter of them out of the file without touching the writer |
| No player profiles / cloud saves | `GameStatistics` is device-wide and keyed by nothing; a profile id is a new field plus a merge rule |
| No custom easing curves | `EaseType` is a byte enum with 29 cases; `CurveValue` already exists for colour curves, so `Custom` + a curve is additive |
| Level content signing / content hash | A package-level concern (`ARCHIVE_HISTORY.md`), addable to the envelope whenever a website needs it |

---

## Suggested order

~~1. **§5 colour space**~~ and ~~2. **§8 random bands**~~ are done - see each section's own
SETTLED line.

3. ~~**§3 forward compatibility**~~ - **BUILT**, `FORWARD_COMPATIBILITY_HISTORY.md` carries the
   record. Its step 1 was the one frozen by bytes and was built first, as this line asked.
4. ~~**§2 modification paths**~~ - **BUILT**, `MODIFICATION_FIELD_IDS_HISTORY.md` carries the
   record. It un-froze `NAMING.md`, and it turned out to be a live bug rather than a latent one.
5. ~~**§1 the fixed step**~~ - **SETTLED** as an accepted property rather than a change; the section's
   own line carries the three rejected cures and why. It was ranked first on four consequences, and
   the project turned out to want none of them. What survived it is a statistics counter and a
   validation warning, neither of which is a structural decision.
6. ~~**§4 prefab flattening**~~ and ~~**§6 purity**~~ - both measured and decided. §4 is **BUILT**
   (`PREFAB_VIRTUALIZATION_HISTORY.md`); it did NOT end as "keep what exists", because the
   measurement came back at 62-82% of four levels out of five, and like §2 it turned out to be
   sitting on a live bug - every materialized copy had been one frame late since `bd95692c`. §6 kept
   what exists and reserved the shape instead (`TRIGGER_SYSTEM_ANALYSIS.md`), post-release, on a
   generation bump.
7. ~~**§7 text clustering**~~ - **BUILT**, and it shrank on the way: the corpus carries no non-BMP
   code point, no combining mark and no `fill`/`appr` track at all, the format did not move (a
   fraction is already length-invariant), and shaping was never foreclosed - UniText shapes
   downstream of the job. What shipped is the surrogate-safe boundary pass, shared by the job and the
   truncation sites, and the mask came along for free instead of being frozen BMP-only. The
   quantization it does NOT fix is written into the section above, along with the additive shape a
   future answer to it would take.
