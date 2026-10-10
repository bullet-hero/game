# CLAUDE.md - Assets/Code/Core/Services

Read `Assets/Code/Core/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Services/

DI singletons doing IO, resource lifecycle, and prefab resolution (see "Central
  services" below).
Rationale for the file-write path is `Docs/Architecture/FILE_IO.md`; for registries and the level-open
flow, `Docs/Architecture/RESOURCES.md`.

## Services/Pools/

`BaseIdPool<TId>` (abstract `Get`/`Return`/`CreateNew`) backing the in-game
  editor's "inframe" object ids (see "Inframe objects" below): `InframeObjectIdPool` (int-counter-
  backed, negative range) and `InframeEffectIdPool` (Guid-backed - it must mint unique ids: duplicate
  `Guid.Empty` collided in `EffectInstancesGroup` on a second avatar effect). Replaces the older single `LevelStateInframePool` class.

## Services/Loaders/

`IResourceLoader` implementations, **two** of them
  (`FileResourceLoader` = local disk/`file://`/a `jar:` URI inside an APK, `WebResourceLoader` =
  `http(s)://`). There is no Addressables loader: `ResourceUriType.AddressableKey` was removed from
  the format outright, because a key into a Unity content catalogue is the one location a level can
  name that no other tool can open - see `Docs/Issues/BUILTIN_LEVELS_HISTORY.md`. Both return
  `object` (boxed
  `Texture2D`/`AudioClip`/`UniTextFont`/`byte[]`/`string`) so `ResourceManager` can stay
  type-erased; `ResourceManager.Get*` unboxes.

## Services/Registries/

in-memory id ↔ engine-object lookup tables (see "Registries" below).

## Registries (`Services/Registries/`)

Registries are the in-memory id → live-engine-object lookup tables, separate from `LevelState`'s
per-object keyframe data:

- `ResourceRegistry` - generic `ResourceId → (uri, ResourceType, boxed object)` map; owned by
  `ResourceManager`, not meant to be used directly by anything else.
- `TextureRegistry` - `TextureResourceId ↔ BatchMaterialID` (the `Entities.Graphics`
  `EntitiesGraphicsSystem.RegisterMaterial` handle) + cached `Texture`/UV. One resource registers
  **a pair** of batch materials, one per template (`(Opaque, Transparent)`); `GetBatchMaterialID`
  without the `bool opaque` argument still answers the transparent one, so old call sites keep the
  behaviour they had. Both talk to ECS directly - this and `ShapeMeshRegistry` are the only two
  registries that do.
- `ShapeMeshRegistry` - `ShapeId → BatchMeshID`, the mesh half of what `TextureRegistry` does for
  materials: `RegisterGameDefined` walks `ShapePresetLibraryScriptable`'s entries and takes each
  one's own mesh (no index arithmetic - the mesh belongs to the entry), `RegisterUserDefined` builds
  one at load for a level's own `CompositeShape`. An unresolvable id draws **nothing** rather than
  falling back to a quad: every shape either has a mesh or is deliberately Null, and a substitute
  square would hide the bug behind plausible output.
- `FontRegistry`/`AudioRegistry` - plain bidirectional `FontResourceId ↔ UniTextFont` /
  `AudioResourceId ↔ AudioClip` maps, no ECS involvement.

`RegistryManager` is the DI-facing service wrapping all of them: `RegisterGameDefined`/
`UnregisterGameDefined` handle `GameResources`' built-in presets (loaded once, live for the whole
app session, bypassing Addressables). `LoadUserDefined`/
`UnloadUserDefined` handle a level's full resource set on open/close. `AddUserTexture`/`RemoveUserTexture`
(+ Font/Audio variants) are the **incremental single-resource** counterparts used when the in-game
editor adds/removes one resource on an already-open level - callers must keep the level model's
persisted `LevelResources` lists in sync themselves (a failed load is skipped and the level stays open, so a declared id may have no registry entry; full flow in `Docs/Architecture/RESOURCES.md`);
`ShapeInstancesGroup.AddTexture`/`RemoveTexture` is the matching incremental counterpart on the
`LevelState` side (see `OpLevelAddTextureResource` in `GameEditor` for the full flow).

## Resource loading pipeline

`ResourceManager.Load(uri, ResourceUriType, ResourceType, context, token)` is the single entry
point for loading anything - it dispatches to `FileResourceLoader` or `WebResourceLoader` by
`ResourceUriType`, stores the loaded object in `ResourceRegistry` under a fresh `ResourceId`,
and returns that id (`ResourceId.Null` = load failed - always check before use).

