# CLAUDE.md - Assets/Code/Services/GameEditor/Services/Search

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.


## Search (two surfaces, one engine)

**THE ENGINE LIVES IN `Services.Shared` NOW** - `Services/Shared/Search/` holds `SearchService`,
`SearchIndexService`, `SearchSourceRegistry`, the `ISearchSource`/`ISearchProvider` contracts, the
value types and the shared cell and filter bar. It moved so the menu's level browser could be
built on the same pipeline, and the one thing that had pinned it here was that
`SearchIndexService` subscribed to `LevelEditor.AnyApplied` and `PlayerService.LevelInitialized`
itself. It does not any more: the index is a passive store with a public invalidation API, and
`Services/Search/EditorSearchInvalidator.cs` is what drives it for a level being EDITED.
`SearchInvalidation` stayed here with it - translating a `LevelEditorOperation` into "which
domains are stale and which objects moved" is knowledge about the editor's operation set, and
what crosses the boundary is the ANSWER, never the question. `SearchService` likewise asks for an
`ISearchLimits` rather than for `EditorSettings`; `EditorSettings.SearchGroup` implements it.

What is still here: the twelve providers under `Services/Search/Sources/` (each reads a level
being edited), `SearchNavigationService`, `EditorCommand`/`EditorCommandIds`/`EditorCommandRegistry`,
`SearchPaletteMode`, `SearchPickerRequest`, `ThemeMatrixPreview`, and both surfaces
(`SearchPaletteView`, `SearchPickerView`). One query pipeline serves **three** surfaces, and what
separates them is not the search but what choosing a row DOES. The per-provider
decisions and `SearchNavigationService`: `Docs/Editor/SEARCH_PROVIDERS.md`.

- **Content search** (`SearchPaletteView` in `SearchPaletteMode.Content`, the `search-content`
  button and Ctrl+F) - every object of the active scope plus every audio track. Choosing selects the
  thing and takes the playhead to it (`SearchNavigationService.GoToObject`/`GoToAudioTrack`).
- **Command search** (the same view in `SearchPaletteMode.Commands`, `search-commands` and
  Ctrl+Shift+P) - `EditorCommandRegistry` and nothing else. Choosing runs it.
- **The pickers** (`SearchPickerView`, one modal for nine domains) - locked to one domain by whoever
  opened it. Choosing hands a payload back to the caller; nothing in the editor moves.
  `SearchDomain.ShareDestination` is the one domain that is not content at all: the ways to share a
  level, a collection or a resource (`ShareDestinationSearchProvider`, payload = index in
  `ShareDestinationRegistry`). What it lists depends on the subject, so `ShareView` sets the
  provider's `Subject` and invalidates the domain before every opening; no palette mask reaches it.

Four things about the shape of this are decisions, and three of them are things that were REMOVED:

- **Two buttons, not one palette with a filter.** The author knows whether they want a thing or an
  action before they press anything; a single mixed list made them restate that as a typed prefix,
  in a ranking where a shape preset could outrank the object they were looking for. The `>`/`@`/`#`
  prefixes went with it - `SearchQueryParser` now knows only `:120` (a jump, which no button
  expresses) and the `tag:`/`!tag:` tokens.
- **Resources are in neither palette.** A resource is picked through the field that needs it, by a
  picker that knows what it is filling; "find a shape" answered with "here is the Level Settings tab
  it lives on" was never the question. The eight resource domains still exist - they are what the
  pickers search.
- **The game-defined/user-defined axis is a FILTER, never a rank.** `SearchOrigin` was removed
  outright once and came back as one thing only: two chips in a picker plus a word on the cell's
  badge. Nothing in `SearchService.IsBetter` reads it - each provider still numbers BOTH of its
  tiers with one running `SearchEntry.Order`, which is what keeps the game's own presets in front of
  an untouched picker. Adding a resource provider means remembering that counter *and* setting
  `origin:` on both tiers.
- **`SearchDomain` lost Marker, Beat and Keyframe.** The first two were reachable only from the
  mixed palette and are already navigable on the ruler they are drawn on. The third never had a
  source: a keyframe is a track plus a frame (`KeyId`) and `SearchPayload` holds one int **or** one
  Guid, so the payload has to grow before that domain means anything.

Four filter axes, and they are four because they answer four different questions:

- **Domain** - which collection an entry came from. One per entry, a mask per query, locked by a
  picker (`SearchQuery.LockedDomains`; a lock may only ever NARROW - see `SearchQueryParser`).
