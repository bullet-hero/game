# CLAUDE.md - Assets/Code/Services/Shared/Search

Read `Assets/Code/Services/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Search

`Search/` is the query engine, and it is here rather than in the editor because **two hosts share
it**: the editor's command palette and resource pickers, and the menu's level browser. It arrived
from `Services.GameEditor` whole - `SearchService`, `SearchIndexService`, `SearchSourceRegistry`,
the `ISearchSource`/`ISearchProvider` contracts, the value types under `Models/`, and the shared
`SearchCell`/`SearchFilterBar` under `Views/`.

- **The index does not know who invalidates it**, and that is what let it move. It used to
  subscribe to `LevelEditor.AnyApplied` and `PlayerService.LevelInitialized` itself; it is now a
  passive store with `InvalidateAll`/`Invalidate(mask)`/`QueuePatch`, and whoever owns the content
  calls them - `Services.GameEditor`'s `EditorSearchInvalidator` for a level being edited. The same
  inversion `KeybindingsService` makes about which screen is live.
- **`ISearchLimits` is one number behind an interface** for the same reason: `SearchService` used
  to take `EditorSettings` whole to read `Search.MaxResults` off a ScriptableObject a host with no
  editor does not have.
- **A provider stays with its host.** The eleven that read a level being edited are still in
  `Services.GameEditor`, and so is `SearchInvalidation`, which is the only thing that understands
  a `LevelEditorOperation`. What crosses the boundary is a domain mask and a list of ids.

The reasons behind the engine's shapes (payload, index, ranking, matcher, cell): `Docs/Architecture/SEARCH.md`.
