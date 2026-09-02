# ROSLYN_PLAN

**This file is CONTEXT, not a plan.** It exists so the session that does this work can write the
plan itself without re-deriving what is already known, and without walking into traps this project
has already paid for. Read it end to end before proposing anything; several of the obvious
approaches below are recorded as *already falsified by measurement*.

Written 2026-09-02, at the end of a session that shipped a level cache and then discovered why that
was the wrong shape of answer.

---

## 1. The goal, as the author stated it

Four things, and they are one change rather than four:

1. **Integrate Roslyn** - source generators, actually running, in Unity and in a standalone SDK
   build.
2. **A new fully binary level format with versioning, `.blob`**, its codec generated rather than
   hand-written.
3. **Delete the level cache**: `.levelcache`, `LevelCachePool`, `LevelCacheCodec`,
   `LevelObjectCodec`, `LevelCacheKey`, `Core`'s `LevelCacheService`, and the whole
   `<persistentDataPath>/cache/` directory. The blob makes a side-car cache pointless.
4. **Remove BSON.** Its role was fast loading rather than stability, and the blob does that job far
   better. JSON stays as the readable, portable, diffable format; `.blob` becomes the fast one.

The end state is therefore **two formats, not three**: `level.json` for humans, tools and
portability, `level.blob` for speed - and no cache layer of any kind.

---

## 2. Why the cache exists today, and why it is the wrong shape

The cache was built in the session that wrote this file, and it works: a hand-written binary codec
for the object tree plus a BSON envelope for everything else, stored beside the level and keyed on
(folder, length, mtime, codec version). `docs/issues/LOADING_HISTORY.md` §10 is its record.

**It is already DISCONNECTED.** Nothing constructs, registers or calls it, no `cache/` directory is
created at runtime, and every file in the set carries a deletion-candidate banner. So goal 3 is not
"unwire it" - that is done - it is **delete the files**: `BH.SDK.Services.Cache` (five files),
`Core.Services.LevelCacheService`, `PathUtils.GetLevelCacheDirectoryInfo`,
`FileNames.CacheDirectory`, and `BulletHeroSDK.Tests/LevelCacheTests.cs`. Read them before deleting
them - the last paragraph of this section says why they are worth ten minutes.

**It is the right idea in the wrong place.** Everything it does is what a fast FORMAT does, except
that it also has to: decide when it is stale, carry an invalidation hook on every write path, keep a
second hand-written serializer for the object tree in step with the real one, and verify its own
payload before storing it because being wrong outlives the session. A format has none of those
problems - it *is* the file, so it cannot disagree with the file.

So the cache is a workaround for a slow reader. Fix the reader and the workaround is dead weight.

**What it did prove, and this is worth keeping:** a hand-written codec for this model is entirely
tractable. The object tree needed roughly 700 lines covering five object types, the keyframe
families, the polymorphic value variants and the id primitives - and it round-trips
`Level.Equals`-identical on a 500-object/8-prefab fixture and on `MockData.CreateTestLevel`. See
`Assets/Plugins/BulletHeroSDK/Tests/LevelCacheTests.cs` before deleting it; several of those tests
are worth re-pointing at the blob rather than throwing away (round trip, truncation sweep, wrong
generation refused, garbage refused).

---

## 3. Measured facts - do not re-derive these

All from `docs/issues/LOADING_HISTORY.md` and `LOADING_VOLCANO_HANDOFF.md`, both worth reading in
full.

**The corpus.** Three real levels, kept outside git (`Assets/Code/Services/Game/Tests/README.md`):

| level | `level.json` | objects | notes |
|---|---:|---:|---|
| smoke | 1.9 KB | 2 | near-empty |
| weathergirl | 3.4 MB | 4,151 | |
| volcano | 16.5 MB | 19,341 | the one that matters |

**Where volcano's 19.2 s goes:**

| stage | time | share |
|---|---:|---:|
| Reading (deserialize) | 15.8 s | **83%** |
| Validating | 2.2 s | 12% (editor only; playback skips it) |
| Building (`LevelState`) | 0.60 s | 3% |
| Resources (audio + images) | 0.45 s | 2% |

