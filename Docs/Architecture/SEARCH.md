# Search engine

One query pipeline in `Services.Shared/Search/`, shared by the editor (command palette, resource
pickers) and the menu's level browser. The editor's three surfaces and the provider rules are in
`Docs/Editor/SEARCH_PROVIDERS.md`, the four filter axes below; this file holds the reasons behind
the engine's shapes, which the code carries only as one-line pointers.

## Contracts

- **`ISearchLimits` is one number behind an interface.** `SearchService` once took `EditorSettings`
  whole to read `Search.MaxResults`, a ScriptableObject the menu does not have. It is not a plain
  `int` constructor argument: VContainer resolves by type, so an `int` would need `WithParameter` at
  every registration and break silently when a second `int` joined it.
- **`ISearchSource` (data) and `ISearchProvider` (drawing) are split** because collecting is testable
  without a panel and binding is not: UI Toolkit dispatches events only for controls on a live panel
  (the same constraint that puts `ShapeMeshGraph` outside the canvas that draws it). A provider
  implements both, the index holds only the source.
- **`BindCell` fills a cell it does not own.** The cell, its border, title, badge and recycling belong
  to the view; the picture (a shape's triangles, a texture's UV sub-rect, a theme's colour matrix, an
  ease curve) stays with the provider that knows what it means.
- **Yielding while collecting is the source's job**, not the index's: only the source knows the cost
  of its own unit of work, and a source over a dozen presets that yielded on the index's schedule
  would take several frames to produce twelve rows. An object domain can reach `LevelRules.MaxObjects`.
- **Patching** (`IPatchableSearchSource`) exists for the object domain only: an object is the one
  thing the invalidation table can name by id, and rebuilding every object entry after a rename is
  absurd at that scale. `TryBuild` is a re-read, never a delta; `false` drops the entry, so a
  delete, an undone creation and a redone one are the same case.
- **`SearchSourceRegistry` enforces one source per domain**, because the index keys lists by domain
  and a second source would overwrite the first, shown as "a picker is empty" long after the
  registration. Sources are handed in by the scope, not found by reflection like `GeneratorRegistry`:
  a generator is data and costs no wiring, a source needs constructor-injected services.
- **Every row names what choosing it does** (`ActionLabelKey`): the palette mixes domains and the
  answer differs between neighbours (select, run, jump, open a screen).

## Entry, payload, axes

- **`SearchPayload` holds one int and one Guid**, never `object`: every id is an `IPrimitiveInt` or an
  `IPrimitiveGuid`, and boxing an `ObjectId` per entry is `LevelRules.MaxObjects` allocations per
  rebuild. The fields are not overlapped with `StructLayout` (four bytes saved is not worth a
  construct that stops being obviously correct when a third field arrives). Nothing validates which
  field a domain uses; the provider that wrote it reads it.
- **`SearchEntry.HasSpan` is a field** because `default(FrameSpan)` is a legal one-frame span on the
  first frame, so a command or an ease would otherwise pass a frame filter.
- **`SearchDomain` is the collection, not `ObjectType`**: all five object types live in `Object`
  because a picker asks for an object, not a subtype. The subtype question is `SearchContentKind`,
  which cuts across domains (an audio track is no object). Enum and mask are two types: an entry has
  one domain, a query accepts a set.
- **Marker, Beat and Keyframe are not domains.** The first two are reachable on the ruler they live
  on; a keyframe is a track plus a frame and `SearchPayload` carries one int or one Guid, so the
  payload must grow before that domain means anything.
- **A narrowed `SearchContentKind` / `SearchOrigin` mask drops an entry with value `None`**: no answer
  is outside the question, the rule `SearchQuery.SpanFilter` applies to an entry with no span.
- **`SearchOrigin` is a filter and a label, never a rank.** Each provider numbers both its tiers with
  one running `SearchEntry.Order`, so an untouched picker opens in catalogue order; `Order` is
  compared within one domain only (shape 0 is the square because the catalogue starts there, which
  says nothing against a command).
- **`SearchTag` is a `[Flags]` mask** (vocabulary capped at 32): at `LevelRules.MaxObjects` entries a
  per-entry `HashSet<string>` is that many allocations plus a hash lookup per entry per keystroke,
  where a mask is one AND. A tag nobody can express as a bit wanted to be a domain. `InFrame` is the
  one tag resolved per query (baking it would invalidate the index every playback tick).
