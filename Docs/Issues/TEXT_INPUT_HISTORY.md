# Editing values on a phone

> **Status:** built and shipped; recorded 2026-09-08.

The design record for the on-phone half of field editing: dragging a number with a finger, and
typing one in. Both were broken, and they turned out to be one problem with one shape.

## 1. The bug: no scrub worked on a phone, anywhere

The editor's transport carries two drag-to-scrub readouts - the time counter in `time-panel` and the
speed field beside it - and every numeric field in the inspector carries UI Toolkit's own label
dragger. On a phone none of the three could be moved at all.

The cause is one sentence of Unity's manual, on the Mouse events page:

> Mouse events occur when you interact with the UI using a mouse. Touch, pens, or other pointing
> devices generate other events, not mouse events.

Every scrub in this project is built on `FieldMouseDragger`, which listens to
`MouseDownEvent`/`MouseMoveEvent`/`MouseUpEvent`:

- `Services/GameEditor/UI/FrameLabelField.cs` - the time counter,
- `Services/GameEditor/UI/SpeedLabelField.cs` - the speed field,
- `UnityEngine.UIElements.FloatField`/`IntegerField` - their built-in label dragger is the same class.

So in a runtime panel a finger never reached any of them. It is not a bug in any of the three; it is
the class they all share being mouse-only by definition.

> **This premise does not hold on 6000.6** - `FieldMouseDragger` takes pointer events there and only
> the name still says mouse. Read §9 before acting on anything in this section.

## 2. The other half: typing a value in

Three separate complaints, all on a phone:

- **The keyboard covers the field.** The editor is locked to landscape (see `ORIENTATION_HISTORY.md`),
  where a soft keyboard takes roughly the lower half of the display. There is nothing to scroll the
  inspector into - the space does not exist.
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
  question nobody has to ask - Android reports its keyboard rect late and sometimes wrongly, and the
  bar simply never occupies the half of the screen the keyboard takes.

**The sign button is functional, not decorative.** Android's `NumberPad` and `DecimalPad` ship no
minus key, and most numeric fields here accept negative values, so `+/-` is the only way to enter
one on a phone. `FieldInputKeyboard.NeedsSignButton` is where that is declared, and
`FieldInputKeyboardTests` pins it.

**Commit semantics are the field's own, never chosen by the window.** A field carrying `isDelayed`
(almost everything in the editor) is written on Done alone; one without it is written on every
keystroke, which is what the command palette and the level search need - the list under the bar has
to filter as the author types.

## 4. The rule that made the scrub fix safe: the mouse is never touched

The new path ignores the mouse pointer entirely (`evt.pointerType != PointerType.mouse`), so
`FieldMouseDragger` keeps every drag it already handles, on every field, including the two Label
fields that construct one themselves. Two consequences worth stating:

- Desktop behaviour is unchanged by construction rather than by testing.
- No value can receive one delta twice, which is what a second manipulator listening to both pointer
  and mouse events would have produced on a mouse.

The second point holds for the MOUSE and for nothing else: on a phone the value does take the delta
twice, because the dragger it was meant to stay clear of is itself pointer-driven here - §9.

## 5. The gesture: the axis decides, and a tie goes to the scroll

A numeric field on a phone lives inside a `ScrollView`, so the same stroke has to mean two things -
sideways it edits, downwards it scrolls. `Services.Shared`'s `ScrubGesture` decides which, and the
rule is deliberately not a distance threshold: a stroke of 6 px right and 6 px down measures 8.5 px,
would cross a distance threshold, and would steal a scroll the author was clearly starting.

The **first axis to cross the threshold wins the stroke outright**, and an exact tie goes to the
scroll. Losing an edit costs one more stroke; losing a scroll costs the author their place on a panel
taller than the screen. Rejection is terminal for the life of the stroke - a finger that started
downwards and curved sideways is still a scroll in progress, and re-arming would hand the value a
jump the size of however far the panel had already travelled.

`ScrubGestureTests` pins all of it, including both cases that only look like edge cases (the diagonal
tie, and the curve out of a rejection).

## 6. Shape: one service on the panel root, not a manipulator per field

The same payoff `HintRouter` records. Numeric fields are declared in both directions - 55 in
`EditorScreen.uxml`, 64 in `LevelSettingsScreen.uxml`, plus everything `GeneratorFormBuilder` and
`RawFieldFactory` build at runtime - so a manipulator attached at construction would have covered the
smaller half of them. One registration on `panel.Root` reaches every field on every screen, and
nothing opts in.

Two entry points into it, and the second exists for a mechanical reason:

- **By type**, walking up from `evt.target`: `FloatField` implements `IValueField<float>` and
  `IntegerField` implements `IValueField<int>`, and that interface is exactly what the mouse dragger
  drives - `ApplyInputDeviceDelta`, `StartDragging`, `StopDragging`. Nothing about dragging is
  reimplemented; the existing mechanism is re-plugged into pointer events.
- **By registration**, for the two transport readouts: they are drawn by a `Label`, so they cannot be
  found in the tree by type. Both already implement `IValueField<T>` in full, so neither one's logic
  changed at all - each gained a `RegisterZone` in its constructor and an `UnregisterZone` in
  `Dispose`.

The drag math is `Services.Shared`'s existing `UIUtils` (`CalculateIntDragSensitivity`,
`CalculateFloatDragSensitivity`, `NiceDelta`, `Acceleration`, `RoundBasedOnMinimumDifference`) - the
same functions the two Label fields already called. The start value is captured on `Start`, as the
mouse dragger does it: sensitivity is a function of where the value began, and recomputing it from the
live value makes a long drag accelerate into nonsense.

## 7. What is deliberately not here

- **No setting.** The mode is resolved from `UnityEngine.Device.Application.isMobilePlatform` - the
  `Device.*` wrapper, so the Device Simulator is honoured, exactly as `ControlService` does it.
- **No steppers in the inspector.** Space in landscape is worth more than the buttons; the step keys
  live in the input window, where there is room for them.
- **No keyboard-height inset.** The top anchor removes the question rather than answering it.
- **No declared rows.** The arrows walk a ROW (`FieldInputRow`) so a Vector2/Vector3 is typed in one go;
  the row is DISCOVERED as the pressed field's nearest ancestor holding more than one field, capped at
  two levels up (the X/Y/Z container of a composite, never the panel holding twenty of them). Declaring
  siblings would touch about forty call sites and both `.uxml` screens, and go stale on the first
  rearrangement, while the visual tree already knows.
- **Parsing is invariant culture, both ways** (`FieldInputTarget`): a level's numbers travel through
  `level.json` and this window, and a comma-decimal device must not write a value the file cannot hold.
  The soft keyboard's decimal key is the platform's own, so a comma typed there is accepted and
  normalized.
- **Masking is its own answer, not a `FieldInputKind` member.** The one masked field is a passphrase;
  masking is not a keyboard choice (a password takes the ordinary letter keyboard), and folding the two
  would make "which layout" and "hide the glyphs" one decision.

## 8. The bug the first version shipped with: one lost up-event latched the whole screen

Reported as "any tap on the screen scrubs the level". It appeared only after the time counter had
been touched once, and once it appeared nothing cleared it - the service is app-wide, so leaving the
editor did not either.

**The stroke state could be cleared by exactly one thing.** `PointerScrubService` held the gesture,
the target, the pointer id and the captured element, and every one of them was released only by a
`PointerUpEvent` or `PointerCancelEvent` reaching the panel root with a matching pointer id. Meanwhile
`OnPointerDown` refused to arm anything for as long as the gesture was not `Idle`. So a stroke that
ended any *other* way left the service armed forever, on whatever it had been dragging last:

- `OnPointerMove` went on feeding `_scrub.Apply(delta)` for every move carrying that pointer id, and
  a phone reuses the first finger's id for every later touch - so every touch on the screen moved
  that value;
- `OnPointerDown` could never re-arm, so no other field was reachable again either.

With the time counter as the last target, that is the whole level being scrubbed by any touch.

**Two rules make the state impossible to latch**, and neither is a retry:

- **A pointer cannot go down twice without coming up.** A `PointerDownEvent` carrying the id of a
  stroke believed to be live is therefore proof that the previous stroke's end was lost: it re-arms
  instead of being dropped. A *different* id is still ignored - that is a genuine second finger, and
  one stroke owns the gesture.
- **Nothing is ever captured.** This one took a second pass to get right, and it is worth reading in
  full below.

Plus: the drag is ended by `Reset` on all four paths out rather than by each caller (tracked by
`_dragging`), and `UnregisterZone` drops a stroke still live on the zone being torn down.

### 8.1 The capture was the wrong tool, and the first tap paid for it

The first pass kept the capture and only moved it to the panel root, so that a pooled row rebuilt by
the scrub itself could not carry the stroke out of the root's propagation path. That fixed the latch -
and left a visible remainder: **the first tap after a stroke whose end was lost was swallowed**, which
on the editor screen reads as a stray deselect.

