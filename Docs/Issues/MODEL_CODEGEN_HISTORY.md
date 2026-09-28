# MODEL_CODEGEN_HISTORY

> **Status:** built and shipped; recorded 2026-09-09. Supersedes `ROSLYN_PLAN.md`, which is deleted
> and was wrong about almost every fact it stated.

The record of how the SDK's models came to write themselves, and how `.blob` replaced BSON and the
level cache. It supersedes `ROSLYN_PLAN.md`, which was the context gathered before the work and is
now wrong about almost every fact it states.

**What is kept here is what a future session cannot re-derive cheaply**: the measurements, the
hypotheses that were refuted, and the decisions that will look arbitrary without their reason. The
chronology is deliberately gone.

---

## 1. What shipped

Six things, and they are one change rather than six:

1. **`BH.SDK.Roslyn`'s `ModelGenerator`** writes the whole `IModel<T>` contract for every type
   carrying `[GenerateModel]` - 203 of them.
2. **`.blob`**, a first-class binary level format whose codec is generated onto the models
   themselves, with a per-domain envelope and an integrity hash.
3. **The JSON codec is generated too** - the same models write and read their own JSON, byte for
   byte identical to what the reflective path wrote, and 6x faster to read.
4. **The level cache is deleted** - `Services/Cache/` (four files), `LevelCacheService`,
   `PathUtils.GetLevelCacheDirectoryInfo`, `FileNames.CacheDirectory`, `LevelCacheTests`.
5. **BSON is deleted**, its enum member retired rather than reused.
6. **`LevelUtils.PullObject` is deleted** - the generator writes that dispatcher now.

---

## 2. The numbers

**On the real corpus** (`TestLevels/BotCorpus`, not in git), minimum of three passes, through
`SerializationService`, verified `Level.Equals`-identical each way -
`Core.Tests.CorpusLoadCostTests.Load_OfEveryCorpusLevel_ComparesJsonAgainstBlob` reproduces it:

| level | `level.json` | JSON read | `.blob` | blob read | speedup | size |
|---|---:|---:|---:|---:|---:|---:|
| smoke | 2 KB | 1 ms | | 0 ms | 28x | 0.41x |
| **volcano** (19 341 objects) | **15.7 MB** | **9 946 ms** | **5.1 MB** | **203 ms** | **49x** | **0.32x** |
| weathergirl (4 151 objects) | 3.2 MB | 2 176 ms | 1.1 MB | 39 ms | 55x | 0.33x |

Writing volcano: **9.6 s → 147 ms**.

**And the JSON path, which is what an AUTHOR opens**, same corpus, same three-pass minimum,
verified byte for byte against the reflective path each time -
`CorpusLoadCostTests.EveryCorpusLevel_IsWrittenAndReadIdenticallyByBothJsonPaths`:

| level | read, reflective | read, generated | speedup | write |
|---|---:|---:|---:|---:|
| smoke | 1 ms | 0 ms | 3.3x | 1.0x |
| **volcano** | **11 249 ms** | **1 837 ms** | **6.1x** | 1.0x |
| weathergirl | 2 213 ms | 368 ms | 6.0x | 1.0x |

**WRITING DID NOT MOVE, and that is a finding rather than a disappointment**: 924 ms against 921 on
volcano. Reflection dominates READING, where every member is looked up and bound by name; writing
is dominated by `JsonTextWriter` turning numbers into text, which both paths do identically. Do not
go looking for a write win on this path - it is not there to be had.

**203 ms is essentially the floor.** `Level.Copy()` - a hand-written deep clone of the same graph,
no reflection anywhere - was measured at 131 ms on a 13.8 MB level, and that was the number this
work set out to approach. A reader cannot be much faster than a copy of what it produces.

**Why the JSON path costs what it does, measured before any of this**: on a 4.7k-object level the
objects subtree took 1421 ms with this project's converters against 295 ms for the same contract
resolver with no converters - the converter layer is 79% of it, and `ContractResolver` is innocent
(295 against a stock Newtonsoft 279 is noise). The underlying cost is Newtonsoft binding members by
reflection plus a converter dispatch per value. `.blob` removes both rather than tuning either.

---

## 3. Hypotheses that were falsified, and must not be retried

**Scope:** measured as section 2 describes - the real corpus (`TestLevels/BotCorpus`, not in git),
minimum of three passes, through `SerializationService`, verified `Level.Equals`-identical each way.
That is also the point of the third bullet: micro-benchmarks predicted two of these wrong.

- **BSON was never the fast format.** ~5% faster to read than JSON while writing files ~30% LARGER.
  Both pay the same reflection; only tokenizing differs, and tokenizing is not the cost.