- **`SearchQuery.LockedDomains`** records which part of the filter the author may not change, so the
  chip is drawn unremovable and a picker asking for a `ShapeId` cannot be talked into anything else.
  `SpanFilter` is internal (a caller narrows global data to its own field; never a chip) and answers
  both "at this frame" and "in this range". `ExcludeSubtreeRoot` ("not my parent by graph shape")
  and the depth-budget filter are separate questions about one object. `ExcludeSubtreeRoot` and
  `ShapeFacets` are not checked by `Accepts` (a level or a catalogue would enter a pure struct): the
  source applies them through `ISearchScopedFilter`, which, like `ISearchLiveTagSource`, gets one
  `Prepare...` call per query so `Accepts` stays a single parent-chain walk.
- **`SearchFixedOption`** ("None", "No Parent", "Prefab Root", "Camera") carries a payload, not a
  callback: choosing a fixed option and a result both end in the same `Pick`, which hides the modal
  and then calls back once; the callback commits an operation that can reopen the picker. WHICH
  options a picker offers is the caller's decision (Null is real data for a collider and illegal for
  a field that must reference a resource); a provider may add always-present ones of its own.
- **`ShapeFacetFilter`** is nullable per axis (null = any, not a full mask: legal sector values differ
  per form). Slice and Variant are one control because a variant means something for a quarter only.
  `Accepts` takes decoded parameters; the decode is `ShapeSearchProvider`'s. `ShapeFacetBar` cycles
  one button per axis (the axes hold 16 forms, 6 sectors, 6 thicknesses and 2 inverts, thirty chips
  above the grid), Shift steps back, and the sector list is the union over forms so the button does
  not change length as the form steps. Axis names are prose and take keys; values are the
  catalogue's own words.

## The four filter axes, as the editor uses them

Four axes because they answer four different questions:

- **Domain** - which collection an entry came from. One per entry, a mask per query, locked by a
  picker (`SearchQuery.LockedDomains`; a lock may only ever NARROW - see `SearchQueryParser`).
- **`SearchContentKind`** - which kind of level content it is (the five `ObjectType`s plus
  AudioTrack). Deliberately NOT the domain axis: a picker asking for an object asks for an object,
  not for a subtype, while content search asks exactly the other question. Only
  `ObjectSearchProvider` and `AudioTrackSearchProvider` answer it; everything else leaves it `None`,
  and a NARROWED mask drops a `None` - outside the question, not the zeroth answer to it.
- **`SearchOrigin`** - whose resource it is: `Game`, `Level` or `Library`, two-state per chip like
  the kinds (all on, narrow by switching one off; switching the last off turns them all back on).
  Set by the eight resource providers alone; a narrowed mask drops a `None` entry, the same rule.
  The chips **and the badge** are offered only where `ISearchProvider.OfferedOrigins` holds MORE THAN
  ONE tier - `SearchFilterBar` hides a group of fewer than two chips, and
  `BaseSearchProvider.OriginBadge` blanks the badge under the same condition, so "Level" never
  appears on every row of a domain that has nothing else. That test counts BITS rather than
  comparing against `SearchOriginMask.All`, which is the one thing the third tier broke: a domain
  offering two of three tiers is exactly the prefab case. **A provider therefore names its tiers
  explicitly** (`Game | Level`) - the five that used to declare `All` would otherwise have started
  offering a Library chip that empties their list. A one-tier domain declares its real tier
  (`Texture` → `Level`, `Ease` → `Game`) rather than `None`: the day the game ships a texture of its
  own, that one line is the whole change. Neither palette offers it - neither searches a resource.
  The Library tier itself is `Docs/Editor/SEARCH_PROVIDERS.md`.
- **`SearchTag`** - what state it is in, three-state per chip (off / require / exclude). `InFrame`
  and `Disabled` are resolved per query rather than indexed (`ISearchLiveTagSource`). Four declared
  tags (`Unused`, `HasOverrides`, `Opaque`, `Transparent`) are set by nothing yet and so are offered
  by nothing: a chip that can only ever empty the list reads as the search being broken.

**The shape picker has a fourth axis of its own** (`ShapeFacetFilter` + `Views/Search/ShapeFacetBar`),
and it exists because 497 built-in shapes is the only collection here big enough that typing a name
is not always the fastest way in. Four buttons - Form, Sector, Thickness, Invert - each CYCLING through
its values, Shift stepping back; thirty chips would have taken the room the grid needs. Every option
list is enumerated from `ShapeCatalogService`, never written out, which is the whole point of an id
that IS its parameters: a new form or thickness rung appears in the button on its own. A composite
(level-authored) shape decodes to nothing, so it survives an unset filter and no other - and the
decode lives in `ShapeSearchProvider` (`ISearchScopedFilter`), never in `SearchQuery`, which stays
pure enough to test against the whole catalogue without a level.

