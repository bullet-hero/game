# Search providers and navigation in the editor

The engine (`SearchService`, `SearchIndexService`, the source registry, the cell and filter bar) lives
in `Services.Shared`; this assembly owns what is editor-specific: the invalidator that keeps the
index fresh, the twelve providers under `Services/Search/Sources/`, and what choosing a result does.
The folder map and the engine split are `Assets/Code/Services/GameEditor/Services/Search/AGENTS.md`;
this file records the three surfaces and the per-provider decisions.

## Three surfaces, one pipeline

The engine moved to `Services/Shared/Search/` so the menu's level browser could be built on the same
pipeline; the one thing that had pinned it here was that `SearchIndexService` subscribed to
`LevelEditor.AnyApplied` and `PlayerService.LevelInitialized` itself. It does not any more: the index
is a passive store with a public invalidation API, and `Services/Search/EditorSearchInvalidator.cs` is
what drives it for a level being EDITED. `SearchInvalidation` stayed here with it, and `SearchService`
asks for an `ISearchLimits` rather than for `EditorSettings` (`EditorSettings.SearchGroup` implements
it). What is still in this assembly besides the providers: `SearchNavigationService`,
`EditorCommand`/`EditorCommandIds`/`EditorCommandRegistry`, `SearchPaletteMode`, `SearchPickerRequest`,
`ThemeMatrixPreview`, and both surfaces (`SearchPaletteView`, `SearchPickerView`).

One query pipeline serves **three** surfaces, and what separates them is not the search but what
choosing a row DOES:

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
  badge. Nothing in `SearchService.IsBetter` reads it - each provider still numbers BOTH of its tiers
  with one running `SearchEntry.Order`, which is what keeps the game's own presets in front of an
  untouched picker. Adding a resource provider means remembering that counter *and* setting
  `origin:` on both tiers.
