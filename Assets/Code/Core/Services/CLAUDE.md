# CLAUDE.md - `Assets/Code/Core/Services`

Read `Assets/Code/Core/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

## Folder index

- **`(root)`** - DI singletons doing IO, resource lifecycle and prefab resolution: `ResourceManager`,
  `RegistryManager`, `FileLoaderService`, `LevelLoaderService`, `LevelBackupService`,
  `PrefabMaterializer`, `GameResourceMetaRegistry`, `LocalizationService`. `FileLoaderService` and
  `LevelLoaderService` sit one layer above `ResourceManager` and are what `Services.*` screens call for
  level open/save/delete, returning the SDK's `Level`/`LevelMeta`/`LevelMetaInfo`.
- **`Services/Loaders/`** - the two `IResourceLoader`s: `FileResourceLoader` (disk, `file://`, a `jar:` URI
  inside an APK) and `WebResourceLoader` (`http(s)://`). No Addressables loader.
- **`Services/Registries/`** - id → live engine object tables (`ResourceRegistry`, `TextureRegistry`,
  `ShapeMeshRegistry`, `FontRegistry`/`AudioRegistry`), separate from `LevelState`'s keyframe data.
- **`Services/Pools/`** - `Services/Pools/BaseIdPool<TId>` and the inframe id pools (`InframeObjectIdPool`,
  `InframeEffectIdPool`).

## Invariants and traps

- **One way in, one way out.** `ResourceManager.Load` is the single load entry (`ResourceId.Null` =
  failed, always check); `Unload` the only teardown. `RegistryManager` is its only caller - everything
  else uses `RegistryManager`'s typed `Get*`/`AddUser*`/`RemoveUser*`. -> `RESOURCES.md`
- **A declared resource may have no registry entry** (a failed load is skipped, the level stays open);
  `AddUser*`/`RemoveUser*` callers keep the model's `LevelResources` in sync themselves.
- **`LevelPath` joins onto `context.LevelBase`, a resolved location, through `ResourceUtils.CombineUri`
  only** - never `Path.Combine`, never a `persistentDataPath` prefix (breaks a `jar:` base on Android).
  An unknown `ResourceUriType` is a missing resource, not an exception.
- **`ResourceUriType.AddressableKey` is gone from the format**; do not add an Addressables loader.
- **Only `TextureRegistry` and `ShapeMeshRegistry` talk to ECS.** A texture registers a PAIR
  (opaque, transparent); `GetBatchMaterialID` without `bool opaque` answers the transparent one. An
  unresolvable `ShapeId` draws nothing, never a quad.
- **Inframe ids come from `Get`/`Return` only** - never construct one by hand. `InframeEffectIdPool`
  must mint real Guids (`Guid.Empty` collided in `EffectInstancesGroup`).
- **There is no level cache** (`LevelCacheService` and the `cache/` directory are deleted) - do not
  bring one back to make something faster. -> `FILE_IO.md`
- **`NewerGenerationException` is never swallowed** by a `FileLoaderService` funnel; a newer
  `metadata.json` becomes a `LevelMetaInfo.OfNewerFile` stub, `LoadLevel` rethrows. -> `FILE_IO.md`
- **`FileLoaderService.GameSavesSuppressed` gates `settings.json`** - `GameSavesService` pushes it
  down, since `Core` cannot see it. `DebounceSave` + `FlushPendingBlocking`: `FILE_IO.md`.
- **Validation is the editor's**: `LoadLevel` defaults to `LevelValidation.Skip`,
  `LoadLevelProtected` to `Report`. -> `FILE_IO.md`
- **One (directory, base name) names ONE file**: `SaveEnvelope` deletes the other formats AFTER the
  write. The format is the caller's argument; `SerializationModeUtils.Choices` order IS the dropdown
  index mapping.
- **`LevelBackupService` owns backup FILES** (outside `levels/`, a protected level's backup is `.gpg`,
  rotation by count on timestamp names); `AutosaveService` owns the policy. -> `FILE_IO.md`
- **`PrefabMaterializer` MINTS outer ids; the load-time expander only reads them back.**
  `PrefabRootUtils.ApplyRoot` runs first onto the placement itself; every rebuild of a placement's
  subtree must end with `ApplyModifications` or every override silently disappears; a refused
  `ResyncPlacement` destroys its copies; `WouldCreateCycle` is checked once per edge.
  -> `Docs/Editor/PREFAB_MODE.md`, "`PrefabMaterializer` (Core)"
- **`GameResourceMetaRegistry.TryGet` false is "nothing to credit"**, not an error - nobody logs it.
- **`LocalizationService` has no event** (`GameData.OnSettingsChanged` is the channel) and its
  fallback chain never ends in a blank; glyph warm-up sets are authored (`LevelHints.FontCharacters`),
  never recomputed at runtime.

## Docs

- `Docs/Architecture/RESOURCES.md` - registries, loaders, the level-open flow, the pieces one by one.
- `Docs/Architecture/FILE_IO.md` - every read and write, newer files, one file per name, backups.
- `Docs/Architecture/TEXTURE_LOADING.md` - the plan an image is loaded under.
- `Docs/Editor/PREFAB_MODE.md` - `PrefabMaterializer`: refusals, resync, root, modifications.
