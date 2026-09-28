# WORKSHOP_COLLECTIONS_PLAN

> Feasibility and the reasoning behind every decision below: `Docs/Issues/WORKSHOP_COLLECTIONS_ANALYSIS.md`.
> Decisions taken by the author on 2026-09-29. Written for an executor who was not in that conversation.

## Goal

A player can build, keep, archive, import and publish **collections** - folders holding any of the
seven resource kinds (internal: prefab, theme, shape, effect; external: texture, font, audio) - and
a Steam build can publish both levels and collections to the Workshop and read both back.

## Context

- `Docs/Issues/WORKSHOP_COLLECTIONS_ANALYSIS.md` is the feasibility record; read it first. Short
  version: Workshop is read-only today and assumes one item = one level; a non-level folder is
  dropped silently by `LevelsCache.RegisterLoad`. Device libraries exist for the four internal kinds
  only, one writable folder each (`persistentData/resources/<kind>/`). Nothing computes a dependency
  closure; external ids are level-local ints and must be remapped on every import. No upload code
  exists anywhere (the level editor's Publication tab is an "In development" placeholder).
- **Decisions already taken by the author** (do not re-open):
  1. ONE Workshop item kind for resources: "collection". Its contents are expressed by tags.
  2. Licensing of guid resources inside a level: `ResourceMeta` is widened to cover theme, effect,
     shape and prefab. That is a `LevelMeta` generation change, and it is **folded into the unreleased
     generation `V2_SimplifyEntrance`** rather than taking a new `V3` - no build with `Current = 2`
     has shipped (latest client tag is `gv1.0.0`). Step 1.1 re-checks that precondition.
  3. Import conflicts: equal content = nothing to do; different = author picks "keep the level's" or
     "import as a copy" (new guid). No silent winner, no throw.
  4. Collections are read-only except the player's own local ones; "copy into my collection" is the
     edit path for anything else.
  5. Level upload is built in the same work as collection upload.
  6. Storage: collections live at `persistentData/resources/collections/<collection-guid>/`. The
     personal library stays at `persistentData/resources/{prefabs,themes,shapes,effects}/`
     untouched - no file of a player's moves.
  7. Workshop collections are read in place (`workshop/content/<appid>/<item>/`), never copied.
  8. UI: a **Library** tab in `EditorSettingsScreen` (second narrow column of kind buttons,
     list to the right); a **Collections** tab in `LevelSettingsScreen` after Prefabs (import +
     build); the existing **Publication** tab is filled for level upload. Search gets a Library
     tier for all four internal kinds.
- **Must not break**: Rule 11 (every other domain keeps its generation; old files still open),
  "a level is a folder" (a level never references a collection - import always copies), Android/iOS
  as first-class (everything except the Steam transport works without Steam), `Specifics` layering
  (Services never names a `Specifics` type), the busy slot for every write.
- **Rules that bind the executor**: Rule 2 (never commit), Rule 3 (English in repo, no em/en dash),
  Rule 5 (no new `.asmdef` - none is needed: every piece lands in an existing assembly), Rule 8
  (three attributes on every test), Rule 10 (`Docs/NAMING.md` before every new JSON key), Rule 11 and
  `Docs/VERSION-BUMP.md`, `.claude/rules/ui-toolkit.md`, `Assets/Addressables/CLAUDE.md` for every
  string, `DocsPublic/CLAUDE.md` for public pages.

## Terms used below

- **Kind**: one of the seven resource kinds. Internal kinds have `Guid` ids and a `ModelDomain`;
  external kinds have level-local `int` ids and bytes on disk.
- **Root**: one place entries are read from, with an id string and `IsWritable`. Roots: `library`
  (the personal library, writable), `local` (`resources/collections/`, writable), `workshop`
  (read-only, Steam builds only).
- **Closure**: the set of user resources a selection reaches, across kinds.

---

## Phase 0 - defects found by the analysis (independent, do first)

0.1 Library `Fetch` (all four `Services.Root/Services/*LibraryService.cs`): after loading, compare
    the payload's own id with the file-name id; on mismatch log a warning and skip, exactly like the
    `NewerGenerationException` branch.
0.2 `BH.SDK/Utils/ResourceReferenceUtils.CountShapeReferences`: also count
    `EffectData.Core.ParticleShapeId` (level `Resources.Effects`). Add a case to
    `Tests/ResourceReferenceUtilsTests`.
0.3 `LevelPrefabsService.AddFromLibrary` throws on an existing id while `TryStageFromLibrary` keeps
    the level's copy silently. Leave both as they are for now - Phase 3.4 replaces both with the
    conflict policy - but add a `// Replaced by the conflict policy of WORKSHOP_COLLECTIONS_PLAN` note
    only if Phase 3 is not executed in the same session.
0.4 Stale comments: `LevelResources` header ("only negative-id entries" - four of seven ids are
    guids), `ThemeDisplayUtils` id ranges, `PrefabLibraryService` "Collider" tier, `Resource.cs` /
    `ResourceKey.cs` "addressable key", `BUILD_SPECIFICATIONS.md` `AwaitPumped` pump wording.
0.5 `Docs/TODO-TRIAGE.md` "Steam workshop folder" entry: remove (the resolver ships).
0.6 Check (read-only) whether a library prefab file carries materialized copies (`FileLoaderService`
    `SerializePayload` thins only a `Level`). If it does, make `SaveEnvelope<Prefab>` run
    `PrefabVirtualizationUtils.Thin` on a copy, and loading re-`Expand`. Record the answer in the
    analysis file either way.

Verify: `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj` green (NOT `BH.SDK.csproj`,
which runs zero tests); Pinpoint EditMode run of any changed Unity-side test.

---

## Phase 1 - SDK (BCL-only; must work on in-memory models, not only files)

### 1.1 `ResourceMeta` covers guid kinds; `LevelMeta` moves to generation 2

Precondition: `git tag -l "gv*"` shows nothing newer than `gv1.0.0`, and the author confirms no
Steam beta branch carried a `Current = 2` build. If either fails, STOP and report - the fold is then
illegal and a `V3` is needed.

1. `Models/Enums/Resources/ResourceType.cs`: append `Theme = 5, Effect = 6, Shape = 7, Prefab = 8`.
2. `Models/Meta/ResourceMeta.cs`: append (last, per its own ordering note) `ResourceGuid` of type
   `Guid`, default `Guid.Empty`. Key per `Docs/NAMING.md`.
3. Replace the `[RuleIPrimitiveIntMax(TypedResourceId.MaxUserDefinedValue)]` on `ResourceId` with a
   class-level rule (derive `BaseObjectRuleAttribute`, pattern `RuleAnyDeviceActiveAttribute`):
   int kinds need `ResourceId <= -1` and `ResourceGuid == Empty`; guid kinds need `ResourceId == 0`
   and `ResourceGuid != Empty`. If the Roslyn `ValidationGenerator` has to learn the new attribute,
   use the `roslyn-rebuild` skill.
4. Snapshot: `Versions/V1/LevelMetaV1.cs` (`[ModelGeneration(ModelDomains.LevelMeta,
   ModelGenerations.V1_AlphaRelease)]`) with `ResourcesMeta` typed as a frozen leaf
   `Versions/V1/ResourceMetaV1.cs` (`[GenerateModel]`, no `[ModelGeneration]`). Read
   `Versions/README.md` first; copy the shape of `LevelStatisticsV1` / `RunProfileV1`.
5. Migrator `Versions/V1/Migrations/LevelMetaV1ToV2.cs : ModelMigration<LevelMetaV1, LevelMeta>`:
   copy every member; each `ResourceMetaV1` becomes a `ResourceMeta` with `ResourceGuid = Empty`.
6. `LevelMeta`'s attribute -> `ModelGenerations.V2_SimplifyEntrance`. Extend that constant's
   `<summary>` with "`LevelMeta` records licensing for guid resources". Add one line to
   `Docs/VERSION-BUMP.md` "After release" explaining that a generation not yet in any shipped build
   may take further domains, and that this was done once, for `LevelMeta`, on 2026-09-29.
7. `Publishing/PublishReadinessAnalyzer`: widen the `(ResourceType, int)` sets to a key that also
   carries the guid, and walk `Themes`, `Effects`, `CompositeShapes`, `Prefabs` for orphans.
8. Re-bake builtin levels (`Core/Editor/Builtin/BuiltinLevelBaker`) and re-save `TestLevels/BotCorpus`
   per VERSION-BUMP step 6 - **ask the author before either**, both are Unity mutations.

Tests: a `LevelMetaMigrationTests` fixture (V1 JSON with two resource records -> V2, guid empty);
rule tests for the four legal/illegal combinations; analyzer orphan tests for a guid kind.
Verify with the VERSION-BUMP "Verify" block.

### 1.2 One reference graph

New `Utils/ResourceGraph.cs`: enumerates every reference edge `(owner, kind, id)` over a
`LevelResources` (+ optional `Level` for level-scope objects, events and audio tracks). Edges -
everything `ResourceReferenceUtils` walks, plus `EffectData.Core.ParticleShapeId`, plus every
id-valued `Modification` on a `PrefabObject` (`ModificationFields` for ShapeId, ColliderId,
TextureResourceId, FontResourceId, EffectId), plus nested `PrefabObject.PrefabId`.
Refactor `ResourceReferenceUtils` counts onto it (behaviour unchanged except 0.2).
Test: one model touching every reference field; assert the graph yields each exactly once.

### 1.3 Closure and remap

- `Utils/ResourceClosure.cs`: `ResourceSet Collect(LevelResources source, ResourceSet roots)` -
  transitive over `ResourceGraph`, game-defined ids excluded (positive ints; guids not present in
  `source`).
- `Utils/ResourceRemap.cs`: per-kind `int -> int` maps and `Guid -> Guid` maps; `Apply(model)`
  rewrites every edge of `ResourceGraph` in a `Prefab` / `EffectData` (must share the edge list -
  the 1.2 test covers both).
- `Utils/ResourceContentEquality.cs`: equality by canonical serialized bytes (JSON, same serializer
  settings as `FileLoaderService`), ids excluded.

### 1.4 The collection model

- `Models/Primitives/CollectionId.cs` (guid, pattern of `ThemeId`).
- `Models/Collections/Collection.cs`: `[ModelGeneration(ModelDomains.Collection,
  ModelGenerations.V2_SimplifyEntrance)]` (new domain - NOT a bump; add `Collection` to
  `ModelDomains`). Members: `CollectionId`, `Name` (IString), `Description` (IString), `Authors`
  (`List<Author>`), `License` (ILicense), `Textures` / `Fonts` / `Audios` (same dictionaries and
  types as `LevelResources`; `ResourceKey` with `LevelPath` uri is read relative to the collection
  root), `ResourcesMeta` (`List<ResourceMeta>`, now guid-capable). Keys per `Docs/NAMING.md`.
- `FileNames`: `CollectionsDirectory = "collections"`, `CollectionFileBaseName = "collection"`,
  `MediaDirectory = "media"`, `CoverFileName = "cover.png"`.
- On-disk layout (the internal kind folders reuse `ThemesDirectory` etc. and the existing envelope
  format byte for byte):

```
resources/collections/<collection-guid>/
  collection.json | collection.bson
  cover.png                     optional
  prefabs/<guid>.json  themes/<guid>.json  shapes/<guid>.json  effects/<guid>.json
  media/<files>
```

### 1.5 Reader, writer, archive (over `IContentStore`)

- `Services/Collections/CollectionReader.cs`: reads manifest + every entry; per entry a newer
  generation or a file-name/payload id mismatch is skipped and reported, never thrown. Failures are
  values, like `LevelArchiveReader`.
- `Services/Collections/CollectionWriter.cs`: writes manifest, entries, media; copies only files the
  manifest references.
- `Services/Collections/CollectionArchive.cs`: pack/unpack through `TarGzService` / `ZipService`,
  format sniffed from bytes; refuse (as a value) when no `collection.*` sits at the archive root;
  obey `ArchiveLimits`.

### 1.6 Import and export planners (pure)

- `CollectionImportPlanner.Plan(LevelResources target, Collection c, CollectionContent content,
  ResourceSet selection)` -> `ImportPlan`: closure inside the collection; for each internal entry
  `New | Identical | Conflict`; fresh negative ids for every external entry (reuse the allocation
  rule of `LevelResourcesService.NextUserResourceId`, moved into the SDK if it is not there); the
  `ResourceRemap`; files to copy (source path -> unique name in the level folder); `ResourceMeta`
  records to add (guid kinds included).
- `ImportPlan.Resolve(conflictAnswers)` -> final models (conflict "copy" = new guid added to the
  remap before `Apply`).
- `CollectionExportPlanner.Plan(Level level, LevelMeta meta, ResourceSet selection)` -> closure,
  collection-local ids for externals, media files, meta records.

Tests: one fixture per planner; the critical cases - prefab with nested prefab + custom shape +
texture imported into a level that already has texture `-1` and the same prefab with different
content.

---

## Phase 2 - roots and sources (Core, Services.Shared, Services.Root, Specifics)

2.1 `Core/Utils/PathUtils.GetCollectionsDirectoryInfo()` -> `resources/collections`.
2.2 `Core/Models/Collections/ICollectionSource` (mirror of `ILevelSource`: `Id`, `IsWritable`,
    `CollectAsync(List<CollectionSourceEntry>, token)`; entry = source id + directory + confidence).
    `DirectoryCollectionSource` for `local`.
2.3 Workshop split (pure half first):
    - `Specifics.Shared/Steam/WorkshopItemKind.cs` + `WorkshopItemClassifier.Classify(fileNames)`:
      `metadata.*` -> Level, `collection.*` -> Collection, else Unknown. Tests in
      `Specifics.Shared.Tests`.
    - `Specifics.Steam`: extract the query + disk + merge half of `SteamWorkshopLevelSource` into
      `SteamWorkshopItems` (yields folders + confidence). `SteamWorkshopLevelSource` keeps only
      Level-classified folders; new `SteamWorkshopCollectionSource` keeps Collection ones.
    - Seam: `Services.Shared/Steam/SteamWorkshopSourceProvider` gains a `CollectionProvider`
      delegate installed by `SteamWorkshopInstaller` (same `SubsystemRegistration` reset).
2.4 `LevelsCache.RegisterLoad`: a folder with no `metadata.*` logs once at debug level with its path
    instead of vanishing silently.
2.5 `Services.Root/Services/CollectionsService` (registered in `RootScope`): builds sources like
    `BuildLevelSources` (local + workshop from `BuildSpec`), `Fetch`, `List`, `EntriesUpdated`
    (UniRx Subject), `Create`, `SaveManifest`, `Delete` (writable only), `ImportArchiveAsync`,
    `ExportArchiveAsync`, `CopyEntriesAsync(fromRoot, toCollection, selection)` (closure). Every
    write under `BusyGateService.TryEnter`.

## Phase 3 - one generic library, search

3.1 `Services.Root/Services/ResourceLibrary<TId, TModel>`: reads the `library` root plus every
    collection's folder for that kind; entries are `LibraryEntry<TModel>` (model, root id,
    collection id or none, `IsWritable`), keyed by `(root, collection, id)`. `Save`/`Delete` only on
    writable roots. The four existing services become thin subclasses (keep names - they are
    injected widely). External kinds get read-only `ExternalResourceLibrary` views over collections.