The mechanism is in UI Toolkit's dispatch, not in this code. While a capture exists, a pointer event
is dispatched to the **capturing element** - `PointerDownEvent` included - so the next press was
targeted at the panel root instead of the button or the viewport under the finger. The stale-press
rule then released the capture and re-armed correctly, but the propagation path of *that* event was
already fixed: nothing can hand the press back to where it landed. So the latch was cleared by the
tap it ate.

The capture is gone entirely now, and the point is that it never bought anything here:

- **Delivery** - every element this service can reach is a descendant of the root it listens on, so
  the whole stroke trickles through it whether or not anyone holds the pointer. A capture taken by a
  `ScrollView`, or by UI Toolkit's own field dragger (§9), changes the event's target but keeps the
  root in the path, and trickle-down reaches the root first either way.
- **Exclusivity** - that is `StopPropagation` in `Drag`, which stops the move above every descendant,
  and the same call on the up, which is what keeps a scrub from ending in a click. Neither needs a
  capture.

What is genuinely given up is hearing `PointerCaptureOutEvent` when another manipulator takes over
mid-stroke. It costs nothing that has been observed: a stroke that belongs to a `ScrollView` is
rejected by the axis rule (§5) before a scrub ever starts, and a pinch begins on the timeline, which
carries no scrubbable field.

**Not unit-tested, and the reason is structural**: `_mobile` is read from
`UnityEngine.Device.Application` at construction, so in an EditMode test `Initialize` returns before
registering anything, and the service needs a real `PanelRenderer` tree plus the input window besides.
`ScrubGesture` - the half that is pure - was already covered and did not change.

## 9. `FieldMouseDragger` is mouse-driven in NAME ONLY, and §1's premise is wrong on 6000.6

Reflected against the Editor's own `UnityEngine.UIElementsModule` on **6000.6.0f1**,
`FieldMouseDragger<T>` registers `UpdateValueOnPointerDown` / `UpdateValueOnPointerMove` /
`UpdateValueOnPointerUp` and a `KeyDown`, through one `EventCallbackGroup` named
`OnDragElementPointerAndKeyDown`. There is no `MouseDownEvent` anywhere in it. Unity migrated the
class to pointer events and kept the name.

So the sentence this whole feature was designed around - "in a runtime panel a finger never reached
any of them" (§1) - **was true of an older Unity and is not true here.** What follows from that:

- **A finger already drags every `FloatField` and `IntegerField` label** natively, with no help. The
  only fields that genuinely could not be dragged are the two the project draws with a `Label` and
  therefore had to drive itself, and the typing half (§2, §3) is unaffected either way.
- **`PointerScrubService` is a SECOND pointer-driven dragger on the same fields.** A press on a
  field's label (the dragger's own drag zone) is now seen by both, so the value takes the delta
  twice and two things compete for the pointer capture. It is invisible on the two `Label` fields,
  which skip constructing a dragger on a phone, and on a field's input area, which is outside the
  drag zone.
- **Compatibility mouse events are a dead end.** They are still generated (`PointerEventBase` keeps
  `GetPooledCompatibilityMouseEvent`), but nothing consumes them: not the dragger, and not this
  project, which listens to no mouse event but `WheelEvent`. Suppressing them with
  `PointerDownEvent.PreventDefault()` would therefore change nothing observable - and that method is
  **obsolete** as of this version ("Use StopPropagation and/or FocusController.IgnoreEvent"). It was
  tried and reverted; `OnPointerDown` carries a note so it is not tried again.

### 9.1 The same interface swept in every slider, and one of them is the playhead

Reported as "pressing the dragger anywhere but the text sends the playhead near the end". The dragger
is the editor's global time scroller - `EditorScreen.uxml`'s `timeline-progress`, a `ui:Slider` with
`high-value="1"` spanning the rest of the transport strip, whose value `EditorView` multiplies by the
level's duration to get `PlayData.timeLevel`.

**`BaseSlider<T>` implements `IValueField<T>`** (reflected: `Slider` → `IValueField<float>`,
`SliderInt` → `IValueField<int>`), because that is what lets a `BaseField`'s label dragger drive one.
`ScrubTargets.Resolve` matched on that interface, so every slider in the game was a scrub target. Two
things made that harmful rather than merely redundant:

- **A slider is already steered by a finger, completely.** Its `dragElement` and its track both take
  pointer events (`SetSliderValueFromDrag`, `SetSliderValueFromClick`), so the press was handled
  twice and nothing was gained by the second handler.
- **`ApplyInputDeviceDelta` moves an ABSOLUTE amount per point of travel**, sized for a field with no
  range, and its sensitivity is *floored* rather than scaled to the field. Against a 0..1 slider that
  is roughly the whole range per centimetre of finger - the playhead crossing the level from a press
  meant to nudge it.

