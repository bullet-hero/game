# AGENTS.md - `Assets/Code/Services/GameEditor/Services/Search`

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder
map and the assembly-wide conventions. This file is folder-local.

## Engine there, editor here

**The engine lives in `Services.Shared`** (`Services/Shared/Search/`: `SearchService`,
`SearchIndexService`, `SearchSourceRegistry`, the `ISearchSource`/`ISearchProvider` contracts, the
cell and filter bar). The index is a passive store; `Services/Search/EditorSearchInvalidator.cs`
drives it for a level being EDITED. **What crosses the boundary is the ANSWER, never the question** -
`SearchInvalidation` (operation -> stale domains + moved objects) stays here, and `SearchService` takes
an `ISearchLimits` (`EditorSettings.SearchGroup`), never `EditorSettings`.

Here: the twelve providers under `Sources/`, `SearchNavigationService`,
`EditorCommand`/`EditorCommandIds`/`EditorCommandRegistry`, `SearchPaletteMode`, `SearchPickerRequest`,
`ThemeMatrixPreview`, and both surfaces (`SearchPaletteView`, `SearchPickerView`).

## Invariants and traps

- **Three surfaces, one pipeline; what differs is what choosing DOES** - content search selects and
  moves the playhead, command search runs, a picker hands a payload back and moves nothing.
  `SearchDomain.ShareDestination`: `ShareView` sets `Subject` and invalidates before every opening.
- **Two palette buttons, no prefixes**; `SearchQueryParser` knows only `:120` and `tag:`/`!tag:`.
  Resources are in neither palette - only pickers search them.
- **`SearchOrigin` is a FILTER, never a rank** - nothing in `SearchService.IsBetter` reads it; a
  resource provider numbers BOTH tiers with one running `SearchEntry.Order` and sets `origin:` on both.
- **Origin chips and badge only where `ISearchProvider.OfferedOrigins` has 2+ bits** - count bits,
  never compare with `SearchOriginMask.All`; a provider names its tiers explicitly (`Game | Level`).
- **A narrowed kind/origin mask drops a `None` entry** (the `SpanFilter` rule).
- **A Library pick IMPORTS, in the caller's undo step** - `LevelPrefabsService.StageFromLibraryAsync`
  or `Services/LibraryPickStaging` into the caller's `GroupBuilder`, or the level gets a dangling id.
- **`InFrame`/`Disabled` are per-query tags** (`ISearchLiveTagSource`), never indexed; a tag nothing
  sets is offered by nothing (`Unused`, `HasOverrides`, `Opaque`, `Transparent`).
- **Shape facets decode in `ShapeSearchProvider`** (`ISearchScopedFilter`), never in `SearchQuery`;
  options come from `ShapeCatalogService`, never written out.
- **`SearchFilterBar` chips are built per opening** (`Configure(kinds, tags)`).
- **Index**: objects alone are patched by id (`IPatchableSearchSource`), a patch is a RE-READ; an
  unrecognised operation dirties `Content`; keyframe families dirty nothing (audio: `AudioTrack`).
- **No Marker/Beat/Keyframe domain** - `SearchPayload` must grow before a keyframe can be one.

## Docs

| Question | File |
|---|---|
| three surfaces, what was removed, Library tier, invalidation, providers | `Docs/Editor/SEARCH_PROVIDERS.md` |
| engine contracts, the four filter axes, shape facets, index, ranking | `Docs/Architecture/SEARCH.md` |
