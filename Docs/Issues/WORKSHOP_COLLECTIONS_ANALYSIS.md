# Workshop resource collections - feasibility analysis

> **Status:** feasibility, 2026-09-28. Section 9 was decided on 2026-09-29 and BUILT the same day -
> `Docs/Plans/WORKSHOP_COLLECTIONS_PLAN_COMPLETED.md`; where the two differ, the plan and the code win.

Question asked: how to distribute **collections of resources** - prefabs, themes, shapes, effects
(the data, "internal" kinds) and textures, fonts, audio (the file, "external" kinds) - through Steam
Workshop, when the Workshop integration today only knows levels.

Answer in one line: **the read half is two small generalizations of code that already ships; the real
work is the dependency closure and id remapping that nothing does today, and the write half (upload)
does not exist for levels either.**

`MODDING_ANALYSIS.md` tier A ("content packs") is the same idea seen from the modding side; this file
is the concrete version of it, measured against the code.

---

## 1. What exists today

| Piece | State | Where |
|---|---|---|
| Workshop READ | ships; one item = one level folder | `Specifics.Steam/SteamWorkshopLevelSource.cs` |
| Workshop WRITE (upload) | **does not exist**, for anything. 1.0.0 levels are uploaded by hand | `DocsPublic/.../2_metadata-and-sharing.md` ("cannot publish a level there yet") |
| Workshop tags | none defined anywhere | - |
| Device libraries | prefabs, themes, shapes, effects; one writable root each | `Services.Root/Services/*LibraryService.cs`, `persistentData/resources/<kind>/<guid>.<ext>` |
| Library for textures / fonts / audio | **none** | - |
| Library file format | versioned envelope `{g, v}`, generation-checked, newer file skipped | `FileLoaderService.SaveEnvelope/LoadEnvelope` |
| Library → level | `Level*Service.AddFromLibrary`, one entry, id kept, `.Copy()` | `Services/GameEditor/Services/Level{Prefabs,Themes,Shapes,Effects}Service.cs` |
| Dependency closure | **none**; `ResourceReferenceUtils` only COUNTS reverse references | `BH.SDK/Utils/ResourceReferenceUtils.cs` |
| Containers | `TarGzService` / `ZipService` over `IContentStore` are generic; `LevelArchive*` is level-only | `BH.SDK/Services/Archive`, `.../LevelArchive` |
| Per-resource licensing | `LevelMeta.ResourcesMeta`, keyed by `TypedResourceId` - **negative ints only** | `BH.SDK/Models/Meta/ResourceMeta.cs` |

What a non-level Workshop item does today: `LevelsCache.RegisterLoad` finds no `metadata.*`, gets
`default`, and **drops the folder silently**. A collection subscribed today is invisible, with no log.

---

## 2. The two families behave differently, and that decides most of the design

| | Internal: Prefab, Theme, Shape, Effect | External: Texture, Font, Audio |
|---|---|---|
| Id | `Guid` - globally unique, survives crossing devices | `int`, level-LOCAL (`<= -1` user, `>= 1` game, `0` null), minted by `NextUserResourceId` |
| Payload | a model, has its own `ModelDomain` | bytes on disk + a `Resource` with `Sources: List<ResourceKey>` |
| Library | exists | none |
| Moving into a level | copy, keep id | copy the FILE into the level folder, **mint a new id**, rewrite every reference |

**A guid can travel as-is; an int cannot.** Two collections, or a collection and the target level,
will both have a texture `-1`. So anything carrying an external resource needs a remap on import,
and every internal resource that references one (a prefab's objects, an effect's `Core.TextureResourceId`)
needs its references rewritten by the same map. That is the single largest piece of new code here.

---

## 3. What references what (the closure)

| Kind | References | Carried along today |
|---|---|---|
| `Prefab` | shapes/colliders, textures, fonts, effects, nested prefabs (through its objects) | nothing |
| `EffectData` | `Core.ParticleShapeId`, `Core.TextureResourceId` | nothing |
| `ThemeData` | nothing (a theme-ref colour is a slot index, not a `ThemeId`) | - |
| `CompositeShape` | nothing | - |
| texture / font / audio | nothing | - |

So the closure is shallow except for prefabs, which recurse through nested templates up to
`ResourceSettings.Prefabs_MaxInheritanceLevel`. Game-defined ids (the ScriptableObject presets on
`GameResources`) are never part of a closure - every build has them.

Needed, in the SDK (BCL-only, works on in-memory models as well as files, since the SDK is a future
server DLL):

- **`ResourceClosure`** - given a set of roots, the full set of user resources they reach, by kind.
  `ResourceReferenceUtils` walks the same edges to count; the walk should be shared, not written twice.
