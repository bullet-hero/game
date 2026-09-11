# Pre-release structural analysis

Feasibility, no code written. The question asked: **which decisions in this project are still open,
are structural rather than additive, and stop being changeable once the game ships.**

The filter used, and it excludes most of the backlog:

- A new field, a new enum case, a new polymorphic variant, a new setting — **out**. Those are a
  `[ModelGeneration]` bump and a migrator, and Rule 11 makes them free until release and cheap after.
- A change that alters **what an already-authored level means, how it plays, or whether an older
  client can read it at all** — **in**. Those cannot be migrated, because the thing that would have
  to change is not the file.

Two changes of that class already landed this week: the frame origin moving to 1
(`FRAME_ORIGIN_HISTORY.md`) and per-domain generations replacing the old version field
(`VERSIONS_HISTORY.md`). What follows is the rest of that list, ranked by how irreversible it is
after release rather than by how much work it is.

---

## 1. The simulation has no fixed step, and the collision pass is a point sample

**The state today.** `PlayerService.ProcessTime` advances the level clock as
`timeLevel += Time.deltaTime * speedModifier`, and `PlayerService` ticks the avatar as an ordinary
`ITickable` on that same raw delta — `MOVEMENT_HISTORY.md` §10 states it outright: *"no fixed step
anywhere in the avatar path"*. Collision follows: an invulnerable frame is expressed by sizing the
collider to zero, so whether a hit happens is decided by **whether a rendered frame landed inside the
window**, not by whether the window was open.

**What that already cost, measured, in this repo.** §10's own table: at 20 fps 7.9% of dash cycles
contained no touchable sample at all, at 15 fps 42.7%, at 6 fps 100% — dash spam was literal
immunity on a throttling phone, and *"nothing reported it, because a run that takes no damage looks
exactly like a run played well."* §13 records the other half: at 37.5 u/s one 60 fps frame covers 0.6
world units, so the avatar **tunnels past thin content**. Both were treated symptomatically —
`ExposedSinceDash` counts samples instead of seconds, `DashCooldown` was widened — and §10 says why
the root was left alone: *"fixed-stepping the avatar was rejected as the right answer to a different,
much larger question."*

**Why this is the largest item on the list.** Level content is already a pure function of the frame
(the whole `Build*Job` chain rebuilds from the timeline every frame). The avatar is the only stateful
half, and it is the half that runs on wall-clock. That single fact forecloses four things at once:

- **Replays.** There is no run to record, because the same inputs at a different frame rate produce a
  different run. The bot corpus works only because `Time.captureDeltaTime` pins the delta
  (`Docs/Bots/README.md`) — i.e. determinism exists exactly where a fixed step was faked.
- **Verified leaderboards**, and with them most of what the planned osu!-style website is for. A
  score from a 144 Hz desktop and a score from a throttling phone are not the same measurement.
- **Netcode.** `MULTIPLAYER_PLAN.md` assumes an avatar lifecycle driven by messages; a variable-rate
  local sim has nothing to reconcile against.
- **Fairness across the two first-class platforms**, which is the project's stated differentiator.
  A mobile frame rate is not a graphics setting here, it is a difficulty setting.

**Why it cannot wait.** Fixing it changes how every existing level plays — that is the same category
as §13's one-constant balance change, which the repo already treats as *"settled before release
rather than after"*, only much wider. After release it additionally invalidates every record and
every player's muscle memory.

**Shape of the change.** A fixed simulation tick (the level's own `Fps` is the obvious candidate,
since the timeline is already frame-addressed and `FrameSpan`/keyframes count in exactly those units;
a fixed 120 Hz sub-step is the alternative if 60 proves too coarse for the dash), with the avatar
step, the input sample and the narrowphase inside it, and rendering interpolated between ticks.
Content evaluation needs no change at all — it is already exact at any frame.

**What it costs now.** Re-tuning the movement constants once (§2 forbids exposing them, not moving
them), re-baselining the bot corpus (§13 already accepts this cost for far less), and a spiral-of-
death guard on the tick loop. `WarmBake.StepReplay` and `AvatarController.UpdateAvatar` are already
the two consumers that must agree, so the seam exists.

