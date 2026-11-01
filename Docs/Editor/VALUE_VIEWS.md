# Value views: the field-editing widgets

Split out of `Assets/Code/GameEditor/Composites/AGENTS.md`, which keeps the summary and links here.

`GameEditor`'s `Composites/` holds typed field-editing widgets for the SDK's polymorphic
`IFloat`/`IVector2`/`IVector3`/`IString`/`IColor` "Value" interfaces, the limits that reach them, the
mixed-value display and the ThemeRef contract. The views that host them are in `INSPECTOR.md` and
`EDITOR_VIEWS.md`.

## `IValueView<TValue>` and its leaves (`Composites/Values/`)

Each value interface has Value/RandomMinMax/... variants selected by a `DropdownField`.
`IValueView<TValue>` is the contract (`Bind`/`Unbind`/`ValueChanged` `IObservable<TValue>`); concrete
leaves are `FloatValueView`/`Vector2ValueView`/`Vector3ValueView`/`StringValueView`/`Color3ValueView`/
`Color4ValueView`/`AlignmentValueView` (Pivot/AnchorMin/AnchorMax/CameraPivot - wraps
`Vector2ValueView` + `AlignmentPresetsView`'s preset grid).

- **Deliberately Operation-agnostic** - they only ever emit a brand-new `TValue` on change; the owning
  `Services.GameEditor` view decides how to turn that into an `Execute(...)` call. This is what lets one
  view be reused unmodified across every track sharing that value shape (e.g. Rotation and FontSize both
  `IFloat`).
- **Switching the dropdown variant carries the current scalar/point over as a seed** instead of
  resetting to 0/default - preserves the author's place mid-edit. Copy this when adding a new variant to
  any of these.
- **`IValueView<T>` is the only family; don't reintroduce a second one.**
  `BaseCompositeField<TField>`/`FloatCompositeField`/`IField` were an older parallel abstraction of the
  same idea, stubbed (`OnTypeChanged` emitted nothing) and referenced by no view - deleted.
- **The alignment grid is nine fixed cells plus a column built from data**: nine rectangular anchors is
  what a rectangle HAS, while the shape column is one button per built-in form whose centre of mass is
  not its box centre - six of them (RightTriangle, Triangle, Pentagon, Heptagon, Nonagon, Hendecagon),
  where the old hand-written grid spelled out four. Callers pass it as `IReadOnlyList<ShapePivotPreset>`
  (`Composites/Values/ShapePivotPreset.cs`) - value, tooltip and an icon FACTORY, because the only thing
  that can draw a shape into a `VisualElement` lives a layer up in `Services.GameEditor` and this
  assembly must not reach it. **Only the Pivot field passes them**: an anchor positions an object inside
  its parent's rect and a camera has no shape, so "put this on the pentagon's centre of mass" is not an
  answer either of those questions has.
- `Vector2Fields` is a smaller reusable "X/Y pair" building block used both inside `Vector2ValueView` and
  directly by UV editing (concrete `Vector2Value`, no dropdown needed).
- **`ColorWheelView`** (HSV wheel + RGB/alpha sliders; it lives in `Shared/UI`, namespace
  `BH.Shared.UI`, so the settings screen can use it too; `EDITOR_VIEWS.md`, "Colour wheel") is composed
  inside `Color3ValueView`/`Color4ValueView` but isn't itself an `IValueView<T>`. **It emits TWO streams
  and picking the wrong one fills the undo history**: `ColorChanged` fires on every pointer move and every
  slider tick (a live preview), `ColorCommitted` once the author has stopped - on the wheel's own
  pointer-up, and after a short settle for the sliders, which have no release that reaches it. Anything
  turning a colour into an OPERATION takes the second, which is why both value views above do; one pass
  around the hue ring otherwise leaves an undo step per frame it was dragged through. A draft editor that
  writes no operation (`ThemeEditorView`) keeps the live one.

## Field limits (`Composites/Fields/`)

How an authored value's SDK limits reach the control editing it. The `[RuleInRange]` sits on the MODEL,
and a widget cannot read it (one `Vector2ValueView` edits both a `PosKey`, ±10000, and a `ScaKey`, ±100 -
and the bound lives on the *keyframe wrapper*, not on the `Vector2Value` underneath), so the limits travel
as a value instead:

- `ValueRange` - min/max + optional step + optional display unit; `Clamp`/`Snap`/`Apply`/`Describe`. Pure
  arithmetic, no Unity types, so every decision is testable (`Tests/ValueRangeTests`). Build it from
  `BH.SDK.Rules.*` constants - **never write the numbers as literals**, or the limit the author sees
  drifts from the one validation enforces.
- `ValueClampReporter` - the **single** place a clamp happens and the only place it is reported. `Sink`
  (default `BHLogger`, repointed at the editor's own `UserLogger` by `Services.GameEditor`'s
  `EditorEntryPoint`) and `Enabled` are the two switches. Snapping is deliberately never reported - a step
  is the field's resolution, not the author overstepping.
- `BoundedFieldRow` / `BoundedIntFieldRow` - slider + number field for a narrow interval, number field
  alone past `EditorSettings.Inspector.MaxSliderSpan`. The number field is built here rather than via
  `Slider.showInputField` on purpose: the built-in one clamps *inside* the slider before any
  `ChangeEvent` escapes, so the typed value never reaches us and there would be nothing to report.
  `SetValueWithoutNotify` shows the model's value untouched, out of range included - an existing level's
  bad number is not an edit the author just made.
- `ValueFieldClamp` - the same clamp funnel for the OTHER shape: a `Composites/Values/*ValueView` edits a
  polymorphic SDK value through a template's named `FloatField`s, so it cannot use `BoundedFieldRow`
  (which builds its own controls). Read the field, run it through `ValueClampReporter`, put the result
  back. Kept out of `ValueClampReporter` itself so that type stays free of `UnityEngine.UIElements` and
  therefore testable outside a live panel.

## Mixed values (`Composites/Fields/MixedValue.cs` / `MixedValueUI.cs`, `Composites/Values/IMixedAware.cs`)

"The selected targets disagree about this field". `MixedValue` is pure comparison
(`TryGetCommon`/`AllEqual`/`Mask`, covered by `Tests/MixedValueTests`); `MixedValueUI` is the one place
that decides HOW a disagreement is shown, and the split between its two mechanisms is decided by what the
control IS, not by preference: anything deriving from `BaseField<T>` uses UIElements' own
`showMixedValue` (verified present in the RUNTIME UIElements module on 6000.5.3f1), everything
hand-drawn takes the project's `.mixed-value` class plus, where it shows text, the displayed dash
(`MixedValueUI.Dash`).

`IMixedAware.SetMixed(ValueMixedMask)` is the opt-in every `IValueView<T>` implements - deliberately NOT a
member of `IValueView<T>` itself, copying `IThemeRefAware`'s shape next door for the same three reasons (a
generic base reaches it via `is`, a view with no mixed state simply does not implement it, and
`IValueView<T>` stays the minimal contract its own doc comment is proud of). It takes a MASK and not a
bool because `Bind` still supplies the baseline for the components that DO agree.

