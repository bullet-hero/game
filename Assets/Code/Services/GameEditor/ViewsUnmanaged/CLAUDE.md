# CLAUDE.md - Assets/Code/Services/GameEditor/ViewsUnmanaged

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.

Sub-panels registered via `RegisterViewUnmanaged`, visibility driven by their own parent (a
`TabView`, a modal open/close call). Every design fact about them is in `Docs/Editor/EDITOR_VIEWS.md`;
what follows is what an edit here must not miss.

## Traps

- **Every unmanaged view must be `AddChild`ed by its parent** (`EditorView`, `EditorSettingsView`,
  `LevelSettingsView`) or `InitializeImpl` never runs - and since `View.Show` does not require it,
  the window still OPENS, empty and with dead buttons (`ExpansionMaskView`, `ClipboardView`).
  `ContextMenuView`/`DangerousActionView` are the two that must NOT be adopted.
- **The camera stays full-screen**; a jump frames into `input-panel` through the one private
  `FocusRect`, two `CameraMath` calls with the zoom clamp between them. `EditorScope` registers this
  view with NAMED parameters - two `VisualElement`s would collide by type.
- **Collection surfaces (`LibraryView`, `LevelCollectionsView`, `LevelPublicationView`,
  `ResourceConflictView`) build their rows in code**: text from `ILocalizedText`, re-set on
  `LanguageChanged`, every key a FULL literal. The conflict modal has two hosts and must not
  `DetachWhenHidden`. `ShareView` is the one share surface.
- **`FrameHierarchyView` rebuilds on `ComputeFrameSignature`**, not per frame; what the signature
  does not see is covered by `LevelEditor.AnyApplied` / `PlayerService.LevelInitialized` - extend both
  together.
- **Expansion is a mode plus exceptions, owned by `Services/ExpansionService`**, never cached by the
  view; `_suppressExpansionSync` / `_suppressSelectionSync` guard the view's own mutations.
- **Drag-to-reparent is mouse and pen only** (`Utils/HierarchyDropRules`); the press is not
  consumed, the movement past `Selection.LongPressMoveThreshold` is.
- **Row sizing**: `--size-hierarchy-glyph` and `fixed-item-height` in `EditorScreen.uxml` are kept in
  step by hand; a leaf keeps its arrow's slot (`UpdateNesting`); a row icon is
  `background-size: contain`. Hierarchy styling is `UXML/Utils/FrameHierarchyStyle.uss`.
- **Two seeds on the Core tab**: the authored *Seed* (undoable op) and the read-only *Runtime Seed*
  (`PlayerService.CurrentSeed`, a `uint`, Regenerate writes nothing).
- **The Dangerous tab's format rows delete the old file** (`FileLoaderService.SaveEnvelope`); delete
  goes through `Services.Shared`'s `LevelDeleteView`.

## Docs

| Question | Section of `Docs/Editor/EDITOR_VIEWS.md` |
|---|---|
| how a Ping frames its target into the panel | "Framing into the panel, not the screen" |
| the hierarchy: rebuild, expansion, reparent, inframes, row sizing | "Frame hierarchy tree (`FrameHierarchyView`)" |
| Library, Collections, Publication, conflicts | "Collection surfaces are built in code" |
| History, Beat window, Clipboard, Dangerous, Core tabs | "Other tabs" |
| resource tabs and canvases | "Resource tabs and canvases" (and `Resources/CLAUDE.md`) |