**What it costs later.** Everything above, permanently.

---

## 2. `ModificationKey.Path` is a JSON key spelling stored in level files

**BUILT — `MODIFICATION_FIELD_IDS_HISTORY.md`.** A stable numeric field id, banded by declaring type
in one flat append-only space, written by hand at the member and enforced by a generator; the address
becomes `(ObjectId, Field, Index)` and the whole reflective path apparatus goes with the string. Two
things this section did not know, both found while designing it and **both since confirmed by test**:
**three of the twenty-eight live paths fail to resolve** (`Active`, `Layer` and `Pivot` record the
long `Names` spelling where the model declares the short one — five sites), and an **int override
never applies at all**, while an enum and an id stop applying once they have been through the
serializer, because `Modification.Value`'s widening defeats `Apply`'s own type check. So this is not
format hygiene ahead of a rename — the failure §2 predicted has already happened, without a rename,
and per-instance prefab overrides are substantially broken today.

**The state today.** A prefab override is addressed by `(template-inner ObjectId, string Path)`, the
path being dotted/indexed JSON property names — `"pos[0].v"` — resolved by reflection through
`[JsonProperty]` at read time (`Models/Primitives/ModificationKey.cs`,
`Services/ModificationService.cs`). `IDENTIFIERS.md` already names it: *"This is the most fragile
address in the format — more so than any id"*, and *"The realistic long-term risk to this format is
not the id types. It is `ModificationKey.Path`."*

**Why it is structural.** `NAMING.md` explicitly permits renaming a key. Doing so silently voids
every override written against the old spelling in every file on disk, and `ModificationService`
answers an unresolvable path with `null`/`false` — no throw, no validation finding, no log. So the
format's own naming rule and its override system contradict each other, and the contradiction is
resolvable only while no file exists that anyone cares about.

**Shape of the change.** Give every overridable member a **stable numeric field id**, assigned
append-only and emitted by `ModelGenerator` alongside the codecs it already writes (the generator
already refuses a member it cannot encode — `BHS1003` — so it is the right place to refuse an
unregistered id too). A path becomes a short int sequence rather than a string: renaming a wire key
then costs nothing, the override survives, and the path shrinks in both wire forms. The alternative —
declaring overridable members' `[JsonProperty]` names frozen and checking it in an analyzer — is
cheaper and buys strictly less: it freezes exactly the keys `NAMING.md` most wants free.

**Why not later.** Both options are additive to the *code*, but the stored form changes; and after
release the failure has already happened invisibly in files this project cannot see.

---

## 3. There is no forward compatibility of any kind

**BUILT — `FORWARD_COMPATIBILITY_HISTORY.md`.** The answer taken is degrade rather than refuse, under
one guarantee: a file opens, with no unhandled exception, and every loss is reported. The
preserved-unknowns bucket below was costed and rejected — it protects only the case the plan's
`min_generation` warning prevents. Two things this section did not know: an unknown type tag is 18
converters and the generator's own dispatchers rather than one, and `.blob` had no BACKWARD
compatibility either (every generated root read `generation != N` as a throw). Both are closed;
`min_generation` ships in `LevelMeta`, and the backward half is exact wherever a migration chain
exists. What follows is the question as it was asked.

Three separate mechanisms, all of which fail closed, and all of which stop being changeable the
moment a client is in a player's hands:

- **Unknown members are dropped.** No `[JsonExtensionData]` anywhere in the model tree (the only one
  in the repo is `Interop/AfterBeat/Models/ABNode.cs`). This is currently *relied on* — the post-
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
   length-prefixed unknown-chunk region — which is cheap *now*, because the blob codec is generated
   for all 203 models by `ModelGenerator` and can grow the region in one place, and impossible later,
   because the byte layout would change under files already written.
2. **Degrade rather than refuse, per element.** An unknown `ObjectType` becomes a plain inert
   `RectObject` (or is skipped) and is reported as a graph finding; the level still opens. Weigh
   against §2's own principle that a half-migrated document is worse than a refusal — the answer
   differs for a *whole domain* (refuse) and for *one object* (degrade).