## ThemeRef picking (`Composites/Values/IThemeRefAware.cs` / `IThemeRefPicker.cs`)

The ThemeRef color-index picker's `GameEditor`-side contract. `Color3ValueView`/`Color4ValueView`
implement `IThemeRefAware.SetGlobalFrame(int)` so a generic track-view base (which doesn't know its
concrete `TValueViewImpl`) can tell them which keyframe's *global* frame to resolve a theme color against,
via an `is IThemeRefAware` type-test rather than widening `IValueView<T>.Bind` for every non-color view.

`IThemeRefPicker` (`Open(globalFrame, currentIndex, onPicked)` / `ResolveColor(globalFrame, index)`) is
declared here, in the engine/UI-agnostic assembly, purely so the real implementation
(`ThemeRefSelectorView`, `Services.GameEditor` - needs `GameData`/`EditorSettings`/the open `Level`) can
be constructor-injected into `Color3ValueView`/`Color4ValueView` instead of reached via a static/global
lookup. The older `Composites/Values/ThemeRefPickerBridge.cs` static bridge this replaced has been
deleted - don't reintroduce one. Both frame args are always **global** - a per-object color track must
convert its local keyframe frame via `obj.Span.ToGlobalFrame(localFrame)` first.

## `Values/OperationValueCached<T>`

The tiny "was this Set yet" cache struct (`UpdateValueOperation`/`EditObjectOperation`/
`CreateObjectOperation` all hold one or more of these). Not related to `Composites`/UI despite the folder
split - this is pure operation-side bookkeeping (`Docs/Architecture/LEVEL_OPERATIONS.md`).