**Inside Reading**, on the objects subtree: **1421 ms with this project's converters against 295 ms
for the same contract resolver with no converters** - i.e. the converter layer is 1126 ms of 1421,
79%. The SDK's own `CLAUDE.md` names the underlying cost as **Newtonsoft binding members by
reflection**, which is why BSON only measured ~5% faster on reads while writing files ~30% larger.

**What the same graph costs without reflection at all:** `Level.Copy()`, a hand-written deep clone,
is **131 ms on a 13.8 MB level** (`AUTOSAVE_HISTORY.md` §4) against 11-15 s to deserialize one.
That ratio is the size of the prize and the number to check a generated codec against.

**Serialization the other way:** `SerializeEnvelope` is 9,627 ms on that same 13.8 MB level. A blob
writer has to beat that too - the editor saves constantly.

**Run-to-run noise on this path is ±20%.** Volcano's deserialize came back at 11,400 ms and again at
13,795 ms with no code change; validation moved 44%. **Any single reading is worthless.**
`Core.Tests/CorpusLoadCostTests` reports the MINIMUM of three passes for exactly this reason.

**Three hypotheses about the converter layer have been tried and measured at zero**, and all three
were reverted: the type tag on the read side (`Enum.ToObject` + `Convert.ToInt32` replaced with a
built-once index table - 11,634 ms *with* it against 11,243 *without*), the nested `Serialize`
entry, and one more recorded in `LOADING_HISTORY.md` §7. **Do not spend a fourth session on a
hypothesis read off the shape of this code. Profile it, or replace it wholesale - which is what this
work is.**

---

## 4. The serialization stack as it stands

`Assets/Plugins/BulletHeroSDK/Serialization/`:

- **`SerializationService`** - builds two `JsonSerializerSettings` (one with the full converter
  list, one bare for `IRequiresDefaultSerializer`), owns the `ContractResolver`, and hands out
  `IDataSerializer` per `SerializationType`. `ObjectCreationHandling = Replace` is load-bearing and
  documented inline.
- **`IDataSerializer`** - `SerializeEnvelope(domain, EnvelopeData)` /
  `DeserializeEnvelope(byte[], Type)`. Format-agnostic by design; a third implementation is exactly
  what this contract was written for, and a blob serializer should be able to slot in here.
- **`BaseNewtonsoftDataSerializer`** - shared envelope logic. Subclasses supply
  `CreateWriter(Stream)` / `CreateReader(Stream)` only. **Nothing on the read path materializes a
  `JToken` tree, and that is a rule** - the version is found by a streaming pass that stops at the
  `version` property, and only the second pass reads content.
- **`Converters/`** - the polymorphism mechanism: a 2-element JSON array `[typeEnum, payload]` per
  polymorphic value, resolved by `JsonConverterCustomType<T, TType>` subclasses; dictionaries with a
  self-describing value serialize as a plain array with the key dropped
  (`DictionaryAsListConverter`), id/pair maps as `{K,V}` arrays (`DictionaryAsPairListConverter`);
  id wrapper structs serialize as bare scalars. A `ConverterRouter` resolves `Type -> converter`
  once and caches, because Newtonsoft walks the settings-level converter list per VALUE.
- **`Versions/`** - `[DataVersion(domain, major, minor)]` marks an aggregate root that gets its own
  envelope; `VersionedEnvelopeConverter` writes `{"version": "major.minor", "value": ...}`;
  `VersionedTypeRegistry` indexes every versioned type and every `IMigration` by a one-time
  reflection scan and walks migrations to the domain's current shape. **18 types carry
  `[DataVersion]` and every live domain is at `(1, 0)` - nothing has bumped yet.** Read
  `Versions/README.md`; it has rules a blob format has to answer for too.

**`Models/Names.cs` is the single source of truth for every `[JsonProperty]` name**, deliberately
short (`"f"`, `"v"`, `"t"`). A generator reads these, not the C# member names.

---

## 5. Roslyn: what is actually true today

**The analyzer that exists has never run.** `Assets/Plugins/BulletHeroSDK/Roslyn/` is a separate
asmdef (`BulletHeroSDK.Roslyn`, `includePlatforms: ["Editor"]`, `autoReferenced: false`) holding
`RuleContainerAnalyzer.cs`, entirely `#if BHSDK_ROSLYN`-gated - and that define is never set in this
project, so it compiles to an empty assembly.

