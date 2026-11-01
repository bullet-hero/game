# The Raw tab: the level file as an addressable tree

Split out of `Assets/Code/GameEditor/Raw/AGENTS.md`, which keeps the summary and links here.

`GameEditor`'s `Raw/` is the domain half of the in-game editor's **Raw** tab (`Services.GameEditor`'s
`RawEditService` + `ViewsUnmanaged/Raw/`, whose own folder file carries the view half). Engine- and
UI-agnostic on purpose: it does no scheduling, so the yielding policy lives with the thing that owns a
frame, and every decision in it is testable in EditMode.

## The tree

- **Nodes are `[JsonProperty]` members and nothing else** (`RawTreeBuilder`, filtered on
  `CanRead && CanWrite` + the attribute). What Raw shows IS what the file holds - a field added to the SDK
  appears with no code written here, and a field that never reaches the disk never appears. Members are
  sorted by **C# name**, never left in `GetProperties()` order: reflection does not contract that order
  (`GeneratorFormBuilder` documents the same trap on `GetFields()`), and a tree whose rows move between
  sessions is unreadable.
- **A reference type unfolds, a value type does not** (`RawTreeBuilder.ResolveKind`). That is
  correctness, not taste: reflection writing into a nested STRUCT property writes into a boxed copy and the
  edit disappears silently. Every struct - `FrameSpan`, every id wrapper, every enum - is therefore a
  `Leaf` edited as a whole. `List<T>`/arrays and `Dictionary<K,V>` are their own kinds.
- **Expansion is chunked and lazy** (`ExpandChunk`, `RawRules.ChildrenChunk`). The tree that exists at any
  moment is the part the author opened; the whole level would be millions of nodes.
  `RawTreeBuilder.Invalidate` is what every structural edit goes through - a removed item shifts every
  index after it, so patching nodes one by one is how a raw editor grows a stale-cache bug.

## Paths, values, types and versions

- **`RawPathUtils`' grammar is Raw's alone** (dots + `[key]`, `[JsonProperty]` names). It was once shared
  with `ModificationKey.Path`, so a path shown here could be pasted into a prefab override and back; that
  address is a numeric `ModificationFields` id now (`Docs/Issues/MODIFICATION_FIELD_IDS_HISTORY.md`) and
  the two no longer meet. Nothing outside this folder constrains the grammar, which also means nothing
  outside it will notice if it changes. The two roots each carry their own first segment (`level`/`meta`)
  so a field of `Level` and one of `LevelMeta` can never collide.
- **`RawValueCodec` gives four shapes a real control and round-trips everything else through the SDK's
  own `JsonSerializer`** - the same converters, the same wire form the file holds. That is what keeps Raw
  from needing a "type -> editor" table it would forever be behind on, and it is also how a polymorphic
  VARIANT is swapped: the custom converters write `[typeEnum, payload]`, so changing the variant is
  editing the number at the head of that array. No variant picker, no per-family switch.
- **`RawTypeCatalog` answers "what can go in this slot" by reflection**
  (`ReflectionUtils.GetImplementations`), never by a table: the SDK's discriminator is a virtual method on
  the instance (`GetModelType()`), so a hand-written list would drift from `ObjectConverter`'s switch the
  first time a subtype is added. Known limit, surfaced in the picker rather than hidden - a type reachable
  here is not automatically one the converter knows how to WRITE, and inserting one it does not know
  succeeds and then throws on save.
- **`RawVersionUtils` surfaces the `[ModelGeneration]` boundaries**, resolved from the value's RUNTIME type
  and cached per type. `[ModelGeneration]` marks an aggregate ROOT - a slice that gets its own
  `{"version", "value"}` envelope on disk and migrates as one unit - and the Raw tree is the only place in
  the editor where that shape is visible at all: twenty-one types carry it, nested three deep (`Level` ->
  `GameLevel` -> `GameEvents`). Resolved from the runtime type because a slot declared as an interface
  (`IObjectScope`) or a base class can hold a versioned type, and reading the declaration would report the
  boundary as absent exactly where it matters; looked up with `inherit: false`, since a subtype that is
  not itself an aggregate root must not borrow its base's envelope.
- **`RawCollectionOps.SyncKeyProperty` is load-bearing.** The `DictionaryAsListConverter` family drops the
  key and recovers it from the value, so an entry inserted under a key the value does not itself carry
  saves fine and reloads somewhere else. It matches the id property by NAME first: `RectObject` carries two
  `ObjectId` properties and picking "the one of that type" would silently reparent everything inserted
  here.

## Nothing here validates anything, and that is the feature

No `RuleContext`, no `IsValueAllowed`/`SetValueChecked`, no clamping, no `ValueClampReporter`.
`RawWriter`'s only refusal is a parse failure, and it is not a judgement - there is physically no value to
write. Raw is the one surface through which deliberately broken data goes into a level to find out whether
the editor and the runtime survive it; a crash reached from here is a bug found. Don't "harden" it.

## What the tests pin (`GameEditor.Tests`)

- **`RawPathUtilsTests` / `RawTreeBuilderTests` / `RawCollectionOpsTests`** drive the tree against the real
  `Level`/`RectObject`/`ThemeData` rather than a stand-in, on purpose: the builder's whole claim is "what
  Raw shows is what the file holds", and a hand-written fixture would let that claim stay true about the
  fixture while quietly ceasing to be true about the format. They pin the member filter and its ordering,
  chunked expansion, the value-type-is-a-leaf rule, `Invalidate`, and the two collection decisions that
  look like details and are not (a dictionary entry must carry its own key; `ParentObjectId` must not be
  the property that receives it).
- **`RawValueCodecTests` / `RawWriterTests`** - the text half. Round trips run against real model types (an
  id wrapper, a `FrameSpan`, a polymorphic `IFloat`, a keyframe class) rather than stand-ins, since "every
  value in the format is reachable as text" is a claim about the FORMAT. **`GameEditor.Tests.asmdef`
  carries `Newtonsoft.Json.dll` in `precompiledReferences` for these two** - it sets
  `overrideReferences: true`, so without that line the fixtures cannot even name the `JsonSerializer`
  parameter the codec takes. Three of these are contracts rather than behaviour checks, and are the reason
  the files exist: a value outside its property's own `[RuleInRange]` is written **unchanged**, a failed
  parse leaves the model **untouched**, and editing the enum at the head of the `[typeEnum, payload]` wire
  form **swaps the concrete variant** (which is why no polymorphic value needs a picker of its own). If
  someone later "hardens" the write path with a clamp, the first of those is what says no.
- **`RawVersionUtilsTests`** - the label's format, that an ordinary model has none, that it is **not
  inherited** from a base, and that the three nested envelopes under `Level` all report one.
