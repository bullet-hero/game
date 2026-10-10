# CLAUDE.md - Assets/Code/Services/Shared/Utils

Read `Assets/Code/Services/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`Utils/PanelSwipeHandle.cs` / `PanelSwipeMath.cs` / `PanelSwipeState.cs`** - the collapsible
  side panel: a width rather than a bool, clicked or swiped by its handle. Moved here from
  `Services.GameEditor` when the sandbox screen needed the same panel; the design record is still
  `Docs/Editor/PANELS.md`. `PanelSwipeMathTests` stayed in `Services.GameEditor.Tests`, because it
  pins the numbers of the editor's own `EditorSettings.asset`.

- **`Utils/UIFocusUtils.cs`** - moved here from `Services.GameEditor` when the shortcut service did,
  since a service in this assembly cannot reach up into that one. `IsEditingText(root)` is what every
  polled shortcut handler guards on.

- **`Utils/SettingsValues.cs`** - the field-by-field UI↔`GameData.Settings` binding for
  `SettingsView`, one `<Category>_<Field>` pair (queried by matching `kebab-case` element name) per
  setting, each with a matching `_Changed` handler and a line in both `Push()` (data→UI) and `Pull()`
  (UI→data, currently unused by `SettingsView` itself but kept for completeness/other callers).
  **This file is 100% boilerplate-by-design** - when `UserSettings` gains a new field, add the
  matching triad (field declaration + `Q<T>("kebab-case-name")` + `_Changed` handler +
  `Register()`/`Push()`/`Pull()` lines) rather than trying to generalize/reflect over it; the flat
  repetition is what keeps each setting's UI wiring greppable and independently debuggable.

- **`Utils/UIUtils.cs`** - static math ported from Unity's own drag-field internals (int/float drag
  sensitivity curves, `NiceDelta` axis-locking for click-drag, decimal rounding/clamping helpers).
  Consumed today by `Services.GameEditor`'s `FrameLabelField`/`SpeedLabelField` (custom
  `IValueField<T>` drag-to-scrub labels) and `DragScaledIntegerField`, and by this assembly's
  `UI/FieldInputNumbers` - kept here instead of in `GameEditor` because it's
  screen-agnostic and could be reused by any future drag-numeric-field control.

- **`Utils/ApplicationUtils.cs`** - `QuitAsync()`, the Android swapchain-update-bug
  `UniTask.DelayFrame(3)`-before-quit workaround, extracted here so both `Services.Menu`'s
  `ExitGameView` and `Services.Game`'s `GamePauseView`/`GameResultView` "exit game" paths share one
  implementation instead of duplicating the delay.

- **`Utils/InputSystemExtensions.cs`** - `SubscribeStarted`/`SubscribeCanceled`/`SubscribePerformed`
  extension methods on `InputAction`, each returning an `IDisposable` that unhooks the handler
  (`Disposable.Create`). `KeybindingsService` hooks its `Cancel` action with `SubscribePerformed`; reach for
  the `Started`/`Canceled` variants directly when you need press/release edges instead of the
  "performed" event.

- **`Utils/ScopeExtensions.cs`** - `RegisterView`/`RegisterViewUnmanaged` VContainer extensions (query
  `root.Q(name)`, throw `ArgumentNullException` if the UXML element is missing, then register the view
  type with that element as a constructor parameter). This is the mechanism every `*Scope.cs` in the
  project uses to wire a UI Toolkit view class to its root element - see `Docs/Architecture/COMPOSITION.md`
  for the managed (`RegisterView`) vs. unmanaged (`RegisterViewUnmanaged`) distinction.
  Throwing on a missing element name is intentional/desired: it turns a silent null-ref later into an
  immediate, readable startup failure pointing at the wrong UXML name.

- **`Utils/AnchoredPopupLayoutMath.cs`** - where a popup of a known size may sit so all of it stays
  on screen; it FLIPS at an edge rather than sliding, so no item lands under the cursor that opened
  it. Pure `float2` math, covered by `Tests/AnchoredPopupLayoutMathTests`. It used to be
  `Services.GameEditor`'s `ContextMenuLayoutMath` and moved here when a second caller appeared -
  `Services.Root`'s hint tooltip, which that assembly could never have lent it downwards.

- **`Utils/MaskBits.cs`** - the testable half of `Elements/EnumMaskEditor`: `Has`/`Add`/`Remove`
  over any flags enum whatever its underlying type (`Convert.ToInt64` + `Enum.ToObject`, since the
  four masks in the project are byte- and ushort-backed), `IsSingleBit`, `Humanize`, and `Format` -
  the `10101` readout, ONE DIGIT PER DECLARED SINGLE BIT rather than per bit of the underlying type,
  or a byte-backed enum with five members prints three zeroes nothing can ever set. The split exists
  because a `Toggle` sitting on no panel dispatches no `ChangeEvent`, so nothing that drives real
  controls is reachable from EditMode at all; `Tests/MaskBitsTests` is what it leaves behind.

Settings plumbing, popup placement and mask traps: `Docs/Architecture/SHARED_UI.md`; panel swipe: `Docs/Editor/PANELS.md`.