**And it could not have run anyway**: the `RoslynAnalyzer` asset label is on
`BulletHeroSDK.Roslyn.asmdef.meta`, i.e. on an **asmdef**. Unity honours that label only on a
**precompiled `.dll`**. This was verified in this session and is the first thing to fix or design
around.

What that implies, and what the planning session must confirm rather than assume:

- A generator has to ship as a built `.dll` (netstandard2.0, referencing `Microsoft.CodeAnalysis
  .CSharp` at a version Unity 6 accepts), imported with the `RoslynAnalyzer` label, and scoped by
  folder to the assemblies it should run on.
- **`Microsoft.CodeAnalysis` is not currently a dependency of this project.** `Assets/packages.config`
  holds only `BouncyCastle.Cryptography`, `Newtonsoft.Json.Bson` and `SharpZipLib`. Where the
  generator's own source and build live is an open question (see §8).
- The same generator must serve the **standalone SDK build**. The SDK is a separate repo
  (`vertoker/bullet-hero-sdk`, `noEngineReferences: true`) and is explicitly intended to compile as
  a plain C# DLL for a future server. Two copies of the generator is a wrong answer.
- **Unity is 6000.5.3f1.** IL2CPP/AOT matters: generated code is ordinary C# and is fine, but
  nothing in the runtime path may depend on `Expression.Compile()` or any other runtime codegen -
  that does not work on IL2CPP, which is the mobile target.

### 5.1 Measured 2026-09-02 - the probe answered this

`Helpers/RoslynSandbox/` (a throwaway analyzer + incremental generator in one netstandard2.0 dll,
installed into `Assets/` with the `RoslynAnalyzer` label) settled the questions above by running:

- **Roslyn works here, both halves, out of ONE assembly.** `BHS0001` reaches the Unity console and
  the generated type is present in the compiled assembly.
- **Unity 6000.5.3f1 compiles with Roslyn 4.10.0** (`Editor/Data/DotNetSdk/sdk/8.0.318/Roslyn/
  bincore`), so a component referencing `Microsoft.CodeAnalysis.CSharp` up to 4.10 loads. The probe
  pins 4.3.0 as a floor every IDE here also satisfies. Reference it `PrivateAssets=all
  ExcludeAssets=runtime`, or a second copy of Roslyn lands in `Assets/`.
- **SCOPE FOLLOWS ASMDEF REFERENCES, NOT FOLDERS**, and this is the one finding that changes the
  design. In a folder governed by no asmdef the probe reached **all 181** assemblies, package
  assemblies included. Moved under `Assets/Code/Core/`, it reached Core *and every assembly
  referencing Core* - GamePlayer, GameEditor, every `Services.*`, `Assembly-CSharp` - and not
  Shared, not BulletHeroSDK, not any package. So a codec generator placed in the SDK folder runs on
  essentially the whole project: **it must decline to emit** when the compilation holds none of the
  types it covers. Placement bounds nothing.
- The existing `BulletHeroSDK.Roslyn` asmdef is confirmed dead twice over - `#if BHSDK_ROSLYN` is
  never defined, and the label on an asmdef does nothing. It compiles to an assembly that now holds
  the probe's generated type and nothing else.

**Rule 5 of the root `CLAUDE.md` binds here: only the author creates `.asmdef` files and
assemblies.** A session doing this work will need at least one new assembly and must ask rather than
create it.

---

## 6. What removing BSON touches

Not a large footprint, but it reaches further than the serializer. Verified by grep in this session:

- `SerializationType` (`Json = 0, Bson = 1, JsonPretty = 2`, byte-backed) and
  `SerializationTypeExtensions` (`ToFileExtension`, `TryFromFileExtension`, `ToFormatting`).
- `BsonDataSerializer`, and `SerializationService.GetDataSerializer`'s branch for it.
- `PrimitiveGuidConverter` carries a BSON-specific branch: a `Guid` surfaces as a `string` under
  JSON but as an already-boxed `Guid` under BSON's native UUID subtype.