3.2 Replace the four `*LibraryBrowserView` (95% identical) by one `LibraryBrowserView<T>` with source
    chips (pattern: `Shared/Levels/LevelBrowserView.BuildSourceChips`, label key
    `root_level-source_<id>` style) and delete with `DangerousActionView` confirmation.
3.3 Picking an entry imports its **closure** from its own collection through the Phase 1.6 planner.
3.4 Conflicts: new `ResourceConflictView` (unmanaged, modal, `bg1` window) listing conflicting
    entries with "keep level's" / "import as copy" per row + apply-to-all. Replaces both 0.3 paths.
3.5 One undo step: the resource adds and the `ResourcesMeta` additions go through one composite
    operation (the same grouping `TryStageFromLibrary` uses; `OpMetaResourcesMeta` for the meta half).
3.6 Search: Theme/Shape/Effect providers gain `SearchOriginMask.Library` exactly like
    `PrefabSearchProvider` (`Utils/PrefabSearchEntries`), entries show their collection name;
    `EditorSearchInvalidator` subscribes to every library's `EntriesUpdated` and to
    `CollectionsService.EntriesUpdated`; staging reuses 3.3.

## Phase 4 - UI (read `.claude/rules/ui-toolkit.md` first; strings via `Assets/Addressables/CLAUDE.md`)

