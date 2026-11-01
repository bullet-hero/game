# AGENTS.md - Assets/Code/Services/Shared/Elements

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Elements/` also holds the two PRESS gestures** - `LongPressGesture` (hold) and
  `SecondaryPressGesture` (right click), moved down from `Services.GameEditor` when the level
  browser needed the same pair its hierarchy already had. Neither decides who OWNS a press: that is
  still the editor's `EditorInputRoles` table, and what crosses down here is only "one happened".
  `LongPressGesture` works on touch only because `PointerLeave`
  is never a cancel, since an ancestor taking pointer capture makes a perfectly still finger produce
  one. It also does NOT consume the press, so a surface that must not act twice swallows the click
  itself (see `LevelBrowserView`).

- **`Elements/`** - the project's UXML custom controls, and currently only the hint system's:
  `HintTooltipButton`/`HintWindowButton` (`[UxmlElement]`, one `key` attribute carrying the FULL
  localization key), `IHintButton`/`HintKind`, the bubbling `HintRequestEvent` they raise, and
  `LongHoverGesture`. They sit in this assembly rather than in `Services.Root` (which owns the
  service and both surfaces) because every screen's `.uxml` must be able to instantiate them and
  `Services.Root` must be able to see them - this is the assembly both sides already reference, so
  no asmdef changes. `LongHoverGesture` is the hover twin of `LongPressGesture` (above) and a
  separate type on purpose: the rules INVERT (there `PointerLeave` is
  deliberately not a cancel, here it IS the cancel; there `PointerDown` arms, here it cancels), and
  touch refuses to arm at all since a finger has no hover. Read `Docs/Architecture/HINTS_AND_TOOLTIPS.md`,
  "Hints", for the whole design.

- **`Elements/EnumMaskEditor.cs`** - a flags enum as a column of toggles, one per DECLARED SINGLE
  BIT (so `None` and every aggregate like `ObjectTypeMask.All` get no column of their own),
  optionally over a `10101` readout. Generic, so UXML could never instantiate it whatever it was
  declared as: a host fills a plain empty container instead, the arrangement
  `ToggleImageButtonWrapper` and `ButtonMaskGroupWrapper` already take. Three screens draw one -
  the Controls panels' dash-key and dash-button masks (`BaseControlsPanelView.BuildMask`, readout
  OFF: a dash-key mask is read as a list of keys), the settings screen's partial-expansion mask, and
  the editor's own `ExpansionMaskView`.

  **What it deliberately does NOT know** is as much the point as what it does: it never saves, never
  resets a control session and never guards against its own pushes. The Controls panels need all
  three and keep them where they were (`Write`/`MarkChanged`); the other two callers need none of
  them, and an element that had absorbed those rules would have grown a flag per caller. `Refresh()`
  pushes model to UI with `SetValueWithoutNotify` throughout, so a push is never read back as an
  author's edit.

- **`XYPad`, `StickCurvePreview`, `ScreenAnchorPicker`** - the settings screen's bespoke faces
  (`[UxmlElement]`, built from code by their owners). All three OWN NO VALUE, the rule
  `AlignmentPresetGridWrapper` already follows: the pad and the picker emit (`Changed`, `Picked`) and
  the owner writes the fields; the curve only draws, sampling the drivers' own
  `CursorResolver.ApplyDeadZone` + `ControlInputMath.ApplyResponseCurve` so it cannot drift from what a
  stick does. The picker draws the layout AFTER handedness and mirrors a tap back, so what is stored
  stays the right-handed anchor (`OnScreenLayout.Mirror` is its own inverse). Colours come from the
  resolved style (`color`, `border-color`), set in `SettingsStyle.uss` / `ControlsStyle.uss`.

Why these elements and gestures are shaped as they are (hint event, gesture rules, registry): `Docs/Architecture/SHARED_UI.md`.
