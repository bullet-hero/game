# Editing values on a phone

The design record for the on-phone half of field editing: dragging a number with a finger, and
typing one in. Both were broken, and they turned out to be one problem with one shape.

## 1. The bug: no scrub worked on a phone, anywhere

The editor's transport carries two drag-to-scrub readouts — the time counter in `time-panel` and the
speed field beside it — and every numeric field in the inspector carries UI Toolkit's own label
dragger. On a phone none of the three could be moved at all.

The cause is one sentence of Unity's manual, on the Mouse events page:

> Mouse events occur when you interact with the UI using a mouse. Touch, pens, or other pointing
> devices generate other events, not mouse events.

Every scrub in this project is built on `FieldMouseDragger`, which listens to
`MouseDownEvent`/`MouseMoveEvent`/`MouseUpEvent`:

- `Services/GameEditor/UI/FrameLabelField.cs` — the time counter,
- `Services/GameEditor/UI/SpeedLabelField.cs` — the speed field,
- `UnityEngine.UIElements.FloatField`/`IntegerField` — their built-in label dragger is the same class.

So in a runtime panel a finger never reached any of them. It is not a bug in any of the three; it is
the class they all share being mouse-only by definition.

## 2. The other half: typing a value in

Three separate complaints, all on a phone:

- **The keyboard covers the field.** The editor is locked to landscape (see `ORIENTATION_HISTORY.md`),
  where a soft keyboard takes roughly the lower half of the display. There is nothing to scroll the
  inspector into — the space does not exist.
- **A number opens a QWERTY.** `keyboardType` was never set on any field in this project, so every
  numeric field asked for a full alphabetic keyboard and the author hunted for the digits.
- **No Done and no Cancel.** Committing meant guessing what the system keyboard's own keys did.

## 3. The decision: on a phone, a field is never edited in place

One decision collapses all four symptoms into one component. `PointerScrubService` intercepts the
press on the panel root; a tap opens `FieldInputWindowView`, and the field itself is never focused,
so the system keyboard never opens behind the layout at all.

That makes each of the three typing complaints a property of one place rather than of forty:

- `keyboardType` is set once, on the window's own field, by kind
  (`Services.Shared`'s `FieldInputKeyboard`: `NumberPad` / `DecimalPad` / `Default`).
- Done and Cancel are buttons.
- The window is anchored to the **top** of the screen. That is what makes the keyboard's height a
  question nobody has to ask — Android reports its keyboard rect late and sometimes wrongly, and the
  bar simply never occupies the half of the screen the keyboard takes.

**The sign button is functional, not decorative.** Android's `NumberPad` and `DecimalPad` ship no
minus key, and most numeric fields here accept negative values, so `+/-` is the only way to enter
one on a phone. `FieldInputKeyboard.NeedsSignButton` is where that is declared, and
`FieldInputKeyboardTests` pins it.

**Commit semantics are the field's own, never chosen by the window.** A field carrying `isDelayed`
(almost everything in the editor) is written on Done alone; one without it is written on every
keystroke, which is what the command palette and the level search need — the list under the bar has
to filter as the author types.

## 4. The rule that made the scrub fix safe: the mouse is never touched

The new path ignores the mouse pointer entirely (`evt.pointerType != PointerType.mouse`), so
`FieldMouseDragger` keeps every drag it already handles, on every field, including the two Label
fields that construct one themselves. Two consequences worth stating:

- Desktop behaviour is unchanged by construction rather than by testing.
- No value can receive one delta twice, which is what a second manipulator listening to both pointer
  and mouse events would have produced on a mouse.

## 5. The gesture: the axis decides, and a tie goes to the scroll

A numeric field on a phone lives inside a `ScrollView`, so the same stroke has to mean two things —
sideways it edits, downwards it scrolls. `Services.Shared`'s `ScrubGesture` decides which, and the
rule is deliberately not a distance threshold: a stroke of 6 px right and 6 px down measures 8.5 px,
would cross a distance threshold, and would steal a scroll the author was clearly starting.

The **first axis to cross the threshold wins the stroke outright**, and an exact tie goes to the
scroll. Losing an edit costs one more stroke; losing a scroll costs the author their place on a panel
taller than the screen. Rejection is terminal for the life of the stroke — a finger that started
downwards and curved sideways is still a scroll in progress, and re-arming would hand the value a
jump the size of however far the panel had already travelled.

`ScrubGestureTests` pins all of it, including both cases that only look like edge cases (the diagonal
tie, and the curve out of a rejection).

## 6. Shape: one service on the panel root, not a manipulator per field

The same payoff `HintRouter` records. Numeric fields are declared in both directions — 55 in
`EditorScreen.uxml`, 64 in `LevelSettingsScreen.uxml`, plus everything `GeneratorFormBuilder` and
`RawFieldFactory` build at runtime — so a manipulator attached at construction would have covered the
smaller half of them. One registration on `panel.Root` reaches every field on every screen, and
nothing opts in.

Two entry points into it, and the second exists for a mechanical reason:

- **By type**, walking up from `evt.target`: `FloatField` implements `IValueField<float>` and
  `IntegerField` implements `IValueField<int>`, and that interface is exactly what the mouse dragger
  drives — `ApplyInputDeviceDelta`, `StartDragging`, `StopDragging`. Nothing about dragging is
  reimplemented; the existing mechanism is re-plugged into pointer events.
- **By registration**, for the two transport readouts: they are drawn by a `Label`, so they cannot be
  found in the tree by type. Both already implement `IValueField<T>` in full, so neither one's logic
  changed at all — each gained a `RegisterZone` in its constructor and an `UnregisterZone` in
  `Dispose`.

The drag math is `Services.Shared`'s existing `UIUtils` (`CalculateIntDragSensitivity`,
`CalculateFloatDragSensitivity`, `NiceDelta`, `Acceleration`, `RoundBasedOnMinimumDifference`) — the
same functions the two Label fields already called. The start value is captured on `Start`, as the
mouse dragger does it: sensitivity is a function of where the value began, and recomputing it from the
live value makes a long drag accelerate into nonsense.

## 7. What is deliberately not here

- **No setting.** The mode is resolved from `UnityEngine.Device.Application.isMobilePlatform` — the
  `Device.*` wrapper, so the Device Simulator is honoured, exactly as `ControlService` does it.
- **No steppers in the inspector.** Space in landscape is worth more than the buttons; the step keys
  live in the input window, where there is room for them.
- **No keyboard-height inset.** The top anchor removes the question rather than answering it.

## 8. Open

- **The 8 px threshold is the one number here that was not derived.** It has to be tuned on a real
  device, against a real inspector, inside a real `ScrollView`.
- **iOS inline input is unverified.** The UI renders into its own render texture with a manual
  screen-to-panel mapping (`OverlayUIPanelService`), and a native inline input could be drawn against
  the screen rather than against that texture. If it is, `hideMobileInput = true` is the fix — the
  text is fully visible in the window either way.
- Touch drag sensitivity may need a multiplier of its own: the panel scales with the screen, so a
  gesture measured in panel points is not the same gesture a mouse makes in them.