- `Core`'s `SerializationModeUtils` - it exists **specifically** to stop `== Bson` two-branch
  ternaries silently reading `JsonPretty` as `Json`. Its dropdown list and index mapping are the
  UI's source of truth.
- `PathUtils.FindDataFile` / `FindProtectedDataFile` probe extensions;
  `FileLoaderService.DeleteOtherFormats` sweeps every format's file *and* its `.gpg` twin.
- The editor's format dropdowns: `LevelDangerousView` (level and metadata format, per file),
  `EditorCreateLevelView` (two dropdowns at creation).
- `EditorSerializationSettings` persists **three** modes in `settings.json` -
  `LevelMode`, `ResourcesMode`, `CopyMode`, all defaulting to `Json`. **A settings file in the wild
  can hold `Bson = 1`**, so the enum's numbering and what an unknown value reads back as is a real
  migration question.
- The four device-wide library services (themes/effects/shapes/prefabs) save `.json|.bson`.
- Builtin levels: `Core/Editor/Builtin/BuiltinLevelBaker` bakes into StreamingAssets and
  `BuiltinLevelIndex` records the format per level, because `File.Exists` cannot probe inside an
  Android APK. **This is the one place a format is chosen purely for load speed today**, so it is
  the most obvious first consumer of `.blob`.
- Packages: `LevelPackageOptions`/`LevelPackageContent`/`LevelPackageBuilder` carry `level.json` or
  `level.bson` **by name**, and deliberately do not convert - "a Bson level arriving as Json would be
  a conversion nobody asked for".
- The `Newtonsoft.Json.Bson` NuGet package (`Assets/packages.config`) and its `Assets/link.xml`
  entry, if it has one, become removable.
- Tests: `SerializationPerformanceTests` (a Bson case with its own budget),
  `SerializationTypeExtensionsTests`, `StatisticsSerializationTests`, and any `MockData` fixture
  that names a format.

---

## 7. Traps already paid for

**Read this section twice. Every item cost a session or a broken build.**

- **A reader change that passed 4494 tests and shipped a game that could not open a level.** In this
  session a `ReadObserver` was handed to the SDK's serializer and a `JsonTextReader` subclass called
  it once per token, to make the 15-second parse cancellable and give it a percentage. Every level of
  a megabyte or more then deserialized to an EMPTY level - the whole structure present, every
  collection default-constructed - while smaller ones were fine. It was withdrawn whole;
  `FileLoaderService.DeserializePayload` now carries a comment and nothing else.
  **The rule it bought: anything that changes how a level is READ is locked by a test comparing it
  against the same read WITHOUT the change** - the two paths, the same bytes, `Level.Equals`. Not a
  round trip, not self-consistency; every test that passed there was self-consistent. This applies
  directly and completely to a generated codec.
- **A test that does not go through the production call graph does not cover it.** The SDK's
  serialization tests call the serializer directly; `CorpusLoadCostTests` reads the corpus files
  without `FileLoaderService`. Neither saw the above.
- **`Csv.Export` and CSV import traps, `RuleAnalyzerPoolTests` accumulation, and the domain-reload
  test-runner behaviour** are all in `Assets/Addressables/CLAUDE.md` and the root `CLAUDE.md`; they
  are not about this work but they are about how to verify it.
- **`refresh_unity` returns before compilation finishes.** Starting a test run immediately kills it;
  a run whose total did not move used a stale assembly and is lying.
- **Do not add a second hand-written serializer for the object tree without a plan to delete the
  first.** That is precisely the debt the cache created and this work is meant to clear.

---

## 8. Open questions the planning session has to answer

These are genuinely open. None of them has a decided answer in this repository yet.

**Format and versioning**

1. Does `.blob` reuse `[DataVersion]` per aggregate root and the existing `IMigration` chain, or
   does it carry ONE whole-file version? The domains are all at `(1, 0)` and no migrator has ever
   run, so this is the moment to decide cheaply. Note `Versions/README.md`'s rule that a nested
   envelope always resolves to the domain's *current* type.