4.1 **Library tab** in `Assets/UI Toolkit/UXML/Editor/EditorSettingsScreen.uxml`: nav button after
    "Create Level" (reuse an existing icon; the author may swap it), `library-view` with a second
    narrow `nav-column` of kind buttons - Collections | Prefabs, Themes, Shapes, Effects | Textures,
    Fonts, Audio (dividers as in `LevelSettingsScreen`) - and the list to the right. Screen numbers
    go in `EditorSettingsStyle.uss`. View class in `Services/GameEditor/Views/`, registered where
    the other EditorSettings views are.
    - Kind pages: source chips, list rows (name, preview where one exists, source, license line),
      delete (writable only, confirmed), "copy to collection..." (picks a writable collection,
      closure).
    - Collections page: New, Import archive (`FileSystemService.OpenFileAsync`; Android SAF path as
      `LevelArchiveService` does), per row: Open, Export archive (`SaveFileAsync`), Publish/Update
      (visible only when the Steam seam is installed; Phase 5), Delete (local only, confirmed).
    - Collection detail: manifest editing (name, description, authors, license, cover) reusing the
      level Metadata tab's author/license controls; contents by kind with "remove from collection".
4.2 **Collections tab** in `LevelSettingsScreen.uxml` after Prefabs (`collections-view`), view in
    `Services/GameEditor/Views/`:
    - Import: collection list with source chips -> open -> checklist by kind -> "Import selected"
      showing "+N dependencies" from the plan -> conflict view if needed -> one undo step.
    - Build: "Collection from level resources" -> checklist over all seven kinds -> target (new or
      existing writable collection) -> export planner -> write.