`SearchFilterBar` builds its chips **per opening** (`Configure(kinds, tags)`) rather than drawing
everything it knows while each surface hides what does not apply - that is what replaced the old
`SetDomainsVisible`, and what keeps an unanswerable filter off every surface at once.

## Index and ranking

- **`SearchIndexService` is a passive store**: whoever owns the content calls `InvalidateAll` /
  `Invalidate(mask)` / `QueuePatch`. It stores AUTHORED spans, not resolved ones
  (`FrameSpanFitMath.TryResolve`): shrinking a parent changes every descendant's resolved span, so a
  resolved index would go stale across a subtree on an edit naming one object.
- **`SearchDomainIndex` is split out** because a desync would live there and the service needs a
  `LevelEditor` and a `PlayerService`. Removal is a swap-remove, so order carries no meaning (ranked
  at query time) and the moved entry's map position must be corrected in the same step (it is only
  the last entry when it is not the one removed). The map is keyed on the payload's int half.
- **`onDomainReady` fires per domain** so results appear progressively: small collections the frame the
  query starts, the object domain chunk by chunk. When no domain rebuilt, one report is still made,
  or a repeat query leaves the list showing the previous results. (Reporting unconditionally redrew
  the 497-cell shape grid twice.)
- **`SearchService` selects by bounded insertion**, not by sorting: an empty query matches everything
  and a sort would order `LevelRules.MaxObjects` rows to show twenty. A new call cancels the previous
  token and a cancelled call never touches the caller's list. `onPartial` re-ranks the whole set
  each time rather than merging (ranking is global; appending would depend on finish order).
- **`SearchMatcher`** is pure and allocation-free (it re-runs over every entry per keystroke).
  Case-insensitive via `char.ToLowerInvariant` (`ToLower` allocates; culture comparison would rank an
  author's name differently per device). Only `Title` is matched: `Subtitle` holds ids and frame
  ranges and matching it makes every numeric search noise. Fuzzy matching is greedy left to right
  (not optimal: "abc" in "axbxabc" takes the scattered run - optimal is quadratic); the gap penalty
  keeps a spread subsequence below the substring tier. `SearchMatch` is a 64-bit mask (a list is an
  allocation per candidate: 262k per keystroke); a hit past character 64 still scores, unhighlighted.
- **`SearchHighlight` uses bold, not a colour** (legible on the light, dark and per-level sheets) and
  escapes its input: a name `<boss>` would otherwise be eaten as a UI Toolkit tag.
- **`SearchQueryParser`** has no domain prefixes: the pressed button says which half is searched, and
  a `>` typed into content search would contradict it. `:123` (a jump) is the one token no button
  expresses. A lock only narrows.

## Cell and filter bar

- **`SearchCell`** is one element for every domain (a shape beside a command beside an object); two
  rows: what to find (picture, name), then what it is and what pressing does. A grid cell and a list
  row differ by a USS class. The origin chip at the head of the meta line is used by the level
  browser (own levels mixed with shipped ones); `_pinFactsToTitle` is opt-in because the browser wants
  progress, length and source at the end of the NAME while the editor wants its action label at the
  end of the ROW. The two mark pictures are ELEMENTS, not `background-image` on the labels: a label's
  background is sized by its text and vanishes when the text is empty, which a cleared level's mark
  is. The cell is `focusable` so a pad reaches a level; `UINavigationService` turns submit into the
  `ClickEvent` every consumer listens for, and the focus class is distinct from `search-cell--current`
  (the value a picker edits versus where the ring stands).
- **`SearchPreviewSlot`** holds an `Image` or a Painter2D canvas, absolutely positioned over each
  other; a mixed list cannot know the kind at construction. Canvases are pooled by type per slot
  because a virtualised list rebinds continuously while scrolling. `Image` keeps `image` and
  `vectorImage` as properties that do not clear each other, so each setter clears the other; the
  texture overload is for level content (never vector), the `VectorImage` one for the `.svg` icon set.
- **`SearchFilterBar`** has three groups for three questions: kind and origin are two-state (all on,
  narrow by switching off), tags are three-state (off, require, exclude; with two states "hide what is
  inactive" is unreachable). Chips are built per opening (`Configure`), so a tag no provider sets is
  offered nowhere; the origin group hides itself below two chips. A default is set after `Reset`,
  never instead of it. Tag captions are the tag's own enum key.
