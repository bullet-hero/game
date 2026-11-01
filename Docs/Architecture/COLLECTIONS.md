# Resource collections and libraries

Split out of `Assets/Code/Services/Root/Services/AGENTS.md`, which keeps the summary and links here.

The device-wide half of the player's resources - themes, effects, shapes, prefabs - outside any one
level, in `Services.Root/Services/`. The format and planners are the SDK's `Services/Collections`;
the plan that built it is `Docs/Plans/WORKSHOP_COLLECTIONS_PLAN_COMPLETED.md`.

## `CollectionsService`

`Services/CollectionsService.cs`.

- **The player's resource COLLECTIONS**: folders under `persistentData/resources/collections/<guid>/`
  (manifest `collection.*`, the four data kinds in their own subfolders, media in `media/`), plus
  subscribed Workshop items read in place.
- **Sources are `ICollectionSource`s** built by `RootScope.BuildCollectionSources` (`local`, and
  `workshop` when the build's spec has a Workshop level source) - the level-source pattern, confidence
  included.
- **It owns create / save / delete** (writable only), archive import and export (the SDK's
  `CollectionArchive`) and `CopyInto`, which runs the SDK's export planner so a copy always carries
  its CLOSURE and its credits.
- **`AddMedia` puts a file from the device into a collection** as a new texture, font or audio under a
  fresh id and a free name in `media/` - bytes in, since an Android pick is a SAF uri - and adds
  nothing when the collection already holds the same bytes (the SDK's `MediaFingerprints`).
- **It keeps its own `SerializationService`**: the shared one is not safe across concurrent callers.

## `ResourceLibrary` and the four per-kind libraries

`Services/ResourceLibrary.cs` + `ThemeLibraryService` / `EffectLibraryService` / `ShapeLibraryService`
/ `PrefabLibraryService` - ONE generic library per data kind.

- **An entry (`LibraryEntry<T>`) is a model plus where it came from**: the personal library
  (`persistentData/resources/<kind>/<Id>.json|bson`, root id `library`, writable) or a collection
  (writable only when the collection is).
- **The personal library is treated as a one-resource collection everywhere downstream**, which is
  what gives `Services.GameEditor` ONE import path (`CollectionImportService`: closure, conflicts, one
  undo step) instead of the two contradictory ones it once had.
- **`ById` answers first-wins; `Entries` keeps every copy**, so a browser can show the same prefab
  from two sources. The list rebuilds on `CollectionsService.EntriesUpdated`.
- **`Save` refuses an existing id** - no silent overwrite, it is the export-from-a-level gesture -
  while `Put` is the Library editor's write-back: over the personal file (keeping its format) or into
  the player's own collection. `Folder` names the personal folder.
- **`Fetch` skips a file whose payload id disagrees with its file name.**
- **A shape is also a COLLIDER**: one library feeds both of `ShapeObject`'s ids, and there is no
  collider library of its own.