**`LevelPath` resolves against `context.LevelBase`, a RESOLVED LOCATION rather than a folder name**,
and nothing prefixes `persistentDataPath` onto it any more. That is what lets one branch serve a
level in the player's folder, a level in somebody else's (workshop) and a level shipped inside the
build, whose base is a `jar:` URI on Android. The join is `ResourceUtils.CombineUri`, never
`Path.Combine`: that one discards its left argument when the right is rooted, so an authored uri of
`/music.mp3` used to escape the level folder, and prefixing a persistent path onto a `jar:` base is
dropped on Windows but NOT on Android. An unknown `ResourceUriType` is a MISSING RESOURCE - logged,
`ResourceId.Null` - rather than an exception thrown across a loading screen. `Unload(resourceId)`
is the only teardown path and routes back through the same loader + `ResourceUtils.DestroyResource`.
`RegistryManager` is the only caller that should ever touch `ResourceManager` directly - everything
else goes through `RegistryManager`'s typed `Get*`/`AddUser*`/`RemoveUser*` API.

**An image is the one resource kind with a PLAN behind it**, and `ResourceContext` is what carries
it: alongside the level's base location it now holds the player's `TexturesGraphicsSettings` (a LIVE
reference into `UserSettings`, so a settings change needs nothing pushed) and the one resource's
own `TextureAuthoring` - the author's six answers (`Kind`/`Alpha`/`Sampling`/`Compression`/`WrapU`/
`WrapV`) as one value - spliced in per resource by `RegistryManager.LoadResourceAsync`. Both loaders
that read a level's own files resolve that pair through `Utils/TextureLoadPlanner` and execute the
result through `Utils/TextureDecoder`. See `Docs/Architecture/TEXTURE_LOADING.md` for the
split the planner implements and the three measured Unity facts the decoder is written against.