4.3 **Publication tab** (`publication-view`, `LevelSettingsView`): profile select (`PublishProfile`
    presets), `PublishReadinessAnalyzer` report (errors / warnings / advice), visibility, changelog,
    preview = level logo, derived tags (read-only), Publish/Update (`BusyButtonView`, disabled on
    errors or no Steam), progress, result with "open item page". Non-Steam build: report only plus a
    line pointing at archive export.
4.4 Strings: every key in `DocsPublic/game/{en,ru,zh}.yaml`, then the `localization-sync` skill.
    Hints (`hint_*`) for the three new tabs via the `kostya-churakov-style` skill.

## Phase 5 - Workshop upload (Specifics.Steam behind a seam)

5.1 Pure half in `Specifics.Shared/Steam/` (tested):
    - `WorkshopTags.For(kind, contentKinds)` -> `level` or `collection` + `prefabs`, `themes`,
      `shapes`, `effects`, `textures`, `fonts`, `audio` (only the non-empty ones).
    - `WorkshopKeyValues`: `bhid` = LevelId / CollectionId guid string, `mg` = the generation
      written, `kind` = `level|collection`.
    - `WorkshopRequestValidator`: title <= 128 chars, description <= 8000, preview <= 1 MB and
      png/jpg, each tag <= 255 chars, content folder non-empty.
