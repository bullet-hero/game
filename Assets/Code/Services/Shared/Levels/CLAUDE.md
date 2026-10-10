# CLAUDE.md - Assets/Code/Services/Shared/Levels

Read `Assets/Code/Services/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Levels

`Levels/LevelBrowserView.cs` is THE level browser - one of them, hosted by both the menu's
`LevelsView` and the editor's `EditorLevelsView` over one `LevelBrowser.uxml`. The two screens
were near-identical copies before, down to both having a `search` field whose handler was a
`Debug.Log`; neither had ever filtered anything.

- **What the hosts keep is what actually differed**: what choosing a row means (play it, or open
  it for editing), and the editor's busy gate and unsaved-changes guard.
- **It reuses the search stack's VOCABULARY, not its pipeline.** `SearchCell` draws the rows,
  `SearchMatcher` ranks them, `SearchHighlight` marks the matched characters - so a level row
  looks and sorts like a shape row. It does NOT go through `SearchService`/`SearchIndexService`:
  that index is built around the CONTENTS of one level being edited, and registering levels as a
  thirteenth domain would put every level on disk into the editor's command palette.
- **Source chips are built from the sources that exist**, not from an enum - which of them a
  build has is its `BuildSpec`'s decision (`Core`'s `ILevelSource`), so a closed set would have to
  name every store this game ever ships to. The row is shown for ONE source too, unlike the editor's
  own filter bars: the chip is also the answer to "where do these levels come from", and a build
  that ships levels has two sources whether or not both are switched on. The last live chip refuses
  to switch off, since a browser showing nothing reads as broken rather than as filtered.
  **Every chip starts ON.** It was the player's own source alone, on the grounds that opening on
  everything mixes the levels somebody made with the ones the game shipped; a level that is present
  and not listed reads as a level that is GONE, and the chip explaining why is the one thing
  somebody hunting a missing level does not think to press. Narrowing is the press now - the
  direction that fails safely.
- **Everything else a list narrows by is in the Filters window** (`ViewsUnmanaged/LevelFiltersView`,
  root-registered beside `LevelDeleteView` so both hosts reach it): AI declaration, length bounds,
  progress, played recently, age cap, protected, newer, and tags. **The whole state is a
  `LevelFilter`** - query, sort, direction and muted sources included - held per host by the Root
  singleton `LevelBrowserStates`, so it survives a trip to the game and back.
  - **Session-only, never persisted.** A filter forgotten across launches hides levels from somebody
    who no longer remembers asking, and keeping it out of `UserSettings` keeps the settings model and
    its generation untouched.
  - **The predicate is `LevelFilterMath.Matches`, pure** (`Tests/LevelFilterMathTests`), over
    `LevelFacts` read once per level per rebuild. A level whose metadata was NOT read (`NewerFile`)
    skips every metadata group - its placeholder carries no tags, rating or length, and dropping it
    would hide a folder the player can see on disk.
  - **Length compares the FLOORED seconds**, the number the card prints, and the two bounds are
    absolute, never buckets ("short" and "long" are relative to a library nobody has the same copy of).
    `LevelFilterMath.MaxDurationSeconds` is the one bound the card and the filter share.
  - **AI is three states, never two**: `AiGeneration.NotSpecified` is its own chip, and a level counts
    as AI when `ContainsAiContent()` says so, resources included.
  - **The last AI or progress chip still on refuses to switch off**, like the last source chip: every
    level is in exactly one of each, so an empty set shows nothing and reads as broken.
  - **Tags cycle off, require, exclude** (`SearchFilterBar`'s order), compared case-insensitively. An
    untagged level is never excluded and never satisfies a requirement. A tag gone from the list
    keeps its chip while it has a state, since that chip is the only way to clear it.
  - **Progress and Played recently need a progress source**, so the editor's window hides them and
    the predicate ignores them there.
  - **Live apply**: the window edits the filter in place and the list behind the backdrop is the
    preview; Done carries the count. The bar shows the active count on the Filters button, "shown of
    total", and Reset while anything is on.
- **ONE REBUILD PER FRAME.** `Refresh` only records the list and schedules; the scheduler item is the
  dirty flag. Three streams raise one event per level - the scan (`EntriesUpdated`), the cover pass
  (`LoadLogos`) and the statistics prefetch (`BadgeUpdated`) - and each used to re-filter, re-sort
  and rebind every cell, which is O(n^2) while a folder loads. The query is debounced
  (`SearchDebounceMs`), and emptying the field is not. Titles and progress are resolved once per
  rebuild into the row, never inside the comparator.
- **The search ranks by TIER, then score**: a title hit, then an author hit, then a tag hit, each
  matched with the same `SearchMatcher`. Only a title hit draws a highlight.
- **Ordering is FIVE orders plus a session `Reversed` flag** (`LevelSort`, one comparator in
  `Compare`). Reversed turns the order's own key round and nothing else: Best match has no direction
  (the button greys), a level of unknown length stays LAST either way, and the title tie-break keeps
  reading A to Z. The default is **Recent** - newest first, by when `level.json` itself was last written. Which
  question a screen opens on is what decides that: nothing is typed yet, so there is no relevance to
  rank by, and the level somebody wants is overwhelmingly the one they were last working on.
  - **The date is CARRIED, not computed** - `LevelMetaInfo.ModifiedUtc`, one file probe during the
    scan that is already walking the folder (`PathUtils.GetLevelModifiedUtc`, beside
    `IsLevelProtected` and there for the same reason). The browser re-sorts on every keystroke;
    stat-ing the disk per comparison would be O(n log n) file probes while somebody types.
  - **The LEVEL DOCUMENT, not the folder and not `metadata.json`.** A folder's timestamp moves for a
    cover swap or an autosave, and `metadata.json` is written by a rename too - neither answers "when
    did the author last work on this".
  - **Three places stamp it themselves**, because nothing re-reads the file afterwards:
    `EditorService.CreateLevelAsync`, `EditorService.SaveInternal` (`WithModifiedUtc`) and
    `LevelCopyService.CopyAsync`. `LevelsCache.Clear(metaInfo)` keeps the OPEN level's info across
    the scan that follows, so a save that did not move the number would leave the level the author
    has just been editing sorted by when they opened it.
  - **A level the game ships has no file to ask**, gets the default date, and sorts last - which is
    where it belongs in a newest-first list and costs no special case in the comparator.
  - **The cost is stated rather than discovered**: with Recent live a typed query FILTERS but no
    longer RANKS, exactly as Duration and Progress already behave. Best match is one menu item away.
- **The grid/list toggle is the one control the editor's search does not have**, and levels are
  the one domain that earns it: a cover is worth seeing and so is a description, and no single
  cell shape shows both. **Where each host STARTS is a setting** - `InterfaceSettings.LevelsLayout`
  for the menu (Grid, the cover leads) and `EditorInterfaceSettings.LevelsLayout` for the editor
  (List, an author finds a level by name) - applied by `ApplyDefaultLayout` from the host's
  `ShowImpl`, and re-applied only when the SETTING moved, so a session toggle survives reopening.
  The orientation no longer picks it.
- **A card is TINTED BY ITS SOURCE, in both hosts** (`.browser-cell--source-<id>`,
  `--color-background-source-*`): the player's own levels keep the plain plate, builtin takes a cool
  cast, Workshop a slightly bluer one. It replaced a read-only tint only the editor asked for - the
  source is the fact behind it. A source with no USS rule draws the plain plate. The class is written
  on every bind, both ways, because cells are pooled.
- **The layout classes go on the element carrying `.browser`, never on the TemplateContainer.**
  Both hosts reach the browser through `<ui:Instance>`, so what `root.Q(name)` returns is the
  container and the browser proper is its child. Writing `browser--grid` onto the container left
  the inner element's authored `browser--list` in place, both matched the content-container rule
  at the same specificity, the LATER rule in the sheet won, and the grid laid out as a column -
  the toggle looked like it did nothing at all. That is a trap for any shared template whose
  behaviour is a class on its own root.
- **A cell gets its ground from the HOST surface, not from `SearchCell`.** In the editor the
  browser sits inside a `bg1` modal; on the menu it is laid straight over the live background, so
  `LevelBrowserStyle.uss` gives `.browser .search-cell` a plate and scales the cell up (the
  picture doubles, the type grows by half). Every one of those rules is scoped under `.browser`
  on purpose: the same element draws thirty-row pickers in the editor and must stay compact there.
- **`browser-leading` is an empty slot at the head of the search row**, for whatever the host
  wants beside the field - the menu moves its own Back button into it, so the two share one line
  instead of Back owning a row. Back stays authored in the SCREEN's markup, because it belongs to
  the screen: the editor's copy of the browser has no Back at all.
- **A card carries a CONTEXT MENU, opened by a hold or by a right click**, and both gestures are
  registered once per POOLED cell in `EnsureCells` beside the click - a cell is rebound on every
  keystroke, so anything added per bind piles up on it for the session. The rows are built by
  `Levels/LevelCardMenuItems`, a static over plain values, because UI Toolkit dispatches nothing
  outside a live panel and what this decides is which row deletes files
  (`Tests/LevelCardMenuItemsTests`).
- **The hold has to SWALLOW the click that follows it.** `LongPressGesture` deliberately does not
  consume the press - in the hierarchy that is the point - so without the guard a hold would open
  the menu *and* open the level behind it. A fresh pointer-down clears the mark, which is what keeps
  a hold that wandered off the card from eating an unrelated click later. The click handler also
  takes button 0 only, since the secondary press has a gesture of its own.
- **The menu belongs to the PANEL, not to this view.** It is `Services.Shared`'s `ContextMenuView`
  in the panel's `overlay-host`, so it survives a screen swap - hence `CloseMenu()`, which every
  host calls when it hides, and the `Hide()` in `Dispose`.
- **Which level may be deleted is the HOST's answer** (`SetDeletePolicy`), because it is not the
  same question in the two of them: the menu asks only `LevelsExplorer.IsRemovable`, the editor also
  refuses the level it currently has open - that one is deleted through `EditorService.Delete`,
  which disposes it. Absent, nothing is deletable. `DeleteRequested` is the browser's whole part in
  it; confirming and carrying it out is the host's, exactly as opening a row is.
- **Removable is wider than writable.** A read-only source may implement Core's
  `IReleasableLevelSource`; the workshop does (unsubscribe). `LevelDeleteService` releases first and
  deletes the folder only when that succeeded - no running Steam client means no delete, since the
  next download would put the folder back. A shipped catalogue has no release and stays undeletable.
- **`Levels/LevelWritability`** is the rule behind that first half, lifted out of the editor's own
  browser host once the menu's browser needed the same answer (`Tests/LevelWritabilityTests`).
  **`Levels/LevelCacheOrphans`** is the other pure piece: which kept files belong to levels no
  source lists any more, and it REFUSES on an empty known set - a scan comes back empty for reasons
  that are not "this device owns no levels", and treated as an answer that deletes the whole
  history of the device (`Tests/LevelCacheOrphansTests`).

The smaller reasons (marks, slots, comparator, bar, chips, writability, orphans): `Docs/Architecture/LEVEL_BROWSER.md`.
