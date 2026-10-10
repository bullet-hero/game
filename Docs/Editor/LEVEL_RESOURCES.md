# Editing a level's resources

`LevelResourcesService` (`Services.GameEditor/Services`) adds, removes and reimports one custom
texture, font or audio on the open level. `RegistryManager` only knows bulk load-everything /
unload-everything (`PlayerService.InitLevel` / `DisposeLevel`), so this service fills the gap for an
already-open level and keeps two things in step: `GameData.Level.Resources` (the persisted model,
written by `EditorService.Save`) and the in-memory registries. The persisted half of Add/Remove goes
through the undo buffer. How a registry loads is `Docs/Architecture/RESOURCES.md`; how an image is
decoded is `Docs/Architecture/TEXTURE_LOADING.md`.

## Loading is async, an operation is not

- **Add validates by actually loading** (`RegistryManager.AddUserX`) BEFORE the operation is created;
  if loading fails nothing is recorded. The async half therefore happens outside the operation.
- **Undo of an Add and Redo of a Remove unload synchronously** (safe, no I/O). Redo of an Add after an
  Undo, and Undo of a Remove, do NOT reload into memory - **Reimport** recovers from that sequence.
- **A reimport loads first and drops nothing until the load succeeded**
  (`RegistryManager.ReloadUserTexture`): remove-then-add left the registry empty when the second half
  failed. A refusal is reported, because the operation already wrote the model and the field and the
  image on screen disagree until the next attempt, and no other surface says so.
- **A reload re-registers the texture under a fresh `BatchMaterialID`** (same `TextureResourceId`,
  different `Material`), so `ResourceId2MaterialId` / `ResourceId2DefaultUV` are re-synced, or
  `BuildInstancesJob` keeps reading the unregistered id every frame. `AddTexture` also restores the
  texture's opacity entry, an input of every `Auto` shader verdict, and `ShapeVerdictResync.ResyncAll`
  re-resolves the objects that were resolved while it was missing (or against the previous image).

## Which setters reimport

Every authored image field is an input to LOADING, so changing one is applied by a reimport that runs
AFTER the operation: `Kind`, `Alpha` and `Compression` decide how pixels are decoded and in what
format they are uploaded; `Sampling` and `Wrap` look like one property write on a texture already in
memory and still reimport, because `TextureDecoder` is the only place in the project that writes
either - poking the registry's live texture would make a second writer that the next reload silently
reverts. The two axes of a wrap (or sampling pair) are taken at once and a caller changing one passes
the other's current value: one history entry, and "did anything change" is answerable, so a dropdown
re-emitting its own value costs no reload.

**The UV rect is the exception and does not reimport**: it is the default mapping the registry hands
an object whose own UVs track is empty, so the registry is its only writer
(`OpLevelTextureResourceUV` moves it directly). Re-reading the file to change four floats would cost a
file read per edit and gain nothing. It is synchronous and returns a `bool` only for symmetry.

## Import-time rules

- **An unsupported audio format is refused here**, before anything is loaded: every surface that adds
  audio (the Add button, a typed path, a typed URL) comes through this method, and the loader's own
  refusal is a `BHLogger` warning in the game console, where the author adding the file never looks.
  The format list is `Core`'s `ResourceUtils`. A `DirectUrl` is left to the loader's MIME check, since
  a URL need not end in a file name. The check runs BEFORE `ResolveUri`, which copies a `LevelPath`
  source into the level folder - refusing afterwards would leave the rejected file there - and on
  Android a document uri has no extension, so the display name answers.
- **The content hash is taken at import, because import is the only moment the bytes are in hand**: a
  file can later move, be re-encoded or sit behind a URL that stopped answering. It answers a takedown
  (a digest finds every level carrying that work; by title alone it is guesswork). Only local files
  are hashed: a `DirectUrl` has no bytes here and downloading it twice would double the import's
  traffic, and a `StreamingAssets` resource is the game's own content. Both produce no hash, and a
  record without one is refused only by a profile that requires hashes. Hashing runs off the main
  thread, since a multi-megabyte audio file read synchronously is a visible hitch after the picker closes.
- **A `LevelPath` source is copied in under a fresh, non-colliding name** (no same-content
  detection); a path already inside the level folder becomes the relative path, and `AbsolutePath` /
  `DirectUrl` pass through. Only the SOURCE can be a `content://` document (Android's picker), so the
  copy goes through `PickedLocationStores`; the destination is the level's own folder under
  `persistentDataPath`, an ordinary path everywhere, and the "already inside" shortcut is asked of a
  path and skipped for a uri.
- **User resource ids are negative** (`TypedResourceId.MaxUserDefinedValue` is the least-negative legal
  value); the next free one below the used ones is taken, generic over the id type.