5.2 Seam `Services.Shared/Steam/SteamWorkshopPublisher`: static delegates `FindOwnedAsync(bhid)` and
    `PublishAsync(WorkshopPublishRequest, IProgress<float>, token) -> WorkshopPublishResult`;
    installed by `SteamWorkshopInstaller`, reset on `SubsystemRegistration`.
5.3 `Specifics.Steam/SteamWorkshopPublisherImpl`:
    - Find: `Query.Items.WhereUserPublished(SteamClient.SteamId).WithKeyValueTag("bhid", id)
      .WithKeyValueTags(true)` - update that item if found, create otherwise. Never store the
      published file id in a model.
    - Create `Ugc.Editor.NewCommunityFile`, update `new Ugc.Editor(fileId)`; then `WithTitle`,
      `WithDescription`, `WithContent(stagingDir)`, `WithPreviewFile`, `WithTag` x N,
      `AddKeyValueTag` (after `RemoveKeyValueTags` on update), `WithChangeLog`, visibility,
      `SubmitAsync(progress)` awaited through `SteamRuntime.AwaitPumped`.
    - `NeedsWorkshopAgreement` -> open `steam://url/CommunityFilePage/<id>` in the overlay and
      report it; success is still success.
    - Refuse to update an item whose `Owner` is not the current user (answer "publish as new").