3. **A minimum-client statement in `LevelMeta`.** Already the file a browser reads without opening
   the level, already denormalising `LevelDuration` for exactly this reason.

---

## 4. Prefab placements are flattened into the file, permanently

**The state today.** `Core/Services/PrefabMaterializer.cs`, in its own header: *"Placing (or editing)
a prefab instance writes real, permanent, positively-id'd copies of the referenced Prefab template's
objects directly into the hosting scope ... there is no load-time resolution step anywhere, only
these edit-time operations."* A placement of a 300-object template writes 300 ordinary objects into
`GameLevel.Objects`, plus the `ObjectIds` remap table, plus the `Modifications` dictionary.

**What it buys, and it is real.** Every other system — selection, hierarchy, timeline, `LevelState`,
the job pipeline — sees ordinary objects and needs no special case at all. No load-time cost, no
runtime indirection on the hot path.

**What it costs.** The file grows with (placements × template size) rather than with placements, and
so does the parse, the `LevelState` build and the per-frame instance count. `IDENTIFIERS.md` measured
`level.json` at 14.55 MB on volcano and spent a whole document establishing that id types are worth
at most 6% of that; template duplication is a lever an order of magnitude larger on any level that
uses prefabs the way an "engine, not a game" expects. It is also the reason the override system has
to exist in the shape it does — `ObjectIds` + `Modifications` + `Resync` are all machinery for
keeping a copy behaving like a reference.

**The alternative.** Placements stay virtual in the file and are expanded at load, into exactly the
same flat `Objects` map the runtime sees today — the flattening moves from save time to load time.
The editor keeps materializing for editing; the file keeps the placement.

**Why now.** The file's shape changes, and the choice is between two shapes only one of which can be
the released one. Worth a measurement before committing: build a level with heavy prefab reuse and
compare its `level.json` and its peak `FrameCapacities` against the same content authored flat. If
duplication turns out to be under a few percent on realistic content, record that and close the
question forever.

---

## 5. The project renders in Gamma colour space, and nothing says why

**SETTLED — `COLOR_SPACE_HISTORY.md`.** Gamma stays, now as a decision with its evidence written
down, and the pipeline was audited end to end for anything disagreeing with it (one no-op
inconsistency found and fixed). What follows is the question as it was asked.

