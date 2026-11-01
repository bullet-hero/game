# AGENTS.md - Assets/Code/Services/GameEditor/Utils

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.

Static helpers, mostly pure so a rule can be tested in EditMode (a `PointerDownEvent` cannot be
constructed there). Every helper, and the reasons behind each, is in `Docs/Editor/EDITOR_VIEWS.md`,
"Utils: pure rules and shared builders".

## Traps

- **`EditorInputRoles` is the ONE input-ownership table** - read it before adding any gesture to the
  editor. Nothing in its signatures is a `VisualElement` or an `InputAction`; live sensors hand it a
  `bool`. A hold opens the menu on every pointer; only the preview avatar redistributes ownership,
  and only in the viewport.
- **`ContextMenuView` and `DangerousActionView` are `Services.Shared`'s - nothing here may `AddChild`
  them**; an adoption kills both after the first editor session.
- **`ContextMenuAnchor` is captured once at the press**; resolving "here" at click time puts the
  object where the author never pointed.
- **A timeline's menu belongs to empty space only**, and timeline items have no hold gesture.
- **`HierarchyDropRules`**: `PrefabRoot` (-3) is a valid target only INSIDE a template, the camera and
  the local player only at level scope.
- **`TimelineCollapseRules` / `PrefabTintRules`** walk `ParentObjectId` through
  `ObjectScopeExtensions.TryGetObject`; an unset parent is never resolved to the template root. The
  tint means INHERITED, not overridden.
- **Adding a track touches several tables together**: `KeyOperationTypes`/`AudioKeyOperationTypes`/
  `LevelKeyOperationTypes` and their `*Value` twins (`GetValue` mirrors `GetStructural`),
  `LocalTracks`/`EventTracks`, `KeyTrackModificationFields`.
- **`ThemeDisplayUtils.Exists` must not depend on `TryGetName`.**
- **`InspectorRowActions` builders append through `AppendPair`**, never back through `AttachTo`
  (infinite recursion).
- `UIFocusUtils` is `BH.Services.Shared.Utils`, not this assembly's.