5.4 Staging (`Application.temporaryCachePath/workshop-staging/<bhid>/`, cleared before and after):
    levels through `LevelArchiveWriter.WriteFolderAsync` unencrypted (drops unreferenced files,
    collects absolute ones); protected levels are refused by readiness. Collections through
    `CollectionWriter`.
5.5 Readiness: levels - `PublishReadinessAnalyzer` with the chosen profile. Collections - new
    `Publishing/CollectionReadinessAnalyzer` (license set, every media file present, closure complete
    inside the collection, size cap from the profile). Errors block.

## Phase 6 - documentation

6.1 `DocsPublic` (en, ru, zh; `bullet-hero-text-style`, then `compare-translations`): a collections
    page and a Library page under `2_editor`, a publishing page; rewrite "Sharing a level later" in
    `2_editor/7_reference/2_metadata-and-sharing.md`; Workshop part of `1_game/2_playing-levels.md`.
6.2 Repo docs: `Assets/Code/Specifics/CLAUDE.md` (new files, second seam),
    `Services/Shared/Steam/CLAUDE.md`, `Docs/Architecture/BUILD_SPECIFICATIONS.md` (Workshop now
    reads and writes two kinds), `BH.SDK/Models/Resources/CLAUDE.md` (collections, graph, closure),
    `Docs/Issues/MODDING_ANALYSIS.md` tier A -> "built as collections, see plan",
    `WORKSHOP_COLLECTIONS_ANALYSIS.md` status line.

## Verification

- SDK: `dotnet test Assets/Plugins/BH.SDK/Tests/BH.SDK.Tests.csproj` - all green, count up by the
  new fixtures.
- Unity (after `refresh_unity` and the domain reload): VERSION-BUMP verify block; Pinpoint
  assemblies run for `Specifics.Shared.Tests`, `Core.Tests`, `Services.*` tests touched; then Broad.
- By hand (author):
  1. Open an old (V1) level with credited textures - it opens; save; `metadata.json` has `"g": 2`.
  2. Editor -> Library -> Collections -> New; open it, set name/license; Prefabs page -> copy a
     prefab that uses a custom shape and a texture into it; the folder under
     `resources/collections/<guid>/` holds the prefab, the shape and `media/<texture>`.
  3. Export that collection to `.zip`, delete it, import the `.zip` - it is back.
  4. Open another level whose texture `-1` exists -> Collections tab -> import the prefab: shape and
     texture arrive with a new id, the prefab draws textured, one Ctrl+Z removes all of it.
  5. Import it again after editing the prefab in the collection -> conflict view appears.
  6. Steam build: Publication tab on a level -> Publish; item appears on the Workshop with tags
     `level`; publish again -> same item updated, not duplicated. Same for the collection (tags
     `collection`, `prefabs`, `shapes`, `textures`). Subscribe from a second account -> the level in
     the level browser, the collection in Library under the `workshop` chip.

## Out of scope

- A level referencing a collection (never - levels copy).
- Valve's own Workshop "collections" (`Ugc.Editor.NewCollection`, lists of items) - unrelated.
- Item dependencies (`Item.AddDependency`), builtin collections in StreamingAssets, a writable
  personal library for textures/fonts/audio, server-side moderation (`LICENSING-STRATEGY.md`),
  deleting a Workshop item from the game, encrypted/protected content on the Workshop.

