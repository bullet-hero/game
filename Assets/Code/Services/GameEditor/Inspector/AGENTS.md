# AGENTS.md - `Assets/Code/Services/GameEditor/Inspector`

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder
index and the assembly-wide conventions. This file is folder-local. The full text of everything below
is `Docs/Editor/INSPECTOR.md` ("Shared shapes", "Object tab", "Modal pickers and editors").

## Folder index

- `Inspector/` - the right-panel "Object" tab: `InspectorView` routes to `BaseInspectorObjectView<TObject>`
  leaves by `ObjectType` (`InspectorRectView` always, plus the Shape/Effect/Text/Prefab leaf), and
  `InspectorPrefabModeView`, a tab root of its own (`inspector-prefab-mode-tab`).
- `Inspector/Contextual/` - the modals: `ThemeRefSelectorView`, `CurveEditorView`/`GradientEditorView`,
  `StringLocalizedEditorView`; every resource pick is `SearchPickerView` (`Assets/Code/Services/GameEditor/Services/Search/AGENTS.md`).

## Invariants and traps

- **Bind/Unbind**: a view showing "whatever is selected" exposes `Bind(targets)`/`Unbind()` guarded by
  `IsBind`, driven by its parent - never polling selection state.
- **A picker is `Open(...)` -> `Pick(value)` (hide FIRST, then one callback); Cancel calls nothing.**
  `CurveEditorView`/`GradientEditorView` (live `IObservable<T>`) and `StringLocalizedEditorView` break
  that shape - don't copy them for a "pick once" selector.
- **"None" is the CALLER's `SearchFixedOption`** (`SearchPickerRequest.ExtraOptions`, off by default):
  Null legality is the field's property (`LevelTrack.AudioResourceId` is `[RuleIPrimitiveIntNotNull]`).
- **The resolved-shader label reads `LevelState.ShapeInstances.Shaders`**, never a re-derivation.
- **`inspector-shape-link` is a per-device mode** (`UserSettings.GameEditor.Interface.LinkColliderToShape`),
  touches only an explicit shape pick, never carries None (`Utils/ColliderAutoBind`); `OnShapePicked`
  builds its own `GroupBuilder` - two operations, one undo step.
- **Bind a SET by id, re-resolve on read** (`BaseInspectorObjectView.Objects`); leaves never own their
  visibility (`ShowImpl` is a no-op).