`ProjectSettings/ProjectSettings.asset:49` — `m_ActiveColorSpace: 0`. No document in `Docs/` or
`Assets/Code` mentions colour space at all, so this reads as a default that was never revisited
rather than a decision (Unity 6's URP templates ship Linear).

**Why it belongs on this list.** Every authored colour, every alpha blend between overlapping
bullets, every post-processing result and every theme matrix means something different in the two
spaces. Switching after content exists changes how every level looks — and unlike a balance constant,
it cannot be re-tuned per level. It is also the one item here that is a single field flip plus a
visual pass, so the cost is entirely in *when*.

Adjacent, already decided and consistent with either answer: HDR off everywhere, MSAA, no TAA
(root `CLAUDE.md`).

---

## 6. "A level is a pure function of the frame" is an unwritten architectural promise

Nothing in the model can react to the player. There is no trigger, condition, or modifier concept
anywhere under `Models/` — `PlayerEvents` is three keyframed `List<BoolKey>` tracks, and every
`Build*Job` derives the frame's state from the timeline alone.

**This is load-bearing, not incidental.** It is what makes editor scrubbing instant, checkpoint
rewind exact, and — most of all — what makes the reflex bot's lookahead possible at all: it
simulates *future frames* of level content, which is only defined if content does not depend on what
the player did.

**Why it is a decision rather than a fact.** The project's stated goal is more functionality than
*Project Arrhythmia* and *Just Shapes & Beats* combined, and PA's modifiers/triggers are exactly the
reactive layer this excludes. `MODDING_ANALYSIS.md` settles *executable* mods (tier 3 "ruinous"), but
data-driven reactivity is a different question and is not answered anywhere.

**Two ways to close it, and the point is to close it:**

- **Declare purity permanent** — write it into the root `CLAUDE.md` invariants beside the frame
  convention, so no future feature erodes it one exception at a time. This is the cheap answer and
  probably the right one.
- **Reserve the shape now** — if reactivity is ever wanted, it has to be a deterministic per-frame
  state machine whose state is a function of (frame, seed, input history) and is rewindable at a
  checkpoint, with the bot lookahead given a defined answer for it. Retrofitting that after release
  breaks bots, seek, editor preview and checkpoints simultaneously.

---

## 7. Text is indexed in UTF-16 code units

`TextComposeJob` works over `PagedSlotView<char>`: `Fillments` (how much is written) and `Appearings`
(what hides behind `AppearingMask`) resolve to counts and per-index draws over `char`s.

**Consequences.** A surrogate pair (any emoji) is two indices, so a fill can stop between its halves
and the mask can replace one half — producing an invalid pair rather than a glyph. Combining marks
and Indic/Arabic clusters split the same way. CJK is unaffected (BMP, one unit per glyph), so the
Chinese-store target is safe; user-authored text with emoji is not.

**Why it is structural.** `Fillments` is an authored `[0,1]` value resolved *against the length of the
string*. Changing the unit from code unit to grapheme cluster changes what an existing level shows at
a given keyframe value. The same choice also decides whether text shaping (ligatures, RTL) can ever
exist here — per-character composition in a Burst job forecloses it by construction.

Cheapest honest answer, if full clustering is not wanted: keep `char` indexing but make the fill and
the mask **cluster-aware at the boundary only** (never split a surrogate pair or a combining
sequence), and write down that shaping is out of scope permanently.

---

## 8. `RandomTracks` bands overlap, and the constants are append-only after release

**SETTLED.** The player band moved to `0x0701-0x0703` (audio was there first, so the player band was
the one that broke append-only), the band allocation is written into the file's own header, and
`Core.Tests`' `RandomTracksTests` now fails on any repeated track id — including the computed effect
band growing into its neighbour. No corpus re-baseline was needed: no level in `TestLevels/BotCorpus`
draws a random value on any player track. What follows is the question as it was asked.

`Core/Utils/RandomTracks.cs` — `Player_Size = 0x0401` / `Player_Speed = 0x0402` collide numerically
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
| No audio-offset / latency calibration in `UserSettings.Audio` | New setting. Matters far less here than in a note-hitting game — collisions are visual — and Android output latency is a device property, not a format one |
| `"txid":0` written 12 029 times on volcano (108 KB) | Writer-side default skipping. Measured in `IDENTIFIERS.md` as worth more than any id change, needs no migration, so it is free at any time |
| No player profiles / cloud saves | `GameStatistics` is device-wide and keyed by nothing; a profile id is a new field plus a merge rule |
| No custom easing curves | `EaseType` is a byte enum with 29 cases; `CurveValue` already exists for colour curves, so `Custom` + a curve is additive |
| Level content signing / content hash | A package-level concern (`PACKAGE_HISTORY.md`), addable to the envelope whenever a website needs it |

---

## Suggested order

~~1. **§5 colour space**~~ and ~~2. **§8 random bands**~~ are done — see each section's own
SETTLED line.

3. ~~**§3 forward compatibility**~~ — designed, `FORWARD_COMPATIBILITY_HISTORY.md` carries the steps.
   Its step 1 is the only one frozen by bytes and should be built first.
4. ~~**§2 modification paths**~~ — **BUILT**, `MODIFICATION_FIELD_IDS_HISTORY.md` carries the
   record. It un-froze `NAMING.md`, and it turned out to be a live bug rather than a latent one.
5. **§1 the fixed step** — the largest, and the only one whose absence quietly decides what the game
   *is* on a phone. Everything the website is for depends on it.
6. **§4 prefab flattening** and **§6 purity** — measure, then decide and write the answer down; both
   may legitimately end as "keep what exists", but neither should end as "was never asked".
7. **§7 text clustering** — smallest of the seven, and the boundary-only version is a day.
