# AGENTS.md - `Assets/Code/Services/Shared/Levels`

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

`Levels/LevelBrowserView.cs` is THE level browser - one of them, hosted by both the menu's
`LevelsView` and the editor's `EditorLevelsView` over one `LevelBrowser.uxml`. The hosts keep only
what differed: what choosing a row means, and the editor's busy gate and unsaved-changes guard.
Everything below is a one-line core; the full statement is `Docs/Architecture/LEVEL_BROWSER.md`.

## Invariants

- **Search VOCABULARY, not its pipeline**: `SearchCell`/`SearchMatcher`/`SearchHighlight`, never
  `SearchService`/`SearchIndexService` (levels as a domain would land in the command palette).
- **Source chips are built from the sources that exist** (`BuildSpec`, `ILevelSource`), not an enum;
  shown for one source too; **every chip starts ON**; the last live chip refuses to switch off.
- **The whole filter is a `LevelFilter`** held per host by the Root singleton `LevelBrowserStates`;
  **session-only, never persisted** (keeps `UserSettings` and its generation untouched).
- **The predicate is `LevelFilterMath.Matches`, pure** (`Tests/LevelFilterMathTests`) over
  `LevelFacts`; a `NewerFile` level skips every metadata group; length compares FLOORED seconds.
- **ONE REBUILD PER FRAME**: `Refresh` only records and schedules; titles and progress resolved once
  per rebuild, never inside the comparator.
- **The default order is Recent, by `LevelMetaInfo.ModifiedUtc`** - CARRIED from the scan, stamped by
  `EditorService.CreateLevelAsync`/`SaveInternal` and `LevelCopyService.CopyAsync`; a new writer of
  `level.json` must stamp it too.
- **A pooled cell registers its gestures once, in `EnsureCells`** - anything added per bind piles up
  for the session. The source class (`.browser-cell--source-<id>`) is written on every bind, both ways.
- **The hold SWALLOWS the click that follows it** (`LongPressGesture` does not consume the press); the
  click handler takes button 0 only.
- **The context menu is the panel's `ContextMenuView`**, so every host calls `CloseMenu()` when it
  hides. Row set: `Levels/LevelCardMenuItems` (`Tests/LevelCardMenuItemsTests`).
- **Which level may be deleted is the HOST's answer** (`SetDeletePolicy`); absent, nothing is.
  Removable is wider than writable (`IReleasableLevelSource`, `LevelDeleteService` releases first).
- **`Levels/LevelCacheOrphans` REFUSES on an empty known set** - an empty scan is not "this device
  owns no levels" (`Tests/LevelCacheOrphansTests`). `Levels/LevelWritability` is the one writability
  rule (`Tests/LevelWritabilityTests`).

## Traps

- **Layout classes go on the element carrying `.browser`, never on the TemplateContainer** that
  `root.Q(name)` returns through `<ui:Instance>` - the grid silently laid out as a column.
- **Cell styling for the menu is scoped under `.browser`** (`.browser .search-cell`): the same
  `SearchCell` draws compact thirty-row pickers in the editor.

## Docs

- `Docs/Architecture/LEVEL_BROWSER.md` - hosts and state, level sources, rows and cells, search and
  order, the Filters window, and the reasons behind each.