---

## Appendix - how to do the Workshop correctly

Steamworks partner site (the author, once, before Phase 5 is tested):
- Workshop -> General: enable UGC file transfer via `ISteamUGC`; set the per-user cloud quota to
  something that fits large levels (audio dominates).
- Workshop -> Visibility: keep "developers only" until the flow is verified, then public.
- Workshop -> Tags: declare `level`, `collection`, `prefabs`, `themes`, `shapes`, `effects`,
  `textures`, `fonts`, `audio` so the web browser offers them as filters. Tags are also accepted
  undeclared by the API, but only declared ones become web filters.
- Legal: Workshop Legal Agreement enabled - an item stays hidden until its author accepts it
  (`NeedsWorkshopAgreement`).

In code:
- **Identity is ours, not Steam's**: `bhid` key-value tag = LevelId/CollectionId. Find-before-publish
  by `bhid` among the user's own items is what turns a second press into an update instead of a
  duplicate, with nothing stored in a file that a copy of the level would carry.
- **Upload a staged folder, never the live one**: the level folder can hold unreferenced files,
  absolute-path media and backups; the archive writer's folder mode produces exactly what the level
  references.
- **Tags describe, key-values identify**: tags are for filtering (kind + content kinds), key-values
  for machines (`bhid`, `mg`, `kind`). `mg` lets a client mark an item it cannot open before
  downloading it.
- **Preview <= 1 MB**; title <= 128; description <= 8000; each tag <= 255 - validate before submit so
  the failure is ours and readable.
- **Owner check before update**; a subscriber's local copy must publish as new (after the licence
  check says it may).
- **Await through `SteamRuntime.AwaitPumped`**, one publish at a time (busy slot), progress reported.
- **Read side stays as it is**: subscribed query first, disk scan second, classification by marker
  file, `Confirmed/NotListed/Unverified` confidence for both kinds.
- **Naming clash**: Steam has its own "Collections" (curated lists of items). Our tag `collection`
  and the UI word "Collection" mean a content item; the public docs page must say so in one line.

---

## Execution record (2026-09-29)

Executed in one session, phases 0-6. What differs from the text above, and what is still open:

- **Phase 1.1 step 8 - done by a scripted re-save** of `metadata.*` alone (2026-09-29 03:08), not by
  `BuiltinLevelBaker.Sync`: Sync copies the author's persistentData working copy over the shipped
  folder, and only `LevelMeta` moved. All seven files (2 builtin, 5 BotCorpus) are at `"g":2`, and the
  only differences from generation 1 are the new defaults (`resource_guid` empty, `ai_generated` 0).
  `ValidationParityTests`, `BuiltinLevelBakerTests` and the VERSION-BUMP verify block pass on them.
- **Facepunch has no `WithKeyValueTag(key)` query filter.** The owned-item lookup is
  `AddRequiredKeyValueTag(bhid, value)` + `WithKeyValueTags(true)` over `WhereUserPublished`.
- **5.2's `FindOwnedAsync` seam delegate was not added**: the find runs inside the Steam half, next to
  the submit it feeds; the seam carries `Publisher` and `OpenItemPage` only.
- **`ResourceContentEquality` (1.3) was not written**: identity is the generated model `Equals`, which
  already compares content member by member, ids included on purpose (same id + different content is
  exactly the conflict).
- **The Library tab and the Collections/Publication tabs are built in code** inside hosts that carry
  only their header and `?` hint; screen numbers stayed out of `EditorSettingsStyle.uss`.
- **Localization keys built from a prefix fail the key grammar**, so every derived key is spelled out
  in a switch (`LibraryView.KindKey`, `PublishReportRows.ProfileName`/`VisibilityName`).
- **`Specifics.Steam` was compile-checked outside Unity** (recipe in `Assets/Code/Specifics/CLAUDE.md`),
  not run: it needs a Steam build and an account.
- Verified: SDK `dotnet test` 2286/2286, Unity EditMode Broad 8064/8064, `Specifics.Shared.Tests` 84/84.
