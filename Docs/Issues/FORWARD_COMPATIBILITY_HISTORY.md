# Forward compatibility

> **Status:** built and shipped; recorded 2026-09-11. Closes `PRE_RELEASE_STRUCTURAL_ANALYSIS.md`
> section 3. **The degrade-on-NEWER half was replaced by refusal on 2026-09-23** - see the closing
> note at the end; the degrade-on-older and the report are unchanged.

**BUILT.** Closes `PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §3. What follows is the design as it was
taken, with one section added at the end - "Four things the build changed" - for the places where
writing it against the real code moved the answer.

The short version of what the format does now lives in
`Assets/Plugins/BH.SDK/Docs/VERSIONING.md`, which is where a reader looking for the rule
should go; this file is why the rule is what it is.

## The guarantee, stated once

**A file opens. There is no unhandled exception and no stack trace, whatever the file claims to be.**

That is the whole promise. Preserving data is explicitly **not** promised: a domain may arrive as
constructor defaults, an object may arrive as an inert rectangle, and a level may end up holding
almost nothing. What is promised beside the opening is that **every one of those losses is
reported** - to the console the author already has open, to the level card, and to a confirmation
before the file is opened at all.

This is the Minecraft position and it is chosen deliberately: warn first, then open with no
guarantees, rather than refuse. `DataVersion` is the same marker as §5's `min_generation` below.

**It reverses a past decision, and the reversal is narrower than it looks.** Refusing an unknown
generation replaced a read that `Skip()`ed the tag and let the payload arrive as defaults **in
silence** - measured in `Assets/Plugins/BH.SDK/Docs/VERSIONING.md`: a nested `LevelSettings`
written at generation 0 read back `fps=60` through the generated codec and `fps=61` through the
reflective one, the same file answering twice, and the quiet answer was the default path. What comes
back is the tolerant read. What does **not** come back is the silence, and what must not come back is
the divergence: **both codec stacks must degrade to the same value**, or `useGeneratedCodecs` stops
being a switch that changes nothing.

## Backward compatibility is the other direction, and it is the one that must be exact

| Direction | Meaning | Policy |
|---|---|---|
| **Backward** | a new build reads an OLD file | must work, and should be **exact** - this is what migrations are for |
| **Forward** | an old build reads a NEW file | best effort under the guarantee above; loss permitted |

**Two findings, both about backward compatibility, both currently unmet:**

1. **`.blob` has no backward compatibility at all today.** Every generated root reads
   `if (generation != N) throw new BlobFormatException(...)` - exact equality, not "N or older". The
   first time any domain takes generation 2, every `.blob` written at generation 1 becomes
   unreadable. It is vacuous right now (all 20 domains sit at `ModelGenerations.Release` = 1 and
   Rule 11 forbids bumping before release), which is exactly why it has never been noticed.
2. **A nested domain cannot migrate in either format** - `JsonModels.ReadEnveloped` has a bare
   `JsonReader` and no serializer, and a snapshot class is not a generated model, so there is no
   codec to read one with.

Both have **one lever**: making the frozen snapshots under `Versions/V<n>/` carry `[GenerateModel]`
too. Then `VersionedTypeRegistry.Resolve` hands back a type that has its own generated JSON *and*
blob codec, `ReadEnveloped` needs no serializer, and migration works nested and binary at once.

**This plan builds it - §7.** The earlier draft left it as a gate on the grounds that `Versions/V0`
is a scaffold and a mechanism written against a scaffold is proved by the thing that proves nothing.
That reasoning is wrong about which half is being proved: the *migrations* are what a scaffold cannot
validate, and none are being written here. The *mechanism* - resolve a generation to a type, read
that type with its own generated codec, walk the chain - is fully exercised by V0, because V0 has a
registered snapshot and a registered migrator for five domains and `SerializationTests
.TestLevelV0Migration` already runs the JSON half of it end to end. Building it now is also the only
way it can be built at all without cost: after release the first bump is what NEEDS it, and a
mechanism written under that deadline is written against a live migration rather than a scaffold.

---

## 1. Domain generations - migrate where a chain exists, degrade where it does not

**This supersedes the A3 wording the plan was approved under.** A3 said "nested domains never
migrate, only degrade", and that was a consequence of `ReadEnveloped` having no way to read a
snapshot - which §7 removes. The rule that replaces it is one sentence and holds in both formats and
at both levels:

> **A known generation migrates. An unknown one degrades.** Degradation is the fallback, never the
> only behaviour.

"Known" means `VersionedTypeRegistry` resolves the generation to a snapshot type **and** the
migration chain from it is complete. That is the whole of the backward direction, and it is exact.
Everything else is the forward direction and is lossy by design.

| Site | Today | After |
|---|---|---|
| `VersionedTypeRegistry.Resolve(domain, generation)` | `throw new NotSupportedException` | resolves when it can; otherwise returns the domain's CURRENT type and reports the substitution. A sibling `TryResolve` returning `null` is added beside it, for the callers that must branch on the answer rather than be handed a substitute - §7's two read paths are both of those |
| `VersionedTypeRegistry.UpgradeToLatest` - missing step | `throw new NotSupportedException` | stops walking, returns what it has, reports |
| `JsonModels.CheckGeneration` (nested) | `throw new JsonSerializationException` | **migrates** through §7's path when the generation resolves; otherwise reports and reads the payload into today's class by property name |
| `JsonModels.ReadEnveloped` - absent `g` | `throw` | reports; reads the payload as-is |

Reading a payload "by property name into today's class" is what makes the lossy half safe in JSON and
nowhere else: every known key lands, every unknown key is stepped over whole (`reader.Skip()`), and
every key that moved falls to the constructor's value. That is the format's existing tolerance, not
new code.

**The cost that remains, accepted:** a generation nobody has a snapshot for - a file from the future,
or a gap in the ladder - is name-matched, and a member whose meaning moved is silently lost. Nothing
can migrate a shape no build has ever seen; §5's warning is what stands in for it.

## 2. Unknown polymorphic tags - a declared fallback per family (B1)

**19 of the 22 reflective converters** in `Serialization/Converters/CustomTypes/` end in
`throw new ArgumentOutOfRangeException`, and `ModelDispatchers.g.cs` carries **90** `is not a known`
throw sites across its JSON and blob dispatchers. All of them become a substitution plus a report.

**The fallback is the family's LOWEST tag**, and it is a fallback rather than an invention because
every family already puts its plain literal form there: `FloatType.Value` → `FloatValue`,
`ObjectType.RectObject` → `RectObject`, `LicenseType.NoSpecified` → `NoSpecifiedLicense`. The tag
itself is already read off the model (`ModelSpecFactory.ResolveTypeTag` reads the constant
`GetModelType()` returns), so the generator can derive the fallback with nothing new declared.

**The generator REFUSES rather than degrades, as it does everywhere else**: a family whose lowest tag
names a type it cannot construct is a `BHS` diagnostic naming the family, not a silently missing
fallback.

Two consequences worth stating before they are met:

- **An unknown OBJECT is a visible hole** - one rectangle missing from the screen. The inert
  `RectObject` is preferred to skipping the entry, because it keeps the object's children parented
  where they were; skipping orphans them, and `BuildInstancesJob` answers an orphan by not drawing
  it at all.
- **An unknown VALUE is invisible** - a position track that fell to its default looks like a level
  that was authored that way. This is why §4's report is not optional decoration.

## 3. `.blob` - degrade at domain granularity, for zero bytes and zero speed

Nothing is added to the format. A root already writes `domain (string) + generation (int) +
length (int) + content`, so the framing that makes this safe is already paid for, at all 20 roots.

| Case | Today | After |
|---|---|---|
| root's generation is newer than this build's | `throw BlobFormatException` | **skip the whole root by its declared length**, leave the model at constructor defaults, report |
| root's generation is older, and a migration chain exists | `throw` | **migrate** - §7 gives the snapshot its own blob codec, so this is a read and a chain walk, not a reflective detour |
| root's generation is older, no chain | `throw` | skip by length, report |
| content read is SHORTER than declared | `throw` | skip to `contentStart + length`, report - a future build appended members |
| content read is LONGER than declared | `throw` | **stays a throw.** This is damage, not a version |

Reading cost: the comparison that is already there. A level from the future opens with, say,
`GameLevel` empty but `LevelSettings`, `AudioLevel` and `LevelResources` intact if their own
generations did not move.

**Two rules the format takes on, both free now and frozen at release:**

1. **Member order in the blob is append-only.** A new member is written LAST. The generator writes
   members in declaration order, so inserting one in the middle makes every trailing byte mean
   something else and the short-content case above stops being recoverable.
2. **A domain's generation rises for a new polymorphic variant too**, not only for a shape change -
   a new `ObjectType`, a new `FloatType`, a new licence form. `VERSIONING.md`'s "Changing a domain's
   shape" currently says shape only. In JSON an unknown tag is survivable because the payload is
   skippable; in the blob it is not, because a positional format has no length to skip by. This rule
   is the only thing that closes that, and without it the guarantee at the top of this file does not
   hold for `.blob`.

**The limit, named rather than papered over:** `BlobFormat.Generation` is the byte codec's own
version - it moved once, 1 → 2, and was later reset to 1 alongside the magic's `BHBL` → `BHBO`
move; it seeds the payload hash. If it moves again there
is nothing to degrade toward and the file is unreadable whole. No design makes "it opens" true there;
what the plan promises for that case is a sentence instead of a stack trace.

## 4. Where the reports go (D1)

A `[ThreadStatic]` ambient collector - `SerializationReport.Current?.Add(...)`.

- **No signature changes.** The generated codecs hold a bare reader and nothing else, which is what
  `IJsonModel` is built around and what makes them fast; a report parameter would take that
  apart for a field that is null in every ordinary read.
- **Zero cost when nothing collects** - one null check per degradation, and degradations are the rare
  path by construction.
- **Thread-safe by shape**, which the SDK needs anyway: it is BCL-only and aimed at running as a
  server DLL, where two reads are concurrent by default.

One entry carries: which domain, which member or tag, what was substituted, and where in the tree.
Three consumers:

| Consumer | What it shows |
|---|---|
| `UserLogger` | the author sees every substitution in the console already open in the editor |
| `LevelMetaInfo` → the level card | a badge, beside the lock `PathUtils.IsLevelProtected` already draws |
| the confirmation before opening | "made in a newer version, may open incorrectly, saving may lose data" |

## 5. `min_generation` in `LevelMeta` - the warning that costs no read

`metadata.json` is its own file and its own aggregate, and the browser already reads it per level
without touching `level.json` (`LevelLoaderService.LoadMetaInfo`). One key is added, holding the
highest model generation any domain in this level uses - computed at save from the registry, never
typed by hand.

```json
{"g": 1, "v": {"level_id": "561d771d-…", …, "duration": 316.583344, "min_generation": 1}}
```

**Read `Docs/NAMING.md` before settling the key** (Rule 10). `LevelMeta` holds one instance per file
and its neighbours are full words (`duration`, `age_rating`, `content_descriptors`), so a full word
is what the rule asks for; composing it from the existing `Names` fragments would give `min_g`, which
is the register for a key that appears thousands of times.

How it runs, end to end:

1. A build whose `GameLevel` moved to generation 2 saves a level: `"g": 2` inside `level.json`,
   `"min_generation": 2` in the metadata.
2. An older build scans the folder. `LoadMetaInfo` reads **metadata only** - the 13 MB `level.json`
   is not touched - and sees `2 > 1`.
3. The card draws normally: name, author, cover and duration are all in the metadata. It carries a
   "newer version" badge.
4. Opening it asks for confirmation, then opens it degraded under §§1-3.
5. Without the key, step 2 does not exist: the player presses Play, the game reads 13 MB and lands in
   `VersionedTypeRegistry.Resolve` - after the wait, with no card and no sentence.

**It has to ship in the FIRST released client.** The key is additive and can be added at any time;
what cannot be added later is a shipped client that knows to look at it.

**BOTH SIDES ASK `LevelGenerations.Required()`, and that symmetry is the point.** The writer stamps
it; `LevelMetaInfo.NewerThanThisBuild` compares against it. The reading side first compared against
`ModelGenerations.Current` instead, which is the maximum across EVERY domain - `UserSettings`,
`ClipboardData`, the statistics files - none of which a level contains. The two agree as long as a
generation is assigned forward and never reused, so nothing would ever have gone wrong; the objection
is that "nothing goes wrong" would have been resting on a rule stated in a different file, while
`LevelGenerations` exists precisely to say that `Current` is the wrong number for this question. The
answer is cached in a `static readonly` - it comes from attributes on loaded types and cannot change
while the process runs, which is also what makes it affordable to ask once per level card.
`Core.Tests`' `LevelMetaInfoNewerTests` pins the boundary, and its header says plainly what such a
test can and cannot catch while the two numbers are still equal.

## 6. Saving a degraded level takes a backup first (R3)

Degrade plus save destroys the original: the reader dropped what it did not understand and the writer
writes what is left. Minecraft answers this by backing the world up, and the machinery is already
here - `AutosaveService`, `LevelBackupsView`, `EditorService.RestoreBackupAsync`.

A level opened degraded is **marked** for the session. The first save of a marked level takes a
backup before writing, whatever the autosave timer thinks, and says so. Saving is not blocked and no
"save as" is forced: the author asked for a format that opens, and a format that opens but cannot be
saved is a read-only viewer.

## 7. Snapshots become generated models - the backward direction, built

This is the half that makes backward compatibility exact, and it is one change with three payoffs.

**The change.** Every class under `Versions/V<n>/` becomes
`[GenerateModel] public sealed partial class`, exactly like a live model. It then carries its own
generated JSON and blob codecs, and `VersionedTypeRegistry.Resolve` starts handing back a type that
can read itself with no serializer and no reflection.

**Payoff 1 - `.blob` gains backward compatibility, which it has never had.** The generated root read
stops being an equality check:

```csharp
var domain = reader.ReadString();
var generation = reader.ReadInt();
var length = reader.ReadInt();
if (generation != 1)
{
    var type = VersionedTypeRegistry.TryResolve(domain, generation);
    if (type == null) { reader.Skip(contentStart + length); report(...); return; }   // §3, forward
    var snapshot = (IBinaryModel)Activator.CreateInstance(type);
    snapshot.Read(ref reader);                                                        // its own codec
    Update((PlayerEvents)VersionedTypeRegistry.UpgradeToLatest(domain, snapshot, generation));
    return;
}
```

Three things make this work rather than merely look plausible, and each was checked:

- **`IBinaryModel.Read(ref BlobReader)` is callable through the interface** even though `BlobReader`
  is a `ref struct` - a `ref struct` may be passed by ref to an interface method; what it may not do
  is be captured or boxed, and nothing here does either.
- **Migration produces a different instance, and the generated root reads over `this`.** `Update(src)`
  is already one of the seven bodies the generator writes, and its source is the CURRENT type, which
  is what `UpgradeToLatest` returns. Nothing new is emitted for this.
- **The length field already delimits the snapshot's bytes**, so a snapshot that reads the wrong
  number of them is caught by the same check that catches damage today.

**Payoff 2 - a nested JSON domain migrates.** `ReadEnveloped` needs no `JsonSerializer`, which is the
objection `IJsonModel`'s design raises (it holds a bare reader) and the reason nested migration did not exist:

```csharp
if (generation != expectedGeneration)
{
    var type = VersionedTypeRegistry.TryResolve(domain, generation);
    if (type == null) { report(...); ReadObject(reader, value); }        // §1, lossy half
    else
    {
        var snapshot = (IJsonModel)Activator.CreateInstance(type);
        snapshot.ReadJson(reader);
        value = (T)VersionedTypeRegistry.UpgradeToLatest(domain, snapshot, generation);
    }
}
```

`Activator.CreateInstance` once per out-of-date envelope is free at this scale: envelopes are ~1.4% of
a level's nodes (266 of 19 341 in volcano, `VERSIONING.md`'s own count), and this branch runs only on
the migration path. The ordinary read never reaches it.

**The generated call needs the domain as well as the generation.** Today the generator emits
`ReadEnveloped<PlayerEvents>(reader, 1)`; it becomes `ReadEnveloped<PlayerEvents>(reader,
"PlayerEvents", 1)`. The generator already knows the string - the blob emitter writes the same
literal - so this is a parameter, not a lookup.

**Payoff 3 - the top-level envelope stops being the odd one out.** `VersionedEnvelopeConverter
.ReadPayload` does `serializer.Deserialize(reader, concreteType)` because a snapshot had no codec.
Once it has one, the registered `GeneratedModelConverter` answers for it and all three paths - top
level, nested, blob - resolve, read and migrate through the same mechanism. That is also what keeps
the two codec stacks from disagreeing about a migrated file, which is the failure mode this whole
plan is most exposed to.

### What it costs, and what has to change in `Versions/`

A snapshot stops being free-form. Three conventions in `Versions/README.md` are rewritten by this:

| Convention today | After |
|---|---|
| "Frozen snapshot classes never need the `IModel<T>` boilerplate - plain properties + `[JsonProperty]` is enough" | a snapshot is a `[GenerateModel] sealed partial` class and gets all seven bodies. They are dead weight on a transient type, and that is the price of it having codecs at all |
| a snapshot may hold anything Newtonsoft can deserialize | a snapshot holds only what `ModelGenerator` can encode. `LevelResourcesV0.Resources` - a `Dictionary<int, object>` whose own comment calls it "placeholder data with no correspondence to today's shape" - has to be typed. It maps to nothing, so retyping it costs nothing but keystrokes |
| a nested leaf frozen alongside its container needs no attribute (`AudioLevelV0`) | still needs no `[ModelGeneration]`, but **does** need `[GenerateModel]` - the generator refuses a member type it does not own, so every type reachable from a snapshot is generated or the snapshot does not compile |

The rule that does **not** change, and is the one most easily broken here: a snapshot's property
holding a nested `[ModelGeneration]` value stays typed as that domain's **current** class
(`LevelV0.Settings` is `LevelSettings`, never `LevelSettingsV0`). It composes correctly with the new
path - reading `LevelV0` through its generated codec calls `ReadEnveloped<LevelSettings>`, which
resolves that nested envelope's own generation independently.

### Why V0 is enough to prove it

`Versions/V0` is a scaffold and cannot validate a real migration - but no real migration is being
written here. What is being written is the *mechanism*, and V0 exercises every step of it: five
registered snapshots, five registered migrators, `VersionedTypeRegistryTests` on the registry and
`SerializationTests.TestLevelV0Migration` on the JSON path end to end. What V0 has never had is a
`.blob` half and a nested half, because a snapshot had no blob codec and a nested generation was the
refusal - so what this step buys first is tests that could not previously be written at all. §8.1 is
what V0 becomes once it can carry them.

---

## 8. Tests - the two directions, and V0 promoted from scaffold to fixture

**The suite this plan needs does not exist, and the reason is structural rather than neglect**: every
file the corpus holds sits at one generation and carries no unknown tag, so it has nothing to
disagree about. `VERSIONING.md` records what that cost - a real divergence between the two codec
stacks that *4494 self-consistent tests* could not see. Every fixture below exists to give the suite
something to disagree about.

### 8.1 V0 stops being a scaffold and becomes the migration fixture

`Versions/V0` is described in its own README as "not real shipped format history" and kept only
because it is the one thing that proves the registry and `IMigration` work at all. §7 changes what it
can do: with codecs on the snapshots it stops being a thing the suite *touches* and becomes the thing
the suite *measures migration with*.

What it gains, and none of it is a new snapshot - it is the same five classes reached three more ways:

| Gains | Why it could not exist before |
|---|---|
| **a `.blob` half** | a snapshot had no blob codec, so the format's only migration proof has always been half a proof: `SerializationTests.TestLevelV0Migration` covers JSON and nothing has ever covered binary |
| **a nested half** | `ReadEnveloped` refused a nested generation outright, so a V0 domain inside a V1 container was untestable by construction - it was the refusal |
| **a cross-path identity** | the same V0 bytes through JSON and through `.blob` must migrate to the **same instance**, compared through `Level.Equals` as `BlobCodecTests` and `JsonParityTests` already compare. Two paths agreeing is what a round trip cannot tell you: a codec that writes and reads its own mistakes agrees with itself perfectly |

`MockData` grows a V0 builder beside its current-generation ones, so a V0 fixture is constructed the
same way every other fixture is rather than being a literal in one test.

### 8.2 The future is fabricated from FILES, never from types

Backward has V0. Forward has nothing to point at, and it must stay that way: **a future type the SDK
knows about is not a future type.** So the forward fixtures are bytes, produced by taking a file this
build wrote and making it claim something this build cannot answer.

| Case | How the fixture is made | What it asserts |
|---|---|---|
| unknown generation, JSON | write a level, patch `"g": 1` → the fabricated future number | reads, every name-matched key survived, the substitution was reported |
| unknown generation, `.blob` | same, patching the root header's generation `int` - the header is `string domain, int generation, int length`, so the offset is found by reading it back, not counted by hand | the root is skipped by its length, that domain is default, **its siblings survived**, reported |
| future build appended members, `.blob` | splice N junk bytes into a root's content and patch its `length` to `length + N` | reads, skips to the declared end, reported |
| unknown polymorphic tag, JSON | patch a `ShapeObject`'s tag `1` → the fabricated number | the object is the family's lowest tag, its CHILDREN are still parented to it, reported |
| unknown polymorphic tag, `.blob` | hand-assembled with `BlobWriter` rather than patched - a tag inside a payload has no header to find | same |
| unknown member, JSON | add a key no model declares | stepped over, reported, everything else intact |

**The fabricated number is derived, not written down.** `ModelGenerations.Current + 1000`, with a
`ModelGenerationsTests` case asserting nothing is registered at it. A literal `2` would quietly turn
every forward fixture into a backward one the day a domain takes generation 2 - the tests would still
pass, and they would have stopped testing the thing they were written for.

**A fabricated length is still refused before anything is allocated.** `BlobCodecTests` already pins
that ("a length the file chose that the reader must refuse before allocating anything"), and §3's new
skip-to-declared-end must not undo it: the skip is bounds-checked against the bytes actually
remaining, so a root claiming two billion bytes is damage, not a version.

### 8.3 The matrix

Three paths × two directions, every cell through **both codec stacks**.

| | top-level JSON | nested JSON | `.blob` |
|---|---|---|---|
| **backward** (V0 → V1) | exists (`SerializationTests.TestLevelV0Migration`), gains its parity half | **new** - the case §7 unlocks | **new** - the case §7 unlocks |
| **forward** (fabricated) | new | new | new |

Parity is not a seventh row; it is how every cell is asserted. `JsonParityTests` already has the
exact shape - writing compared byte for byte, reading compared through `Level.Equals` **on bytes
neither path produced** - and that last clause is what makes it the right home for degradation: a
degraded read is by definition a read of bytes neither path would write.

### 8.4 The old tests, and one whose reasoning inverts

"Both new and old mechanisms verified" means the existing fixtures move with the policy rather than
being left to pass for the wrong reason.

| Fixture | What happens to it |
|---|---|
| `VersionedTypeRegistryTests.Resolve_RefusesAnUnknownDomainAndAnUnknownGeneration` | **its rationale inverts, and that has to be written down, not quietly deleted.** Its comment argues both must be refusals "rather than a fallback to the current shape: reading a payload as a type it was not written in is silent corruption" - which was correct, and the word carrying it is *silent*. The test splits: `TryResolve` still answers `null` (the branch §7's read paths take), and `Resolve` falls back **while reporting**, with the comment rewritten to say what changed rather than removed |
| `VersionedTypeRegistryTests.UpgradeToLatest_WalksTheWholeChainAndLeavesTodaysTypeBehind` | unchanged, and it becomes load-bearing: it is the assertion §7's blob path depends on |
| `EnvelopeShapeTests` | its two refusal cases become degradation-plus-report cases. `GenerationZero_IsReadAsAValueRatherThanAsAMissingOne` stays exactly as it is - zero is a real generation and this plan does not touch that |
| `BlobCodecTests` | its "wrong generation" case splits three ways (older-with-a-chain migrates, older-without skips, newer skips), and its truncation sweep stays a throw. The equal/short/long length cases join it |
| `JsonParityTests` | gains the degradation cells of §8.3, and a case asserting the two stacks report the **same** substitutions, not merely produce the same model |
| `ModelContractTests` | gains the snapshots: after §7 they are generated models and must satisfy the same contract every other one does |
| `ModelGenerationsTests` | gains the guard of §8.2 - nothing is registered at the fabricated number |
| `SerializationPerformanceTests` | gains nothing and must not regress: the degradation branches are all off the ordinary path, and if this fixture moves, one of them is not |

### 8.5 Difficulty and where they live

`BH.SDK.Tests`, beside the fixtures they extend. `5_extreme` is in scope without asking - this is SDK
serialization, exactly what those fixtures cover - and a whole-`Level` migration through two formats
is `Extreme` by the measured threshold whatever it looks like. The per-mechanism cases (a registry
lookup, one patched envelope) are `Easy` or `Normal` and must stay out of the slow lane, or the fast
run stops covering the mechanism this plan is made of.

## Order of work, as it was taken

The first step is the only one frozen by bytes. **Every step lands with its own cells of §8.3's
matrix** - a degradation shipped without the fixture that disagrees with it is exactly the shape this
project already paid for once.

| # | Step | Files | Its tests |
|---|---|---|---|
| 1 | Blob: skip-by-length on an unknown generation; short content skips to the declared end; long content still throws; the skip is bounds-checked | `Roslyn/Generators/Model/ModelBlobEmitter.cs` | `BlobCodecTests` - equal/short/long, and the fabricated-generation case of §8.2 |
| 2 | Write the two blob rules (append-only member order; a new variant bumps the generation) into `VERSIONING.md` and `.claude/rules/sdk-format.md` | docs | - |
| 3 | `SerializationReport` - the collector, its entry type, and `UserLogger` as the first consumer | `Serialization/`, `Services.Shared` | its own fixture: a report is collected, is empty on an ordinary read, and costs nothing when nothing collects |
| 4 | Fallback-per-family in both stacks: the 19 reflective converters and the generator's five throw sites | `Serialization/Converters/`, `Roslyn/Generators/Model/ModelGenerator.cs` (lines 263, 287, 332, 358, 379) | the two unknown-tag rows of §8.2, both stacks, plus "the children stay parented" |
| 5 | Generation degradation: `Resolve` + the new `TryResolve`, `UpgradeToLatest`, `CheckGeneration`, `ReadEnveloped` | `Versions/VersionedTypeRegistry.cs`, `Serialization/Json/IJsonModel.cs` | §8.4's split of `Resolve_RefusesAnUnknownDomainAndAnUnknownGeneration`; `EnvelopeShapeTests`' two cases invert |
| 6 | **Snapshots become generated models** - `[GenerateModel] sealed partial` on every class under `Versions/V0/`, `LevelResourcesV0.Resources` retyped, `AudioLevelV0` generated without a generation | `Versions/V0/*.cs` | `ModelContractTests` extends over the snapshots; `MockData` gains its V0 builder |
| 7 | **Backward migration through the generated codecs** - `ReadEnveloped` takes the domain and migrates; the blob root resolves, reads the snapshot and `Update`s from the chain; `ReadPayload` drops its reflective deserialize | `Serialization/Json/IJsonModel.cs`, `Roslyn/Generators/Model/ModelBlobEmitter.cs`, `Roslyn/Generators/Model/ModelJsonEmitter.cs`, `Serialization/Converters/VersionedEnvelopeConverter.cs` | the whole **backward** row of §8.3 - including the two cells that have never existed and the cross-path identity |
| 8 | `min_generation` on `LevelMeta`, computed at save, checked in `LoadMetaInfo`, drawn on the card | `Models/LevelMeta.cs`, `Models/Names.cs`, `Core/Services/LevelLoaderService.cs`, `Services.Shared/Levels/` | `LevelMetaTests` - it is computed rather than typed, and it survives a round trip |
| 9 | The confirmation modal, and R3's backup-before-first-save on a degraded level | `Services.GameEditor`, `Services.Shared` | `Services.GameEditor.Tests` - a marked level takes a backup on its first save and only its first |
| 10 | Rewrite `Versions/README.md`'s three snapshot conventions and `VERSIONING.md`'s "What is still open" section - that option is no longer open, it is what the format does | docs | - |

**Steps 1, 4 and 7 touch `Roslyn/`, so the `roslyn-rebuild` skill runs after each** - analyzers and
generators are a precompiled `.dll`, and Unity keeps running the previous one while every source file
on disk says otherwise.

**Step 6 must land before step 7 and cannot be split from it**: a snapshot with no codec makes step 7
uncompilable, and a snapshot with a codec that nothing calls is dead code. Everything else in the
table is independently shippable.

## What this plan deliberately does not do

- **No preserved-unknowns bucket.** Rejected with its price measured: a `Dictionary<string, JToken>`
  on every one of the 203 generated models, at 8 bytes per model instance - **3.2 MB** on volcano
  (399 205 JSON objects in a 13.88 MB `level.json`) paid on every level whether or not anything is
  unknown, plus the member entering all seven generated bodies (`Copy` must carry it, `Equals` must
  count it, `PrefabMaterializer` must answer for it). It is also **unnecessary under this policy**:
  the bucket only protects a file an old client opens and re-saves, and §5 warns before that happens.
- **No framing on polymorphic values in the blob.** A length prefix per value is +4 bytes on the most
  numerous thing in the file. Rule 2 of §3 is what makes it unnecessary.
- **No migrations.** §7 builds the mechanism that carries one; it writes none, and none are due -
  every domain sits at `ModelGenerations.Release` and Rule 11 forbids bumping before release. The
  first real migration is written against the first real shape change, and now finds the road already
  built rather than being asked to build it under a deadline.
- **No answer for a moved `BlobFormat.Generation`.** §3 names that limit; nothing here changes it.

---

## Four things the build changed

Each was found by reading the code this plan describes. None of them changes what the format
promises; all four change how it is delivered, and the first three were known before a line was
written.

### C1. A blob snapshot is read through `IBinaryEnvelope`, not `IBinaryModel.Read`

§7's payoff-1 snippet calls `snapshot.Read(ref reader)` after the root has already consumed
`domain + generation + length` - but for a `[ModelGeneration]` type the generator emits that framing
INSIDE `Read` itself, so the snapshot would look for a second header. `Serialization/Blob/
IBinaryEnvelope.cs` is the content-only entry point the generated half now implements, delegating to
the `ReadBlob<Name>` helper the generator already wrote.

JSON needed nothing of the kind, and the asymmetry is worth keeping straight: there the envelope is
written by whoever HOLDS the member, so a generated `ReadJson` is already the plain payload reader.

### C2. An unknown polymorphic tag in `.blob` degrades at ROOT granularity

§2 asked all 90 generated throw sites to substitute the family's lowest tag. That is right in JSON
and impossible in `.blob`: the format is positional, so constructing a substitute and reading its
payload desyncs the stream, and the root's own length check throws one frame later with a worse
message.

So both blob dispatchers keep their `default:` throw, and the generated ROOT read catches
`BlobFormatException` instead - resetting the model, skipping to the declared end, and reporting.
This is safe precisely because damage is answered BEFORE the payload is parsed: `BlobFormat.ReadHeader`
checks magic, codec generation, declared length and an xxHash64 of the whole payload, in that order.
A byte that survived all four and then fails to parse is a shape this build does not know.

One catch site covers unknown tags, undefined enum members and every other content-level refusal, at
exactly the granularity §3 promises. Two consequences the fixtures pin:

- Step 4 shrank to the JSON half - the two JSON dispatcher defaults and the 18 reflective converters
  (18, not 19: `FrameSpanConverter` and the three primitive converters carry no discriminator).
- Content read LONGER than declared still throws at the OUTERMOST root, where nothing encloses it.
  One level down it degrades the root AROUND it, which is a real recovery rather than a weakening:
  that root knows where its own content ends, so the reader is put back exactly where it belongs.

### C3. `ReadEnveloped` migrates only when `g` precedes `v`

Migration needs the generation before the payload. Every writer this format has emits `g` first, so
the ordinary case is unaffected. For the exotic `v`-first document the choice was a buffered `JToken`
- which the read path forbids as a rule, `VersionedEnvelopeConverter` being its single documented
exception - or the lossy half. The lossy half was taken: the payload is read by property name into
today's class and the substitution is reported, which is exactly what this plan promises anyway.

### C4. The collector is `AsyncLocal`, and it is opened inside the thread-pool hop

§4 specified `[ThreadStatic]`. The consumer deserializes on the thread pool (`UniTask.RunOnThreadPool`,
because a whole-level read is a second of frozen frame otherwise), so a thread-static collector
opened by the caller would be installed on the thread that does none of the reading and would come
back empty every time. `AsyncLocal` flows into that hop; `FileLoaderService.DeserializePayload` opens
the scope INSIDE the delegate, where the whole thing is synchronous, so it covers exactly the read
and does not leak past it.

That is also why the collector is passed down as an optional parameter rather than opened by
`LevelLoaderService` around its own `await`: an ambient value set before a suspension does not come
back when the continuation restores it.

## Two things it did not build, and why

- **No `BHS1009`.** §2 asked for a diagnostic naming a family whose lowest tag cannot be constructed.
  It is unreachable: every case in a dispatcher is a `[GenerateModel]` type, and a type with no
  parameterless constructor is already `BHS1002`. A diagnostic that can never fire is worse than no
  diagnostic, since the next reader believes something is checked.
- **No badge ICON on the level card.** §5 asked for a sibling of the lock. The card already has a
  WORD slot carrying two exceptional states (`Not subscribed`, `Offline`), and "made by a newer
  build" is the same kind of thing and outranks both - so it took that slot and the UI Toolkit
  markup did not move at all.

## Closing note, 2026-09-23: a newer file is refused

Scope: the FORWARD direction only - a file carrying a generation higher than the build's latest for
its domain. Everything above about older generations, gaps in the ladder, unknown tags, unreadable
`.blob` content and the report still holds.

What this file built for a newer file - read it by property name in JSON, skip the whole root in
`.blob`, skip appended trailing bytes, report each substitution - is gone, replaced by
`NewerGenerationException` thrown at every site that reads a generation, before any fallback
(`Assets/Plugins/BH.SDK/Docs/VERSIONING.md`, "An older generation migrates, a newer one is refused").

Why, in one line each:

- **Release closed the precondition.** Degrading was safe only while every model change that an
  older build might meet was either additive or bumped. From 1.0.0 every change bumps - an appended
  member and a new enum variant included - so a newer generation is by construction a shape the
  older build has never seen, and there is no "mostly readable" case left to degrade into.
- **A degraded open is followed by a save.** The loss this file reported was never the end of it:
  the next save of settings, statistics or the level wrote the degraded model over the newer file,
  and that loss is not reported to anyone. Refusing is what protects the newer file.
- **The one number stays honest.** Generations now come from one global counter (`Current + 1`),
  so `LevelMeta.MinGeneration` against `LevelGenerations.Required()` is an exact test and the level
  browser can refuse a newer level before reading it.

The two `.blob` rules this file introduced (append-only member order, a bump for a new variant)
dissolved into the single rule: the second became "every change bumps", and the first protected an
older build reading a newer file, which no longer happens - declaring a new member last is hygiene
now. `BlobCodecTests.AFutureBuildAppendedMembers_AreSkippedToTheDeclaredEnd` and
`SubstitutionKind.ShortContent` were deleted with it; short content is damage, the same as long.

The client answers the refusal per surface - the update window for a level, an archive or the
clipboard, a silent skip in the resource libraries, and SuppressGameSaves when settings or the global
statistics are newer. `Docs/Plans/RELEASE_1_0_0_PLAN_COMPLETED.md` is the record of that half.

`GameSavesFlow` (Services.Root) owns the three ways out of SuppressGameSaves, because each reaches
something `GameSavesService` (Services.Shared) cannot see:

- **Overwrite** (the startup question's danger button, and the only way out while settings or the
  global statistics are newer) writes DEFAULTS over both newer files. Newer per-level statistics files
  are left alone: each is overwritten by the next flush of its level, the ordinary rule for a refused
  per-level file.
- **Turning the manual toggle off** writes the current settings at once and DISCARDS every statistic
  accumulated meanwhile, so what was played anonymously never reaches the disk.
- **The launch argument** has no way out at all.