**There is no level cache.** `LevelCacheService` (the host half of the SDK's level pool),
`PathUtils.GetLevelCacheDirectoryInfo` and the SDK's `FileNames.CacheDirectory` are deleted, and no
`cache/` directory is created at runtime. See `Docs/Issues/MODEL_CODEGEN_HISTORY.md` and
`LOADING_HISTORY.md` §10. **Do not bring it back to make something faster** - that is the format's
job now.

`FileLoaderService` (JSON load/save via `SerializationService` + `WebRequestUtils`, `DebounceSave`
uses one process-wide shared `CancellationTokenSource` so overlapping debounced saves collapse into
one write, and remembers the newest one still waiting so `FlushPendingBlocking` can write it on focus
loss or quit - `Services.Root`'s `PendingSaveFlushService`; a backgrounded phone may never run the
frame the delay ends on) and `LevelLoaderService` (meta/level file read+write, level directory create/delete) sit
one layer above `ResourceManager`/`FileLoaderService` and are what `Services.*` screens actually call
for level open/save/delete - see their SDK-facing `Level`/`LevelMeta`/`LevelMetaInfo` return types.

**A NEWER FILE GOES UP UNSWALLOWED.** Every funnel in `FileLoaderService` (`Load`, `LoadEnvelope`,
`LoadEnvelopeUri`) turns an exception into `default` EXCEPT `NewerGenerationException`
(`catch ... when (e is not NewerGenerationException)`), because a newer file is not a broken one and
a `default` in its place is what the next save would write over it. `LoadEnvelopeProtected` is the
one that answers instead of throwing: `ProtectedLoadResult.Newer`, with the exception kept in
`ProtectedEnvelope.Refusal`. `LevelLoaderService.LoadMetaInfo` turns a newer `metadata.json` into a
STUB (`LevelMetaInfo.OfNewerFile` - the LevelId from the folder name and nothing else,
`NewerFile = true`), so the browser still lists the folder; `LoadLevel` rethrows the refusal, since
its callers (the game's load, a level copy) have no result to branch on. What each screen then does
is `Docs/Plans/RELEASE_1_0_0_PLAN_COMPLETED.md`, Step 2b.

**`FileLoaderService.GameSavesSuppressed` gates `settings.json`** inside `Save` - where the boot's
seed and every `DebounceSave` converge. Core cannot see the service that owns the mode
(`Services.Shared`'s `GameSavesService`), so that service pushes its answer down into this flag.

**`LevelLoaderService` validates on the EDITOR path and not the player's**, and the `LevelValidation`
enum beside it is where that is said: `LoadLevel` defaults to `Skip`, `LoadLevelProtected` to
`Report`. Validation is for authors - on volcano it is ~850 ms of a ~3 s open - and on the playback
path its only consumer was twenty capped console lines that nothing acted on. Anything claiming it
runs on every level read predates that enum.

`LevelBackupService` is the third of that family and the odd one out: it writes the editor's
autosaves to `backups/<level id>/backup_level_<timestamp>.<level's own format>`, **outside** the
level's folder and outside `levels/` entirely. A backup carries the level alone (no metadata, no
resources), survives the level being deleted, and is read back by nobody - restoring one is a copy
plus a rename to `level.json`. **A backup of a PROTECTED level is protected**, under that level's own
passphrase, so it is `backup_level_<timestamp>.<format>.gpg` and `gpg -d` opens it; it went through
the plain path until 2026-09-02, which meant an author who put a password on a level got exactly the
content it was for accumulating in the clear beside it, on a timer. Restoring is still a byte copy,
so an encrypted backup restores as `level.*.gpg` and a plain one as `level.*` - the level ends up
protected or not according to the bytes, which is the only honest answer. Rotation is by COUNT
(`GameEditorSettings.Savings.MaxAutosaveFiles`), applied
after the write and best-effort, and it leans on the timestamp name sorting chronologically rather
than on file times, which a copied folder loses. `Services.GameEditor`'s `AutosaveService` owns the
policy (the timer, the dirty flag, the snapshot); this owns the files. See
`Docs/Issues/AUTOSAVE_HISTORY.md`.

**One (directory, base name) pair names exactly ONE file, and `SaveEnvelope` is what enforces it**:
after writing, it deletes the same base name under every *other* `SerializationType`'s extension.
Without that, converting a level to the binary format left `level.json` beside `level.blob`, and
`PathUtils.FindDataFile` resolves in a fixed order that puts `.json` first - so every edit after the
conversion went
to a file nothing ever read again. Every surviving mode has an extension of its own, so a
conversion always deletes; when two modes shared one (`Json` and the retired `JsonPretty`), the same
code overwrote instead. The deletion runs **after** the write, never before: a failed write
must not take the only copy with it. Which format a save uses is still the caller's argument -
`LevelMetaInfo.LevelFormat`/`MetaFormat` (what the files on disk *are*, resolved by extension at
load, carried over by `WithLevelFormat`/`WithMetaFormat`) for a level, and
`GameEditorSettings.Serialization.LevelMode`/`Serialization.ResourcesMode` (the author's
per-device preference) for a new level and a library export respectively. The clipboard has no such
setting: it carries TEXT, so a blob has no form to take there and there is only one JSON.
`Utils/SerializationModeUtils` is the display/index half every mode dropdown maps through - its
`Choices` order IS the mapping, since UI Toolkit dropdowns here bind by `index`.

## Other central services

- `PrefabMaterializer` - placing (or editing) a prefab instance writes real, permanent,
  positively-id'd copies of the referenced `Prefab` template's objects directly into the hosting
  scope's own `Objects` dictionary (a level's `GameLevel`, or another `Prefab`'s own template if the
  placement is nested), minted from that scope's own `IObjectIdCounter`. A materialized child is
  therefore an entirely ordinary object to every other system (`LevelStateBuilder` never calls this
  service). **There IS a load-time step now, and it is not this class**: the copies stopped reaching
  the file, and `BH.SDK.Utils.PrefabVirtualizationUtils` drops them before a write and rebuilds them
  after a read (`FileLoaderService.SerializePayload` / `LevelLoaderService`). The division that
  matters - **this class MINTS outer ids, the expander only reads them back out of
  `placement.ObjectIds` and refuses rather than inventing one**; ids are born at edit time, which is
  what makes the table in the file authoritative. `Docs/Issues/PREFAB_VIRTUALIZATION_HISTORY.md` is the
  record. `MaterializePlacement`/
  `DestroyPlacement` are called by `GameEditor`'s `OpLevelObjectPrefabId` when a placement's
  `PrefabId` changes; `Resync` is called after any edit lands inside a prefab template (see
  `Services.GameEditor`'s `EditorExtensions` hook) and recursively propagates the change to every
  placement of that template anywhere in the level, including nested inside other prefab templates,
  up to `ResourceSettings.PrefabsMaxInheritanceLevel`. `TryFindOwningPlacement(IObjectScope,
  ObjectId, out PrefabObject)` is the reverse lookup (a linear scan; the overload taking a
  `Utils/PlacementOwnerIndex` answers from a one-pass index instead, for read-only UI passes only) - given a materialized child's outer id, find
  which placement owns it; used by the in-game editor's "jump to owning placement" inspector action
  and, more importantly, by `GameEditor`'s `ModificationRecorder` to decide whether a direct edit on
  some object should become a per-instance override.
  - **`PrefabRootUtils.ApplyRoot` runs FIRST, outside the loop, onto the placement itself.** A
    template owns its root (`Prefab.Root`) and the placement IS that root's materialization, so the
    template-owned half - `Name` plus the seven positional tracks - is written onto the placement on
    every materialize and every resync, while `Span`/`Active`/`Layer` stay the placement's own. It is
    outside the loop because the root is a FIELD and never an entry in `Objects`: one in that
    dictionary would be minted as an ordinary object UNDER the placement, costing a transform and a
    level of depth per placement. **No frame offset is applied to it** - the root has no span anybody
    reads and the placement's own span is the anchor being added, so shifting it would count the
    origin twice. The consequence for the editor is the one to remember: every template-owned field
    of a placement is rewritten on every resync, so a dragged placement keeps its position only
    through a `Modification` keyed to `ObjectId.PrefabRoot` (`GameEditor`'s `ModificationRecorder`).
    `Docs/Issues/PREFAB_ROOT_HISTORY.md` is the record.
  - **`ApplyModifications` (private, but the reason per-instance overrides survive at all)**
    re-applies every `placement.Modifications` entry (`outerObj.Apply(modification)`) on top of the
    freshly-copied template objects at the end of *both* `MaterializePlacement` and each `Resync`ed
    placement - the pipeline is always "discard the copy, re-copy from template, re-apply
    overrides", never an in-place patch. Any new code path that rebuilds a placement's materialized
    subtree must end the same way or every override on that placement silently disappears. Entries
    whose template-inner id or outer id no longer resolves are skipped, and `Resync` additionally
    garbage-collects `Modifications` keyed on a template object that no longer exists - otherwise
    deleting an object from a template would strand an unreachable, never-cleaned-up override.
  - **Materialization is depth-checked** (`RefuseTooDeep` → `Utils/HierarchyMath.WouldExceedDepth`):
    a template's own internal nesting stacks onto the placement's depth, and nested templates stack
    again, so this is one of the two edits that can push a chain past `LevelRules.MaxObjectDepth`
    (reparenting is the other). Past that cap the runtime composes an object against a mid-chain
    ancestor instead of its root - drawn, but in the wrong place, with nothing thrown. A refused
    `MaterializePlacement` materializes **nothing**; a refused `ResyncPlacement` additionally
    **destroys** the copies it already had, since keeping them would keep rendering the shape being
    refused.
  - **`WouldCreateCycle(hostPrefabId, candidatePrefabId, level)`** is checked once per edge as it's
    added (`OpLevelObjectPrefabId`), not by re-validating the whole graph - the existing graph is
    assumed already acyclic. A level-hosted placement (`hostPrefabId == null`) can never create a
    prefab cycle; the transitive scan is bounded by `ResourceSettings.PrefabsMaxInheritanceLevel`.
- `GameResourceMetaRegistry` - resolves a game-defined resource id to the `GameResourceMetaScriptable`
  covering it (linear scan over that family's list - the assets number in the tens, the ids they
  cover in the hundreds). **A miss is not an error**: colliders/themes/effects have no list at all,
  and even a covered family may hold ids that are the game's own work, so `TryGet` returning false
  means "nothing to credit" and no caller logs it. `GetAll(ResourceType)` backs the credits screen,
  which lists **every** licensing asset rather than only the ones a level uses: narrowing it would
  mean opening `level.json`, and `metadata.json` exists precisely so presenting a level costs
  nothing. Pairs with `Utils/LicensingDisplayUtils` (the display strings both the in-game editor
  and the level preview show).
- `LocalizationService` - the active language (`GeneralSettings.Language`, empty = follow the device)
  and `Resolve(IString)`. The resolution itself is a pure `Extensions/LevelStateValuesExtensions
  .ToStringItem(IString, languageCode)` with a real fallback chain - exact code, then the language
  without its region (`pt-BR` → `pt`), then `ValueRules.DefaultLanguageCode`, then the first authored
  entry, then empty. It never gives up on showing something: a level authored in one language and
  read in another is the ordinary case, and a blank line explains nothing. No event here -
  `GameData.OnSettingsChanged` already exists, and `Services.Root`'s `SettingsApplier` is what turns
  it into `SetLanguage` + `LevelState.Texts.RefreshLanguage`. `TextsGroup` holds a reference to this
  service, which is why `LevelState`'s constructor takes one.
  - The glyph-atlas warm-up sets that the old `FontCharacterCache` used to compute are now authored
    data: `LevelHints.FontCharacters` in the SDK, built by `BH.SDK.Services.FontCharacterService`,
    refreshed by the editor on save and by the `gen_font_cache` generator on demand. The runtime
    never recomputes them and treats an absent set as "warm nothing".
- `Services/Pools/BaseIdPool<TId>` subclasses (`InframeObjectIdPool`/`InframeEffectIdPool`) - issue/
  recycle the negative-range/Guid ids used by inframe objects (see "Inframe objects" above); `Get`/
  `Return` are the only entry points, never construct an inframe id by hand.
