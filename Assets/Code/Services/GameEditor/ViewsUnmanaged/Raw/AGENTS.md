# AGENTS.md - Assets/Code/Services/GameEditor/ViewsUnmanaged/Raw

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.

The Level Settings **Raw** tab: the whole persisted model as one tree of `[JsonProperty]` slots.
`GameEditor`'s `Raw/` folder is the domain half (`Docs/Editor/RAW_TAB.md`) - read it first,
especially why nothing here validates anything. Full design: `Docs/Editor/EDITOR_VIEWS.md`, "The Raw tab".

## Traps

- **A `ListView` over a flat list of visible rows, never a `TreeView`** - `TreeView.SetRootItems`
  materializes the whole tree, which on a real level is every field of every keyframe.
- **One pooled row type owns all three editing controls** (`RawFieldFactory`); a bind only toggles
  which is displayed. Building per bind flickers and drops focus on every scroll and mode switch.
- **Arrow keys are handled by `RawView` itself** (capture-phase `KeyDownEvent` on the tab, guarded by
  `UIFocusUtils.IsEditingText`) - focus navigation is disabled panel-wide. Selection is a NODE, never
  a row index.
- **Expansion yields** after `RawRules.ChunksPerExpansion`; one `CancellationTokenSource` per
  visibility.
- **`HasChanges` off `Models/RawTouchedPaths` makes `Apply` absent**, not disabled - an empty commit
  would push a level swap onto the undo stack.
- **`RawAddView` lives in `LevelSettingsScreen.uxml`** - declared in `EditorScreen.uxml` it opens
  underneath. `UXML/Utils/RawStyle.uss` exists only for the `:hover` colour.
