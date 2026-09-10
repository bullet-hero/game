# CLAUDE.md — Assets/Code/Services/Shared/Levels

Read `Assets/Code/Services/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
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
  twelfth domain would put every level on disk into the editor's command palette.
- **Source chips are built from the sources that exist**, not from an enum - which of them a
  build has is its `BuildSpec`'s decision (`Core`'s `ILevelSource`), so a closed set would have to
  name every store this game ever ships to. The row hides itself below two sources, and the last
  live chip refuses to switch off, since a browser showing nothing reads as broken rather than as
  filtered.
- **The grid/list toggle is the one control the editor's search does not have**, and levels are
  the one domain that earns it: a cover is worth seeing and so is a description, and no single
  cell shape shows both. Orientation picks the default (grid in portrait, list in landscape); the
  player can override it.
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
  same question in the two of them: the menu asks only `LevelsExplorer.IsWritable`, the editor also
  refuses the level it currently has open - that one is deleted through `EditorService.Delete`,
  which disposes it. Absent, nothing is deletable. `DeleteRequested` is the browser's whole part in
  it; confirming and carrying it out is the host's, exactly as opening a row is.
- **`Levels/LevelWritability`** is the rule behind that first half, lifted out of the editor's own
  browser host once the menu's browser needed the same answer (`Tests/LevelWritabilityTests`).
  **`Levels/LevelCacheOrphans`** is the other pure piece: which kept files belong to levels no
  source lists any more, and it REFUSES on an empty known set - a scan comes back empty for reasons
  that are not "this device owns no levels", and treated as an answer that deletes the whole
  history of the device (`Tests/LevelCacheOrphansTests`).