2. What happens to a `.blob` this build cannot read? The cache's answer ("refuse, it is only a
   cache") is not available to a format - this is the player's level. Refuse, migrate, or refuse
   *and* keep `.json` as the recovery path?
3. Is `.blob` self-describing enough to be repaired or inspected by a tool? The project's stated
   promise is player-data longevity and third-party tooling; `.json` covers that, but the planning
   session should say out loud that `.blob` deliberately does not, and that a level saved *only* as
   `.blob` gives up something real.
4. Does `JsonPretty` survive? It is a write-only distinction sharing `.json`.

**Scope**

5. Does `.blob` replace BSON only for LEVELS, or for the resource libraries, clipboard, statistics,
   packages and builtin levels too? Each has a different reason for existing.
6. What happens to existing `.bson` files on players' disks - read-only support for one release,
   convert on load, or nothing? `PathUtils.FindDataFile` probes extensions, so a read-only path is
   cheap; deciding it is not.
7. Do packages carry `.blob`? `PACKAGE_HISTORY.md`'s whole thesis is open standards - a `.tar.gz`
   anyone can unpack. A blob inside one is still openable, but its content is not.

**Generator**

8. Which types does the generator cover - only the object tree (where 79% of the cost is), or every
   `[DataVersion]` aggregate? Partial coverage means a hybrid reader, which is what the cache does
   today and what makes it awkward.
9. Does the generator ALSO emit the JSON path (replacing the converter layer), or only the blob? The
   295 ms measurement says a generated JSON reader is worth roughly as much as the blob for the
   first read of a `.json` level, and both users - a player opening a `.blob` and an author opening a
   `.json` - are real.
10. Where does the generator's source live and how is it built and imported? It must serve both the
    Unity project and the standalone SDK build from one copy.
11. How is generated code kept honest? Some equivalent of `RuleCoverageTests` (which fails when a
    rule has no test) for "every model type the generator claims to cover round-trips".

**Verification**

12. What is the acceptance number, and on which level? Suggested: volcano, `Reading` measured
    through `LoadingScreenService`'s own stage timings, minimum of three passes, compared against
    both today's 15.8 s and the 131 ms `Level.Copy()` floor.
13. Mobile. Nothing on this path has ever been measured on a device (`TEXTURES_HISTORY.md` records
    the same gap for textures). A generated codec removes reflection, which is exactly the thing
    that is disproportionately expensive on IL2CPP/Mono on a phone - so the win there may be larger
    than on desktop, and nobody knows.

---

## 9. What not to do

- **Do not keep the cache "just in case".** The point of the blob is that a cache has nothing left
  to do. Two fast paths for the same data is the maintenance problem this is meant to end.
- **Do not make `.blob` the only format.** The open, readable, portable format is a stated product
  promise in the root `CLAUDE.md` - longevity of player data, external interop, third-party modding
  tools. `.json` stays.
- **Do not subclass a third-party reader to observe it.** See §7.
- **Do not tune the existing converter layer.** Three attempts, three zeros, three reverts.
- **Do not trust one timing.** ±20% noise; minimum of three passes.
- **Do not create the `.asmdef`/assembly yourself** - Rule 5, ask the author.
- **Do not commit** - Rule 2, the author is the sole author of every commit in this repo.

---

## 10. Where to start reading

In this order:

1. `docs/issues/LOADING_HISTORY.md` - §7 (where the time goes), §9 (the withdrawn reader, and the
   rules it bought), §10 (the cache, which this work deletes).
2. `docs/issues/LOADING_VOLCANO_HANDOFF.md` - §-1 for the stage breakdown, §4 for everything already
   ruled out.
3. `Assets/Plugins/BulletHeroSDK/CLAUDE.md` - the serialization pipeline, the value system, the
   versioning rules, and the note that BSON is not the fast format here.
4. `Assets/Plugins/BulletHeroSDK/Versions/README.md`.
5. `Assets/Plugins/BulletHeroSDK/Services/Cache/LevelObjectCodec.cs` - the object tree written out by
   hand, i.e. a worked example of what the generator has to emit, including which types exist and
   which of them are polymorphic.
6. `Assets/Plugins/BulletHeroSDK/Tests/LevelCacheTests.cs` - the shape the blob's tests should take.
