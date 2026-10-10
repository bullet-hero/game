# CLAUDE.md - Assets/Code/Services/GameEditor/Inspector

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## Inspector/

Design facts behind these views, the modals and `InspectorKey/`'s leaves: `Docs/Editor/INSPECTOR.md`.

right-panel "Object" tab: `InspectorView` routes to one/more
  `BaseInspectorObjectView<TObject>` leaves by `ObjectType` (every object type binds
  `InspectorRectView` as its base fields; Shape/Effect/Text/**Prefab** objects additionally bind
  their own type-specific leaf - `InspectorShapeView` is a `ShapeObject`'s: shape/texture/collider pickers (the shape and collider
  rows share ONE `SearchPickerView` opened on `SearchDomain.Shape` - same values, same two collections),
  the `ShaderType` dropdown (`inspector-shape-shader`), and next to it a **read-only** resolved
  label (`inspector-shape-shader-resolved`, "Auto → Opaque"/"Auto → Transparent") read straight off
  `LevelState.ShapeInstances.Shaders` - the same map the renderer consumes, never a re-derivation,
  since a label that disagrees with the pixels is the exact bug it exists to prevent.
  The shape row leads with **one more toggle than it used to**, `inspector-shape-link`: while it is
  on, picking a shape writes that same id into `ColliderId` as well, so a hitbox follows the
  silhouette without a second trip through the collider picker. Four things about it are decisions:
  it is a **mode, not a value** - `UserSettings.GameEditor.Interface.LinkColliderToShape`, per
  device, so `ShapeObject` grew no field and the level file did not change; it is a **modifier of
  one action** - only an explicit pick reaches it, and editing the collider on its own (either its
  picker or the `inspector-collision` toggle) is untouched; it **never consults the collision
  toggle**, so a collider that was Null is switched on; and **picking None never carries over**
  (`Utils/ColliderAutoBind`, `Tests/ColliderAutoBindTests`), since a Null `ShapeId` beside a real
  `ColliderId` IS how an invisible hitbox is authored. `OnShapePicked` is therefore the one picker
  handler that builds its own `GroupBuilder` rather than going through `ExecuteForAll` - two
  operation types, one undo step, because undoing half of it would leave a hitbox nobody authored.
  `InspectorPrefabView` is a placed `PrefabObject`'s leaf: an
  id-reference button to pick which `Prefab` template it points at, a read-only inner→materialized
  `ObjectId` list, the placement's own `Modifications` list - one row per per-instance override,
  value rendered via plain `ToString()`, clicking a row selects the object it targets, each row's
  `x` runs `OpLevelObjectRemoveModifications` and "Clear All" runs `OpLevelObjectClearModifications` -
  and "Edit Prefab"/"Save & Close Prefab" buttons calling
  `PrefabModeService.EnterPrefabMode`/`ExitPrefabMode`). `InspectorPrefabModeView` also lives in this
  folder but is a **tab root of its own** (`inspector-prefab-mode-tab`, a fifth alongside
  `Inspector`/`InspectorKey`/`InspectorEffect`/`InspectorAudio`): the *active template's* own
  resource-level settings (`PrefabId`, the root's `Name`, the root's own span length) plus a
  collapsed-by-default list of every
  object in it, each clickable to select via `PrefabTimelineView.SelectObject` - the ordinary
  scope-relative selection, which inside a template holds that template's own ids. A row REPLACES
  the selection rather than adding to it: the list is a jump-to surface, not a picking one.
  Shown only while `PrefabModeService.IsActive`; a placeholder covers it
  otherwise, same as every other "nothing to show yet" tab here. Also `InspectorObjectEffectView` (a
  duplicate quick-params box for `EffectObject`, linked to/from `InspectorEffectView`'s "To Object"
  button) and `TextAlignmentGridWrapper` (Text object's 3x3 alignment picker, manually-`new`'d like
  `Services.Shared`'s `ButtonMaskGroupWrapper`/`ToggleImageButtonWrapper`).

## Inspector/Contextual/

modal pickers. The per-resource selectors (`ParentSelectorView`,
  `TextureSelectorView`, `ShapeSelectorView`, `AudioSelectorView`, `PrefabSelectorView`,
  `ThemeSelectorView` and the rest) are gone - `SearchPickerView` replaced them all.
  `ThemeRefSelectorView` is the one left that follows the `Open(...)` / grid-of-cells / `Pick()`
  pattern: it implements `GameEditor`'s `IThemeRefPicker` (`Open(globalFrame, currentIndex,
  onPicked)`), see "ThemeRef picking" in `InspectorKey/CLAUDE.md`.
  Three **break** that convention, don't copy their shape for a new "pick once" selector:
  `CurveEditorView`/`GradientEditorView` (`Open(...)` returns an `IObservable<T>` that live-emits on
  every drag/edit, not a single commit) and `StringLocalizedEditorView` (live-applies per-entry
  edits, per its own doc comment).
  `SearchPickerView` is the generic one every resource field goes through - it is not a sibling of
  these, it is the engine every resource pick is built on. See `Services/Search/CLAUDE.md`.

- **Bind/Unbind pattern**: any view that shows "whatever is currently selected" (`InspectorRectView`
  and siblings via `BaseInspectorObjectView<T>`, `InspectorEffectView`, `InspectorAudioView`,
  `InspectorKeyView`'s track leaves via `IInspectorKeyTrackView`/`IInspectorAudioKeyTrackView`/
  `IInspectorEventKeyTrackView`) exposes `Bind(targets)`/`Unbind()`, guarded by an `IsBind` check,
  and is driven from the parent view - never by directly polling selection state.

- **Contextual pickers** (`Inspector/Contextual/*`) all share one shape: `Open(...)` populates a
  grid/list and shows the view; `Pick(value)` hides first, then invokes the
  callback once; Cancel/Close just hide with no callback. Copy this shape for any new picker.
  A "None" row picking `Null` is a `SearchFixedOption` the caller passes in
  `SearchPickerRequest.ExtraOptions` - **the caller decides, and it defaults to off**, because whether Null is legal is a
  property of the *field*, not of the picker: `ShapeObject.ColliderId` and a spawning generator's
  `Collider` treat Null as decoration, `ShapeObject.ShapeId` Null is an invisible hitbox and
  `ShapeObject.TextureResourceId` Null is the *default* (an untextured shape - the SDK dropped that
  field's `[RuleIPrimitiveIntNotNull]` for it), and a generator's clip parameter reads Null as
  "nothing to visualize",
  but `LevelTrack.AudioResourceId` carries `[RuleIPrimitiveIntNotNull]`, so `InspectorAudioView`
  leaves it off.