- **`SearchContentKind`** - which kind of level content it is (the five `ObjectType`s plus
  AudioTrack). Deliberately NOT the domain axis: a picker asking for an object asks for an object,
  not for a subtype, while content search asks exactly the other question. Only
  `ObjectSearchProvider` and `AudioTrackSearchProvider` answer it; everything else leaves it `None`,
  and a NARROWED mask drops a `None` - outside the question, not the zeroth answer to it, the same
  rule `SpanFilter` applies to an entry with no span.
- **`SearchOrigin`** - whose resource it is: `Game`, `Level` or `Library`, two-state per chip like
  the kinds (all on, narrow by switching one off; switching the last off turns them all back on).
  Set by the eight resource providers alone; a narrowed mask drops a `None` entry, the same rule as
  above. The chips **and the badge** are offered only where `ISearchProvider.OfferedOrigins` holds
  MORE THAN ONE tier - `SearchFilterBar` hides a group of fewer than two chips, and
  `BaseSearchProvider.OriginBadge` blanks the badge under the same condition, so "Level" never
  appears on every row of a domain that has nothing else. That test counts BITS rather than
  comparing against `SearchOriginMask.All`, which is the one thing the third tier broke: a domain
  offering two of three tiers is exactly the prefab case. **A provider therefore names its tiers
  explicitly** (`Game | Level`) - the five that used to declare `All` would otherwise have started
  offering a Library chip that empties their list. A one-tier domain declares its real tier
  (`Texture` → `Level`, `Ease` → `Game`) rather than `None`: the day the game ships a texture of its
  own, that one line is the whole change. Neither palette offers it - neither searches a resource.
- **`Library` is the one tier whose entries are not in the level, and picking one IMPORTS it.**
  `SearchDomain.Prefab`, `Shape`, `Theme` and `Effect` offer it (`PrefabSearchProvider` + `Services.Root`'s
  `PrefabLibraryService`, read once per session through `EnsureFetched` and re-read when
  `EditorSearchInvalidator` sees `EntriesUpdated`); the tier merge itself is
  `Utils/PrefabSearchEntries`, kept out of the provider so it is testable with no disk behind it,
  and an id present in both tiers yields ONE row, the level's. **A caller that offers this domain
  must stage the import in the same undo step as its own edit** - `LevelPrefabsService
  .StageFromLibraryAsync` stages it through `CollectionImportService` into an open `GroupBuilder` - or it
  writes a `PrefabId` the level cannot resolve. The two prefab callers are `InspectorPrefabView
  .OnPrefabPicked` and `EditorView.PlacePrefab`; the other three device libraries (shapes, themes,
  effects) stage through `Services/LibraryPickStaging` (`NeedsImport`, then `Stage` into the caller's
  `GroupBuilder`).
- **`SearchTag`** - what state it is in, three-state per chip (off / require / exclude). `InFrame`
  and `Disabled` are resolved per query rather than indexed (`ISearchLiveTagSource`) - baking
  "is it in the frame being simulated" would invalidate the index on every tick of playback. Four
  declared tags (`Unused`, `HasOverrides`, `Opaque`, `Transparent`) are set by nothing yet and so are
  offered by nothing: a chip that can only ever empty the list reads as the search being broken.

**The shape picker has a fourth axis of its own** (`ShapeFacetFilter` + `Views/Search/ShapeFacetBar`),
and it exists because 497 built-in shapes is the only collection here big enough that typing a name
is not always the fastest way in. Four buttons - Form, Sector, Thickness, Invert - each CYCLING
through its values, Shift stepping back; thirty chips would have taken the room the grid needs.
Every option list is enumerated from `ShapeCatalogService`, never written out, which is the whole
point of an id that IS its parameters: a new form or thickness rung appears in the button on its own.
Slice and Variant are one control because a variant only means anything for a quarter. A composite
(level-authored) shape decodes to nothing, so it survives an unset filter and no other - and the
decode lives in `ShapeSearchProvider` (`ISearchScopedFilter`), never in `SearchQuery`, which stays
pure enough to test against the whole catalogue without a level.

`SearchFilterBar` builds its chips **per opening** (`Configure(kinds, tags)`) rather than drawing
everything it knows while each surface hides what does not apply - that is what replaced the old
`SetDomainsVisible`, and what keeps an unanswerable filter off every surface at once.

Indexing: `SearchIndexService` keeps one collected list per domain, rebuilt whole when dirty and
PATCHED by id for objects alone (`IPatchableSearchSource`) - a rename on a level near
`LevelRules.MaxObjects` cannot afford 262k entries. A patch is a RE-READ, never a delta, so a delete,
an undone creation and a redone one are one case. `SearchInvalidation` maps an applied operation to
what went stale; an operation it does not recognise dirties `Content`, which is coarse and never
wrong. Since nothing indexes a keyframe, the keyframe families now invalidate **nothing** (the audio
one still dirties `AudioTrack`, conservatively - its row is built from the `LevelTrack`).