- **`ResourceRemap`** - an `int → int` map per external kind (and optionally `Guid → Guid` for the
  "import as copy" conflict answer, section 5), applied to every reference inside the imported models.
  It must enumerate the same edges as the closure; a test that builds a model touching every
  reference field and checks both see it is what keeps them in lockstep.

Export to a collection and import from one both go through these two. Today's single-entry
`AddFromLibrary` becomes the degenerate case (closure of one, empty map).

---

## 4. The distribution unit: a collection folder

A collection is a folder, the same way a level is:

```
<collection>/
  collection.json        envelope; new ModelDomain "Collection"
  prefabs/<guid>.json    the existing library envelopes, byte for byte
  themes/<guid>.json
  shapes/<guid>.json
  effects/<guid>.json
  media/...              texture / font / audio files
```

- **`collection.json`** holds: id (guid), name, description, authors, license, permissions, and the
  EXTERNAL resource table (`Resource` entries whose `LevelPath`-style uri is read relative to the
  collection root, plus per-entry `ResourceMeta`). Internal entries need no table - their files ARE
  the table, exactly as a library folder is today.
- **Rule 11: this is a wholly new model and is NOT a bump.** It intersects no shape on disk. What
  would bump is any EXISTING model starting to refer to it (section 7).
- **Reusing the library layout verbatim** means a collection folder and the device library are the
  same shape, so one reader serves both and a local library can be exported by copying files.
- **One level may never REFERENCE a collection.** Import always copies into the level. That is what
  keeps "a level is a folder you zip and send" true; a level pointing into a Workshop folder breaks
  the day the player unsubscribes.
- **Built-in collections** fall out for free: a collection in `StreamingAssets` is one more read-only
  root, with the same Android caveat `StreamingAssetsLevelSource` already solved (zip entries, not a
  folder, so it needs the address-based path).
- **Archives**: `.zip` / `.tar.gz` of the folder through the existing generic `ZipService` /
  `TarGzService`. This is the channel on Android and iOS, which have no Workshop and are first-class
  platforms - Workshop must be one transport of collections, not their definition.

---

## 5. Identity and conflicts

A guid is identity, so the same prefab arriving from two places is either the same prefab or a
conflict. Today:

- `AddFromLibrary` **throws** when the level already has the id; the picker path
  (`TryStageFromLibrary`) **silently keeps the level's copy**, even if the library one differs. Two
  answers to one question.
- Library `Fetch` keys an entry by its **file name** and never compares it with the id inside the
  payload - a renamed file imports under a key its model disagrees with. Harmless with one
  hand-managed folder, wrong the moment files come from someone else.

With several roots this needs one written policy:

1. Library keyed by `(source, id)`, not by id; the browser shows a duplicate once per source.
2. Import where the level already holds the id: equal content (compare the canonical serialized
   bytes) → nothing to do; different → the author chooses **keep the level's** or **import as a
   copy** (new guid, remapped through `ResourceRemap`). No silent winner, no throw.
3. File name vs payload id mismatch → skip with a warning, same treatment as a newer generation.

---

## 6. Reading: generalize the source, classify the item

`SteamWorkshopLevelSource` already does the hard part - query, disk scan, `SteamWorkshopMerge`,
confidence - and yields item FOLDERS. Nothing in that is level-specific except the type it appends
to. Recommended split:

- A Workshop **item enumerator** (the current query + disk + merge, unchanged) that yields folders.
- A **classifier**: `metadata.*` → level, `collection.*` → collection, neither → reported once, not
  dropped silently. One Steam query then serves both consumers.
- Libraries become **multi-root**, the way levels already are: a `IResourceRoot` (id, `IsWritable`,
  yields folders) list per library, built in `RootScope` next to `BuildLevelSources` - local library
  (writable), local `collections/` folder, StreamingAssets, Workshop (read-only). Each `*LibraryService`
  reads every root; `Save*` / `Delete*` only ever touch the writable one.
- The four `*LibraryService` classes are one class four times over (`PrefabLibraryService` says so in
  its own header). Multi-root is the moment to make them one generic `ResourceLibrary<TId, TModel>`
  rather than editing four copies.
- External kinds get a read-only library view over collections only; there is no reason to add a
  writable device library for loose textures.
- The Steam seam stays the one `Specifics` already uses: a delegate in `Services.Shared`, installed
  by `Specifics.Steam`, returning folders rather than paths.

UI: each library browser gains the source chips the level browser already has (`LevelSourceIds`),
a read-only mark, and delete disabled for non-writable roots. A collection-level view (open a
collection, import all of it or a subset, as one undo step) is new.

---

## 7. Licensing is the one place the level format may have to move

