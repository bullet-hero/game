# CLAUDE.md - `Assets/Code/GameEditor/Raw`

Read `Assets/Code/GameEditor/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local; the full text is `Docs/Editor/RAW_TAB.md`.

The domain half of the editor's **Raw** tab (`Services.GameEditor`'s `RawEditService` +
`ViewsUnmanaged/Raw/`): the level file as an addressable tree. Engine- and UI-agnostic, no scheduling.

## Invariants

- **Nodes are `[JsonProperty]` members and nothing else** (`RawTreeBuilder`), sorted by C# name - never
  `GetProperties()` order.
- **A reference type unfolds, a value type does not** (`ResolveKind`): writing into a nested struct
  property writes into a boxed copy and the edit vanishes. Every struct is a `Leaf`.
- Expansion is chunked and lazy (`ExpandChunk`, `RawRules.ChildrenChunk`); every structural edit goes
  through `RawTreeBuilder.Invalidate`, never per-node patches.
- `RawPathUtils`' grammar is Raw's alone (no longer shared with `ModificationKey.Path`); roots are
  `level`/`meta`.
- `RawValueCodec` round-trips through the SDK's own `JsonSerializer` - a variant swap is editing the
  number at the head of `[typeEnum, payload]`. No type -> editor table, no variant picker.
- `RawTypeCatalog` answers by reflection, never a table; a type it offers may still throw on save.
- `RawVersionUtils` reads `[ModelGeneration]` off the RUNTIME type, `inherit: false`.
- **`RawCollectionOps.SyncKeyProperty` is load-bearing** - matches the id property by NAME first
  (`RectObject` has two `ObjectId` properties).
- **Nothing here validates anything, and that is the feature.** `RawWriter` refuses only a parse
  failure; an out-of-range value is written unchanged. Don't "harden" it.