- **Three attempts to tune the converter layer measured at zero** and were all reverted: the type
  tag on the read side, the nested `Serialize` entry, and one more in `LOADING_HISTORY.md` §7. Two
  of the three were predicted to be large from micro-benchmarks. **Do not size an optimisation on
  this path from anything but the real tree, several passes.**
- **A side-car cache is the wrong shape.** It worked, and it was deleted anyway: everything it did
  is what a fast FORMAT does, plus deciding when it is stale, plus an invalidation hook on every
  write path, plus a second serializer to keep in step. A format cannot disagree with the file
  because it IS the file.

---

## 4. Decisions that will look arbitrary without their reason

**`[GenerateModel]` is opt-in, not discovery.** Taking every `IModel<T>` would be right for 203 of
205 types and would leave "this one is hand-written on purpose" with no way to be said. The three
that opt out: `FrameSpan` and `ModificationKey` are structs, and C# 9 gives a struct no
parameterless constructor body - so "back to what the constructor built" means nothing for them;
`Modification` holds an untyped `object` whose copy is not an assignment (a whole-track override
stores a `List<TKeyframe>`, which would alias) and whose equality is not `object.Equals` (a `List`
has none).

**`Reset()` reads its defaults from a FRESH instance, not from a shared prototype.** The prototype
was the obvious design and it is wrong: `LevelMeta`'s constructor calls `LevelId.NewId()`, so one
prototype would hand every reset the same id. `ModelResetContractTests` proved the invariant it
rests on - Reset restores exactly what the constructor builds - held for all 203 models before a
line of it was generated, and now locks it. Fifteen constructors that used to CALL `Reset()` had
their bodies inlined: a generated Reset that builds `new T()` recurses forever otherwise, and the
constructor has to be the single source of the defaults either way.

**Reset keeps instances.** A reset object is the same object, so whatever holds its nested models
and its collections still holds them - every hand-written Reset cleared in place for that reason.
`ModelUtils.PullFrom` and the new `ResetTo` reproduce it. A POLYMORPHIC field is the deliberate
exception: a `Vector2Rect` cannot be reset into the `Vector2Value` its constructor wanted.

**`sealed` is the only signal for "can anything override this".** Asking whether a type has
subtypes needs the whole compilation and would cost per-type incremental caching, so the generator
emits `virtual` on anything not sealed. 198 leaves were sealed as part of this; the seven bases
(`RectObject`, `Keyframe`, `PostProcessingKeyframe`, `AudioEffect`, `Resource`,
`BaseDeviceControlsSettings`, `BaseGraphicsSettings`) were not.

**The JSON codec does NOT write the top-level envelope; `VersionedEnvelopeConverter` still does.**
That is what keeps migrations working: it is the only thing that resolves an OLD version to its
historical snapshot type and walks the `IMigration` chain, and a snapshot is deliberately not a
generated model. A versioned MEMBER is wrapped by whoever holds it, so the nesting still comes out
right. `UserSettingsMigrationTests` is what this is protecting.

**`GeneratedModelConverter` goes LAST in the converter list.** The router resolves by the value's
runtime type and takes the first match, so a `Vector2Value` still reaches `Vector2Converter` and
still comes out as `[0,{...}]`; the inner serializer that converter uses excludes only itself, finds
this one, and writes the `{x,y}` payload from generated code. Put it first and every tagged value in
the format silently loses its tag.

**A dispatcher is only demanded where something is actually read through a base.** Six of the seven
hierarchies are never met polymorphically - every keyframe member is a concrete `List<PosKey>`,
every audio effect its own field, every resource dictionary typed by its subtype - and only
`RectObject` and the value-family interfaces are. Demanding a discriminator from the rest failed 58
types for nothing the first time it was tried.

**The blob's polymorphic tag is the model's own `GetModelType()`**, read out of the enum member that
method names. Inventing a second numbering would give the two formats two discriminators that can
drift; reusing this one means a renumbered member moves both at once. `0xFF` is reserved for null,
which is why no discriminator in this format may reach 255 (`BHS1007`).

**Per-domain generation tags are WRITTEN but not yet migratable.** Every `[ModelGeneration]` aggregate's
blob envelope carries its domain, major, minor and a byte length. An older generation is refused
rather than migrated, and that is honest rather than a gap: no build has ever written a `.blob`, so
none of an older generation can exist. The tags are there so the day a domain bumps there is
somewhere to attach the machinery.

**The hash is xxHash64, not a cryptographic digest.** What is checked is corruption - a truncated
download, a file half-written when the process died, a failing card. Forgery is already answered
where it belongs: a protected level goes through OpenPGP SEIPD, which authenticates its own payload.
64 bits rather than CRC32's 32 for the same money, on files that reach 18 MB and sit on disk for
years.