- **`SearchDomain` lost Marker, Beat and Keyframe** (`Docs/Architecture/SEARCH.md`, "Entry, payload,
  axes").

**The `Library` tier is the one whose entries are not in the level, and picking one IMPORTS it.**
`SearchDomain.Prefab`, `Shape`, `Theme` and `Effect` offer it (`PrefabSearchProvider` +
`Services.Root`'s `PrefabLibraryService`, read once per session through `EnsureFetched` and re-read
when `EditorSearchInvalidator` sees `EntriesUpdated`); the tier merge itself is
`Utils/PrefabSearchEntries`, kept out of the provider so it is testable with no disk behind it, and an
id present in both tiers yields ONE row, the level's. **A caller that offers this domain must stage the
import in the same undo step as its own edit** - `LevelPrefabsService.StageFromLibraryAsync` stages it
through `CollectionImportService` into an open `GroupBuilder` - or it writes a `PrefabId` the level
cannot resolve. The two prefab callers are `InspectorPrefabView.OnPrefabPicked` and
`EditorView.PlacePrefab`; the other three device libraries (shapes, themes, effects) stage through
`Services/LibraryPickStaging` (`NeedsImport`, then `Stage` into the caller's `GroupBuilder`).

## Keeping the index fresh

- **`EditorSearchInvalidator` translates a `LevelEditorOperation` into "which domains are stale and
  which objects changed"** - knowledge about the editor's operation set that `Services.Shared` must
  not have. What crosses the boundary is the ANSWER (a domain mask and a list of ids), never the
  question. A level load invalidates everything, for the reason `ClipboardService` clears its buffers
  there: every id, span and resource reference the index holds is answered by the level that was open.
- **It is an entry point (`IInitializable`) because nothing injects it.** A VContainer singleton is
  built the first time somebody resolves it, so registered as an `IDisposable` alone it was never
  constructed: the index collected once per session and every later edit went unseen.
- **The prefab Library tier is the one staleness that is neither an operation nor a load**: it lives on
  DISK (`SearchOrigin.Library`), so exporting to or deleting from it changes what the picker must
  offer with nothing applied to the level.
- **`SearchInvalidation` maps an applied operation to what went stale**; an operation it does not
  recognise dirties `Content`, which is coarse and never wrong. Since nothing indexes a keyframe, the
  keyframe families invalidate **nothing** (the audio one still dirties `AudioTrack`, conservatively -
  its row is built from the `LevelTrack`). Objects alone are PATCHED by id (`IPatchableSearchSource`)
  rather than rebuilt - a rename on a level near `LevelRules.MaxObjects` cannot afford 262k entries.

## What choosing a result does (`SearchNavigationService`)

- **The playhead moves only when it is OUTSIDE the span, and then to the NEAREST frame that plays**
  (the start when it sits before the span, the last frame when after): a result the playhead already
  sits inside is on screen, and jumping anyway throws away the frame the author was working on. The
  span is the AUTHORED one the index was built from, and no live frame set is consulted: `FrameIds`
  answers for the level's own scope alone, while a template's objects carry ids from their own
  counter that collide with it (`ObjectSearchProvider.PrepareLiveTags` guards on exactly that).
- **An audio result SELECTS the track** (no tab is switched; the Audio inspector has something to show),
  so "found it" means the same for both content halves.
- **A resource result opens the screen that owns resources**, not its tab (`LevelSettingsView` does not
  expose its tab selection). The view is resolved on demand rather than injected, as a CYCLE BREAK:
  `LevelSettingsView -> EffectEditorView -> SearchPickerView -> SearchService -> every provider -> this
  service`.

## Providers

- **`BaseSearchProvider`** carries the skeleton every leaf shared (title, id in a corner, "current
  value" border, game-defined and user-defined sections). The origin badge shows ONLY where the domain
  has two (`OfferedOrigins` drives badge and chips alike, so one is never shown without the other); it
  once said "Game"/"Level" on every row of every domain, which is why it had been emptied. `BindPreview`
  is the extension point, not `BindCell`: a leaf that needs to override `BindCell` has entries missing a
  field (`CommandSearchProvider` is the deliberate exception). Its dependencies arrive by METHOD
  injection, because threading one more argument through every leaf's constructor would repeat it in
  each of them.
- **Object**: offers EVERY object of the active scope, not only the simulated frame - what an author
  searches for is usually off screen. `InFrame` is a per-query tag (baking it in would invalidate the
  whole index every tick), `SearchQuery.SpanFilter` narrows by timeline, and spans are stored AUTHORED
  (`RectObject.Span`), never resolved (`FrameSpanFitMath`), which is what makes patching the index sound.
  The in-frame set and the subtree height are computed ONCE per query, not per entry: a scan per indexed
  object is the one thing in this feature that could hang the editor at `LevelRules.MaxObjects`. A
  parent picker drops the object being reparented with its subtree, then every parent too deep for it
  (`MaxObjectDepth`); `OpLevelObjectParent` refuses both anyway, so this is an affordance.
- **Audio**: previewing is the one thing to DO short of picking (`SearchCell.Action`). Playback is keyed
  by `AudioResourceId`, not by the row element - the list virtualises, so a row is handed to another
  clip while one is playing, and keying by id also lets scrolling away and back find the clip still
  playing. A clip that runs to its end is released without a press, so the icon is repainted on
  `Finished`. A built-in preset's pack is stored as a localization KEY and resolved per bind, since the
  picker outlives a language change while the index does not rebuild; a level's own clips have no pack.
  **Audio tracks** are the second half of content search. Keyframes are deliberately NOT searchable: a
  `KeyId` is a track plus a frame, `SearchPayload` holds one int or one `Guid`, and packing two numbers
  into one would break the first time a track index outgrew its half - the payload has to grow first.
- **Command**: collected from the registry every time rather than invalidated (it is filled once and
  never changes); what changes is `CanExecute`, a live tag resolved per query. The payload is the
  command's position in the append-only registry, which is also its `Order`, so an empty query lists
  commands grouped by what they do rather than alphabetically.
- **Ease** is the one domain whose origin never varies. Points are looked up by ease rather than carried
  on the entry: an entry holds an id, not curve data. **Effect** and **Font** are LIST domains with no
  preview (a parameter set is not a picture; a font is told apart by its name), and the base calls
  `SetEmpty` so a recycled cell does not keep the last picture. Licensing shows only for game-defined
  fonts; a level's own is its `ResourceMeta` record.
- **Prefab**: no game-defined tier - the two tiers are the level's templates and the DEVICE's library,
  and picking a library entry IMPORTS it (`LevelPrefabsService.TryStageFromLibrary`), or the
  placement gets a dangling `PrefabId`. The library is read through `EnsureFetched` (a directory walk
  and a deserialize per file behind an ordinary edit otherwise). `None` is UNCONDITIONAL: a placement
  pointing at no template is ordinary data (null to X, X to Y and X to null are three real cases of
  `OpLevelObjectPrefabId`). It is a LIST because a template has no thumbnail short of rendering the
  level. A template that would place itself is not offered, measured against `GameData.ActivePrefabId`
  (outside Prefab Mode there is no host, so nothing is filtered); library entries are left alone, as
  they have no edges the level can walk.
- **Shape** is also the collider domain (one `ShapeId` is what is drawn and what is hit), so the CALLER
  names which question it asks through the picker request's title. The catalogue's own order is the
  default order (`Order` is the position in the emitted preset asset), with four whole, filled, named
  shapes lifted to the front - the catalogue groups by FORM, so plain Circle would sit past every square
  ring. "Named" is `ShapeForm`'s low band, not a list of ids. It YIELDS during collection, which no
  other resource provider does: the built-in catalogue is a few hundred entries each decoded and given
  a composed name, worth several frames rather than one hitch (the chunk is the object domain's setting);
  a domain reports once, when complete. The TITLE carries both the shorthand and the words (ring, half,
  inverted) because the index matches nothing else - a `Subtitle` is displayed and never searched - and
  no `SearchTag` is added, since the tag mask is 32 bits with eight spent and what a shape IS is not a
  fact about its current state. A composite shape survives an unset parameter filter and nothing else;
  the decode happens in the filter, uncached, because `TryDecode` is arithmetic on the id. The LIBRARY
  tier is the personal library and every collection minus what the level already holds under the same
  id; picking imports it in the assignment's undo step (`LibraryPickStaging`) and is titled from the
  model itself, since the display-name lookup cannot see a shape that is not imported yet.
- **Theme** is collected from the RUNTIME matrices (`LevelState.Themes.Matrices`), the set the renderer
  resolves against; the name is a separate best-effort lookup and must never gate existence (a past bug
  made every game-defined theme read "not found"). `Null` is unconditional. It carries NO subtitle: a
  `ThemeId` is a `Guid`, cut to nothing inside a grid cell, so the id is the title fallback. Two passes
  over the one collection put the built-in themes first, since with no origin tier in the ranking that
  order can only live in `Order`.
- **Texture**: the game-defined half is empty by construction (the game ships no texture) and kept for
  the format's game-defined id range. A texture is an ATLAS ENTRY, so the preview carries the registry's
  UV sub-rect, or every texture reads as the whole atlas.
- **Share destinations** are a picker domain (a searchable modal stays usable at a dozen entries where
  a popup does not). What they list depends on the SUBJECT and the index caches a domain, so the share
  view sets the subject and invalidates before every opening; the payload is the registry position and
  nothing but that picker reaches the domain.

## Commands, palette modes and picker requests (`Models/Search/`)

- **`EditorCommand` is an editor action as data**, so the toolbar, the context menu, the keyboard and
  the palette describe one action once. It takes NO ARGUMENT, which is the line between what belongs
  there and what does not: "Create Rect Here" needs the point the menu opened on and is not a command;
  its argument-free sibling "Add Rect" is. A context menu keeps its anchored entries as closures and
  takes only the global ones from the registry. `CanExecute` gates rather than hides, since a palette
  that dropped unavailable commands would teach nothing about what exists.
- **The label is a `Func`** because one is dynamic: `SelectionSummaryService`'s reads "Select (3)" or
  "No Selection" and must say the same on every surface. A command with a label provider cannot be
  translated by key; every other command's `Id` IS its localization key (`EditorCommandIds` is written
  in the key grammar), so the registry resolves the text where it is drawn. Palette categories have no
  id and are keys directly.
- **Two palette modes are two buttons**, not one palette with a filter: the choice between a thing on
  the timeline and an action is made before the palette opens, and one mixed list made the author
  restate it as a prefix, in a list where a shape preset could outrank the object looked for. One view
  serves both; the base query, title, hint and chips are arguments.
- **`SearchPickerRequest`** is what nine `Open(current, onPicked[, allowNone][, title])` overloads
  collapsed into. The query carries its own lock (`SearchQuery.Locked`), so a shape picker stays one
  whatever is typed. `OnPicked` fires at most once and never on cancel, so a caller commits an
  operation straight from it. The "create new" entry is a delegate offered by the caller, not a fixed
  option: a fixed option is an ANSWER to the picker's question, creating is not, and `SearchFixedOption`
  holds no callback. The pick itself is still the picker's single `Pick`, which hides first and
  invokes the caller once.
