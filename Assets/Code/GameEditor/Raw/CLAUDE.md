# CLAUDE.md - Assets/Code/GameEditor/Raw

Read `Assets/Code/GameEditor/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Raw/` - the level file as an addressable tree

The domain half of the in-game editor's **Raw** tab (`Services.GameEditor`'s `RawEditService` +
`ViewsUnmanaged/Raw/`). Engine- and UI-agnostic on purpose: it does no scheduling, so the yielding
policy lives with the thing that owns a frame, and every decision in it is testable in EditMode.

- **Nodes are `[JsonProperty]` members and nothing else** (`RawTreeBuilder`, filtered on
  `CanRead && CanWrite` + the attribute). What Raw shows IS what the file holds - a field added to the
  SDK appears with no code written here, and a field that never reaches the disk never appears.
  Members are sorted by **C# name**, never left in `GetProperties()` order: reflection does not
  contract that order (`GeneratorFormBuilder` documents the same trap on `GetFields()`), and a tree
  whose rows move between sessions is unreadable.
- **A reference type unfolds, a value type does not** (`RawTreeBuilder.ResolveKind`). That is
  correctness, not taste: reflection writing into a nested STRUCT property writes into a boxed copy and
  the edit disappears silently. Every struct - `FrameSpan`, every id wrapper, every enum - is therefore
  a `Leaf` edited as a whole. `List<T>`/arrays and `Dictionary<K,V>` are their own kinds.
- **Expansion is chunked and lazy** (`ExpandChunk`, `RawRules.ChildrenChunk`). The tree that exists at
  any moment is the part the author opened; the whole level would be millions of nodes.
  `RawTreeBuilder.Invalidate` is what every structural edit goes through - a removed item shifts every
  index after it, so patching nodes one by one is how a raw editor grows a stale-cache bug.
- **`RawPathUtils`' grammar is now Raw's alone** (dots + `[key]`, `[JsonProperty]` names). It used to
  be shared with `ModificationKey.Path`, so a path shown here could be pasted into a prefab override
  and back; that address is a numeric `ModificationFields` id now
  (`Docs/Issues/MODIFICATION_FIELD_IDS_HISTORY.md`) and the two no longer meet. Nothing outside this
  folder constrains the grammar, which also means nothing outside it will notice if it changes. The two
  roots each carry their own first segment (`level`/`meta`) so a field of `Level` and one of `LevelMeta`
  can never collide.
- **`RawValueCodec` gives four shapes a real control and round-trips everything else through the SDK's
  own `JsonSerializer`** - the same converters, the same wire form the file holds. That is what keeps
  Raw from needing a "type → editor" table it would forever be behind on, and it is also how a
  polymorphic VARIANT is swapped: the custom converters write `[typeEnum, payload]`, so changing the
  variant is editing the number at the head of that array. No variant picker, no per-family switch.
- **`RawTypeCatalog` answers "what can go in this slot" by reflection**
  (`ReflectionUtils.GetImplementations`), never by a table: the SDK's discriminator is a virtual method
  on the instance (`GetModelType()`), so a hand-written list would drift from `ObjectConverter`'s switch
  the first time a subtype is added. Known limit, surfaced in the picker rather than hidden - a type
  reachable here is not automatically one the converter knows how to WRITE, and inserting one it does
  not know succeeds and then throws on save.
- **`RawVersionUtils` surfaces the `[ModelGeneration]` boundaries**, resolved from the value's RUNTIME
  type and cached per type. `[ModelGeneration]` marks an aggregate ROOT - a slice that gets its own
  `{"version", "value"}` envelope on disk and migrates as one unit - and the Raw tree is the only place
  in the editor where that shape is visible at all: twenty-one types carry it, nested three deep
  (`Level` → `GameLevel` → `GameEvents`). Resolved from the runtime type because a slot declared as an
  interface (`IObjectScope`) or a base class can hold a versioned type, and reading the declaration
  would report the boundary as absent exactly where it matters; looked up with `inherit: false`,
  since a subtype that is not itself an aggregate root must not borrow its base's envelope.
- **`RawCollectionOps.SyncKeyProperty` is load-bearing.** The `DictionaryAsListConverter` family drops
  the key and recovers it from the value, so an entry inserted under a key the value does not itself
  carry saves fine and reloads somewhere else. It matches the id property by NAME first: `RectObject`
  carries two `ObjectId` properties and picking "the one of that type" would silently reparent
  everything inserted here.
- **Nothing in this folder validates anything, and that is the feature.** No `RuleContext`, no
  `IsValueAllowed`/`SetValueChecked`, no clamping, no `ValueClampReporter`. `RawWriter`'s only refusal
  is a parse failure, and it is not a judgement - there is physically no value to write. Raw is the one
  surface through which deliberately broken data goes into a level to find out whether the editor and
  the runtime survive it; a crash reached from here is a bug found. Don't "harden" it.