`ResourceMeta` is keyed by `TypedResourceId`, capped to negative ints, so a level **cannot record the
license or authors of a prefab, theme, shape or effect** it imported - only of a texture, font or
audio. `GameResourceMetaScriptable` says the exclusion was deliberate for the game's own presets, but
it also covers user guid resources, which is the collection case.

Options:

- **(a)** Collections carry licensing; a level does not. Importing records nothing for internal kinds.
  No bump. Credit is lost once content leaves the collection.
- **(b)** Widen `ResourceMeta`'s key to cover guid kinds. **An existing model changing shape: a
  generation bump with a migrator** (`Docs/VERSION-BUMP.md`), and `PublishReadinessAnalyzer` learns
  the new kinds.

External kinds are fine either way: importing one writes an ordinary `ResourceMeta` from the
collection's entry.

---

## 8. Writing: the upload that does not exist yet

No `Ugc.Editor` call exists in the codebase. Collections need it, and so do levels - building it once
for both is the sensible order. Facepunch exposes what is needed: `Ugc.Editor` with tags and
key-value tags, `Item.Tags`, and query tag matching.

- **Tags**: `level` / `collection` for the item kind, plus content tags derived from the manifest
  (`prefabs`, `themes`, `shapes`, `effects`, `textures`, `fonts`, `audio`) - so "theme packs" is a
  Workshop filter, not a separate item type.
- **Key-value tags**: the model generation, so a client can hide or mark items it cannot open before
  downloading them.
- **Gate**: `PublishReadinessAnalyzer` against the `workshop` `PublishProfile` (planned in
  `LICENSING-STRATEGY.md`, wired nowhere yet); a collection profile needs its own checks (closure
  complete, every external file present, license set).
- Lives in `Specifics.Steam`, reached through a seam in `Services.Shared`, with every decidable part
  (tag derivation, closure check, manifest validation) in `Specifics.Shared` or the SDK so it is tested.
- Writes take the busy slot (`BusyGateService.TryEnter`).

---

## 9. Decisions for the author

1. **One Workshop item kind "collection" (tags for contents) vs one item kind per resource type.**
   Recommended: one kind. A single theme is a collection of one; tags do the filtering.
2. **Licensing of guid resources inside a level** - section 7, (a) or (b). (b) is the only one that
   keeps credit after import, and it is a bump.
3. **Conflict policy** - section 5 is a proposal; "import as copy" mints new guids, which means the
   same asset imported twice diverges forever.
4. **Are collections immutable snapshots** (read-only, updated only by the Workshop), or can a player
   edit a subscribed collection? Recommended: read-only; "copy to my library" is the edit path.
5. **Upload for levels in the same work, or collections first.** Recommended: together - the seam,
   tags and gate are the same code.

---

## 10. Suggested order

0. **Defects found on the way** (independent, small): library `Fetch` does not check file name
   against payload id; `CountShapeReferences` ignores `EffectData.Core.ParticleShapeId` (deleting a
   shape an effect uses reports zero references); `AddFromLibrary` vs `TryStageFromLibrary`
   disagree on an existing id; stale comments (`LevelResources` "negative-id only" while four of seven
   ids are guids, `ThemeDisplayUtils` id ranges, `PrefabLibraryService` "Collider" tier,
   `Resource`/`ResourceKey` "addressable key"); `Docs/TODO-TRIAGE.md` still lists the Workshop folder
   resolver as blocked, and it ships.
   Checked 2026-09-29: a library prefab IS written with its nested placements' materialized
   copies - `FileLoaderService.SerializePayload` thins only a `Level`. **Left that way on purpose.**
   `Expand` rebuilds copies from the nested TEMPLATE, and a lone library file does not carry its
   nested templates, so a thinned file could not be re-expanded on load. The copies are the only
   record of what the nested placement drew. A collection carries the closure, so there the copies
   are redundant but harmless; the level they are imported into thins them on its next save.
1. **SDK**: `ResourceClosure`, `ResourceRemap`, the `Collection` model, a reader/writer over
   `IContentStore`. All testable headless (`dotnet test` on `BH.SDK.csproj`).
2. **Multi-root generic library** + local `collections/` root + classifier; Workshop and
   StreamingAssets roots.
3. **Editor**: export selection/library to a collection (closure), import from one (remap, conflicts,
   one undo step), archive in/out.
4. **Upload** (levels and collections), tags, readiness gate.
5. **DocsPublic**, every language: what a collection is, how to import, publish and credit.

Rule 11 summary: steps 1-4 are free (a new model, no existing shape changes) **unless** decision 2
goes to (b), or the level format gains a reference to a collection - which section 4 argues it never
should.
