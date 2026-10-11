# CLAUDE.md - `Assets/Code/GameEditor/Composites`

Read `Assets/Code/GameEditor/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local; the full text is `Docs/Editor/VALUE_VIEWS.md`.

## Folder index

- `Composites/Values/` - `IValueView<TValue>` and its leaves, one widget per SDK value shape
  (`IFloat`/`IVector2`/`IVector3`/`IString`/`IColor`, variant picked by a `DropdownField`), plus the
  `IMixedAware` and `IThemeRefAware`/`IThemeRefPicker` contracts.
- `Composites/Fields/` - how an SDK limit reaches a control (`ValueRange`, `ValueClampReporter`,
  `BoundedFieldRow`, `ValueFieldClamp`) and how disagreement is shown (`MixedValue`, `MixedValueUI`).
- `Values/OperationValueCached<T>` - operation-side "was this Set yet" cache, unrelated to UI.

## Invariants

- **Operation-agnostic**: a view only emits a new `TValue`; the owning `Services.GameEditor` view
  turns it into an `Execute(...)`. `IValueView<T>` is the only family - don't reintroduce a second one.
- Switching the variant dropdown seeds the new variant from the current value - copy that in any new
  variant.
- **`ColorWheelView` has TWO streams**: an operation takes `ColorCommitted`, never `ColorChanged`
  (one undo step per dragged frame); only a draft editor writing no operation keeps the live one.
- **Never write a limit as a literal** - build `ValueRange` from `BH.SDK.Rules.*`. A clamp happens
  and is reported only in `ValueClampReporter`; snapping is never reported; keep that type free of
  `UnityEngine.UIElements`.
- `BoundedFieldRow` builds its own number field (`Slider.showInputField` clamps before any
  `ChangeEvent`); `SetValueWithoutNotify` shows an out-of-range model value untouched.
- `MixedValueUI` alone decides how disagreement looks: `BaseField<T>` -> `showMixedValue`, hand-drawn ->
  `.mixed-value`. `IMixedAware.SetMixed(ValueMixedMask)` stays OFF `IValueView<T>`.
- `IThemeRefPicker` is injected, never a static bridge (`ThemeRefPickerBridge` is deleted); both frame
  args are GLOBAL - convert with `obj.Span.ToGlobalFrame(localFrame)` first.
- This assembly must not reach `Services.GameEditor`: shape-pivot icons arrive as an icon FACTORY in
  `ShapePivotPreset`, passed by the Pivot field only.