`ScrubTargets.Resolve` now returns `null` on a `BaseSlider<float>`/`BaseSlider<int>` before the
interface match, so the press belongs to the slider alone. Nothing is given up on the typing side
either: a slider is not a field `FieldInputRow` collects, so it never had an input-window tap.

### 9.2 The fix was subtraction, and it took the by-type entry with it

`ScrubTargets.Resolve` is **gone**. It was the "by type" half of §6, and once `FieldMouseDragger`
turned out to be pointer-driven there was nothing left for it to do that UI Toolkit was not already
doing - while the same walk was the thing sweeping in every slider (§9.1). `ScrubTargets` now offers
`For<T>` alone, for the two readouts drawn with a `Label`, which hand themselves in by registration.
Nothing is discovered any more.

**The subtraction does not stand on its own**, and the naive version of it is worse than the bug: with
no scrub target, a press on a `FloatField` fell into the branch written for text fields and opened the
input window **on the press**, killing the drag entirely. So `OnPointerDown` gained the distinction
the by-type entry used to blur - a field that drags itself is armed as a **watcher**:

- the gesture is begun with a **null target**, so a stroke that commits to an axis is the field's own
  drag and is simply dropped (`OnPointerMove` resets instead of dragging, and never calls
  `StopPropagation`, so every move reaches the dragger);
- a stroke that never moves is a tap, and opens the input window on the up exactly as before.

A `TextField` still has the press consumed at down time - it has nothing to drag, and letting the
press through is what would focus it and raise the keyboard behind the layout.

**What is given up, stated plainly:**

- **Drag feel.** Inspector fields now move on Unity's sensitivity curve rather than the `UIUtils`
  one §6 describes. The two `Label` readouts keep theirs, `FrameLabelField` included - which is the
  one that mattered, since its curve is framerate-derived (`FrameScrubMath`) rather than
  value-derived.
- **The axis rule, on those fields.** `FieldMouseDragger` has no notion of an axis, so a stroke that
  starts on a numeric field's label and travels downwards drags the value instead of scrolling the
  panel. That is not a regression - the dragger was already doing it underneath this service - but it
  is now the only behaviour, and §5's reasoning says it is the expensive way to be wrong. Fixing it
  needs the press blocked at down time, and that is exactly the press a `ScrollView` needs in order
  to scroll at all, so it is not a change this service can make alone.

## 10. The window never raised the keyboard, and never let it go

Reported on a phone as three symptoms: the bar opened with no keyboard, Done closed only one of the
bar and the keyboard, and a numeric field took letters. Reflected against 6000.6, UI Toolkit's
`TouchScreenTextEditorEventHandler` ties the soft keyboard to the field's FOCUS and nothing else -
it opens on `FocusInEvent`, closes on `FocusOutEvent`, and its own Done/Cancel keys end in the field's
`Blur()`. Each symptom is one missing half of that contract:

- **`Focus()` in the same call as `Show()` was refused.** `VisualElement.canGrabFocus` reads
  `resolvedStyle.display`, which is still `None` until the next style pass, so the call silently
  focused nothing. The window now retries per scheduler tick until the field holds focus.
- **The keyboard's Done blurred a field the window was not listening to**, and the window's own Done
  hid the bar without blurring. A blur the window did not ask for, with no press on the bar that
  frame, now closes the bar with a commit (on Cancel, UI Toolkit has already restored the text, so
  the commit is the revert); hiding blurs explicitly.
- **Letters reached a number** because a numeric layout is a request - a hardware keyboard, the
  simulator or a third-party keyboard ignore it - and because the arrows moved between fields while
  the keyboard kept the layout it was opened with. `FieldInputNumbers.Sanitize` filters every
  keystroke by kind, and a move blurs and refocuses so the keyboard reopens for the new field.

The same pass stopped the window opening on a **disabled or read-only** field: `FieldInputRow` still
finds one (a press on it must not fall through), but `IsEditable` keeps it out of the row.

## 11. Open

- **The 8 px threshold is the one number here that was not derived.** It has to be tuned on a real
  device, against a real inspector, inside a real `ScrollView`.
- **iOS inline input is unverified.** The UI renders into its own render texture with a manual
  screen-to-panel mapping (`OverlayUIPanelService`), and a native inline input could be drawn against
  the screen rather than against that texture. If it is, `hideMobileInput = true` is the fix - the
  text is fully visible in the window either way.
- Touch drag sensitivity may need a multiplier of its own: the panel scales with the screen, so a
  gesture measured in panel points is not the same gesture a mouse makes in them.