**`Bson = 1` is retired, never reissued.** An old `settings.json` holding 1 lands on an undefined
value that `RuleEnumValid` repairs to `Json`, rather than silently meaning something new. The cost
is that `SerializationModeUtils`' dropdown index is no longer the enum's own number - order is what
that class promises, and equality was a coincidence of the members happening to be 0, 1, 2.

---

## 5. Traps this work walked into

- **A constructor that calls `Reset()`** is a stack overflow once Reset builds a `new T()`. Fifteen
  of them, eight expression-bodied (`public X() => Reset();`) and easy to miss with a line-oriented
  search.
- **Every id struct implements `IPrimitiveInt.Value` EXPLICITLY.** Reaching it through the interface
  boxes the struct - once per value, in the hottest loop the format has. The generator resolves the
  public field beside it instead, by looking for it rather than assuming its name.
- **`ModelUtils.CopyArray` was constrained `where T : ICopyable<T>` and did `array.CopyTo`** - a
  shallow copy. Correct for a struct element, silently wrong for a class one: `ThemeData.Matrix` is
  `Color4Value[64]` and `Color4Value` is a class, so a copied theme shared all sixty-four colours
  with the theme it came from. Undo snapshots, autosave and prefab materialization all copy. It is
  now two methods, `CopyArray` (`where T : class`) and `CopyArrayUnmanaged` (blit, for `Pixel[]`),
  so the wrong call is a compile error.
- **A test folder under an asmdef compiles INTO that asmdef.** `Roslyn/Tests/` would have pulled
  NUnit into `BH.SDK.Roslyn.Src`, which declares `overrideReferences` with five precompiled
  references. The folder is `Roslyn/Tests~/` - the tilde is the only mechanism Unity offers for "a
  real folder the Editor must not look into".
- **The contract is OptOut in practice, not OptIn.** The resolver sets
  `contract.MemberSerialization` AFTER `base.CreateObjectContract` has already collected the
  properties, so the setting changes nothing about which members are written. Consequence:
  `Resource.Type`, a get-only property with no `[JsonProperty]` and no `[JsonIgnore]`, IS in every
  resource on disk as `"Type"`. That is also why the eleven computed get-only properties in the
  format carry `[JsonIgnore]` - without it they would all be written.
- **Members are written DERIVED FIRST, then base.** A `ShapeObject` reads
  `shid, cid, ..., id, pid, name`, which is the opposite of the blob's chain order. And an
  ABSTRACT property is written by whichever subtype overrides it, in the DERIVED block - `Type`
  lands between `TextureResource`'s own members and `Resource`'s `src`, not after it. Emitting it
  in both places wrote it twice.
- **`[JsonIgnore]` is inherited.** `BaseDeviceControlsSettings` marks `GeneralMode` and `Device`;
  the four device classes that override them do not repeat it. Reading only the override wrote two
  members no level file has ever had.
- **A CONCRETE member of a value family is still tagged.** `Marker.Color4` is declared
  `Color4Value` and is `[0,{...}]` on disk, because the router resolves by RUNTIME type and the
  family converter matches every implementor. Fifteen members are like this, and the corpus - not
  the fixtures - is what found them.
- **The envelope converter cannot hand the same instance back to the serializer.** Doing so trips
  Newtonsoft's own circular-reference check: the value is already on its serialize stack, pushed by
  the call that reached the converter. It never fired while the inner call landed on the contract,
  and fired immediately once a converter answered for it. The payload is handed straight to its own
  writer instead.
- **A generator's pipeline caches by VALUE.** A spec holding an `ISymbol` pins a whole `Compilation`
  and never compares equal twice; `ImmutableArray` compares by reference. `ModelSpec` holds strings
  and enums only, with an `EquatableArray` for its member list, and
  `ModelGeneratorIncrementalTests` is what notices if a symbol creeps back in.

---

## 6. What is deliberately not done

- **Migrating an older `.blob`.** See §4 - there are none.
- **Deleting the reflective path.** The twelve `DictionaryAsListConverter` subclasses and the
  seventeen `JsonConverterCustomType` ones are still registered and still work; `[GenerateModelKeyed]`
  records the same knowledge the twelve hold rather than replacing them. They are what
  `SerializationService.CreateWithoutGeneratedCodecs()` gives the parity test, and that test is the
  only proof the generated path writes the format the last build wrote. Delete them and the proof
  goes with them.
- **Mobile measurements.** Nothing on this path has ever been measured on a device. Removing
  reflection should help MORE on IL2CPP than on desktop, but that is a prediction.
- **Varints and a string table.** Size was not a criterion; the blob is a third of the JSON already,
  and both would make the format harder to explain to whoever writes the second reader for it.
