# CLAUDE.md - Assets/Code/Services/Root/Views

Read `Assets/Code/Services/Root/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Views/

`Views/Controls/` is **one foldout per panel**, and on every show only the device steering right now
is open (`ControlsDeviceView.ExpandOnly`, else the platform's first active device) - every device is
still listed and one click away, not a single device picked from a list.

**The settings screen folds what tunes the engine and opens what a player touches** (Graphics:
Framerate, Display; Interface: Gameplay, Game Interface; Game Editor: Saving, Camera, Grid; General's
two resource rows under Advanced). Authored in the `.uxml` `value`s, pinned by `Services.Shared.Tests`'
`SettingsDependencyTests`, recorded by `FoldoutCollapseGroup` on `Register` so the collapse button
reads the page right. It flipped twice - see that test's comment before flipping it again.

**`QuickSetupView`** - a questionnaire, one category per page (Language and sound, Graphics,
Controls; the steps above are tabs, Next only suggests), opened from Settings > General and once on a
first launch (`GameData.FirstLaunch`: there was no `settings.json` at boot). A card over whatever
opened it (`ManagedMode.View`), registered beside `SettingsView`, which re-pushes itself on
`Closed`. It owns no setting: every preset answer is a `Utils/QuickSetupPresets` patch over existing
fields, and which card is lit is derived by comparison on every push - no stored choice, so no
generation bump. The cards are `Button`s with EMPTY text and child labels (the Button trap). Controls
asks nothing: it points at the tutorial, a scope swap offered only from the menu or the sandbox
(`ScopeManager.ActiveKey`) and asked for through `GameData.TutorialRequested`. Saves exactly like
`SettingsView` (one debounced write, then `GameData.SettingsChanged`). `ShowAndWaitAsync` is for the
first-launch caller, which offers the tutorial only after it closes - and not at all when the
Controls page already opened it. **Only its buttons close it** (the cross, Done), and the same holds
for `Services.Shared`'s `TutorialOfferView`: neither subscribes `SubscribeBackdropClose`, and each
claims Back with a no-op `SubscribeCancelWindow` so the press is swallowed instead of reaching the
screen underneath. An accidental close skipped the questionnaire, and an accidental No on the offer
is stored for good.

**Second faces over existing fields** - segments over short dropdowns (`SegmentedDropdown`), chips
under the frame-rate caps (`ValueChips`), a pad for the stats anchor and the finger offset (`XYPad`),
the touch layout picker (`ScreenAnchorPicker`, which hides the two anchor dropdowns it replaces on
screen) and the stick curve (`StickCurvePreview`). None writes the model: each writes its field, whose
own binder stays the one writer, and each is refreshed after every push because a silent push is the
one change it cannot hear.

New folder, `Assets/Code/Services/Root/Views/` - two screens shared by every `Services.*` scope,
moved here from `Services.Shared` (`SettingsView`) or introduced fresh (`ErrorView`):

- `Views/SettingsView.cs` - the shared full-screen Settings UI. **One instance for the session**,
  registered in `RootScope.ConfigureSharedUI` against `Root.uxml`'s own `settings-screen`, so the
  Settings the pause menu opens is the very same object the main menu opens; it used to be registered
  three times, once per screen scope. Its `UserSettings` field-binding logic
  (`Utils/SettingsValues.cs`) still lives in `Services.Shared`.
- `Views/ErrorView.cs` - crash/error overlay, shown via `ErrorReportService.OnError`; lets the player
  copy/save a report or open the reports folder. Registered the same way as `SettingsView`, in the
  panel's `overlay-host` so it draws above every screen.
- `Views/Keybindings/KeybindingsView.cs` - the Settings screen's Keybindings tab. Its rows are
  built in CODE from `ShortcutCatalog`, not laid out in `.uxml`, for the reason
  the shortcut catalog is the list's only source: the catalog decides how many there are, so a
  hand-written row per shortcut would be a second place to keep in step and would go stale the first
  time a shortcut is added. It derives from `View` rather than from `BaseControlsPanelView` even
  though the two want almost the same contract, and that is not cosmetic - the base hard-codes its
  settings to `GameData.Settings.Controls` and calls `ControlService.ResetSession()` inside every
  write, which a keybinding edit has no business doing.
- `Views/Controls/` - the Settings screen's Controls tab: `BaseControlsPanelView` plus
  `ControlsActiveView` (the live readout), `ControlsCommonView` (a foldout) and the
  `ControlsDeviceView` host adopting the four device foldouts
  (`ControlsKeyboardMouseView`/`ControlsTouchscreenView`/`ControlsGamepadView`/
  `ControlsDeviceGyroView`). **Each device foldout owns its shared fields** - Active, the platform
  note, the mode, the five knobs - through `BaseControlsDevicePanelView` and one
  `ControlsDeviceCommon.uxml` instanced per device, so the same element names repeat four times and
  are always queried from the panel's own root. The priority list, the unsupported banner and the
  single re-bound device block are gone (user-settings generation 2 removed the priority). The split
  is not cosmetic: the settings tree really is that many independent groups, and one 800-line view
  binding all of them made the per-device parts impossible to find and impossible to show
  conditionally without a switch per field. Two rules every panel follows, each because breaking it
  produces a SILENT bug - **`Write()` ignores edits made while pushing** (dropdowns have no
  `SetValueWithoutNotify` for their string value, so a push would otherwise write the pushed value
  back into the model as if the player had typed it), and **`MarkChanged()` resets the control
  session** (recency, the cursor and every driver's gesture state are derived from these settings, so
  a changed mode has to start from a clean slate). Panels never save: they raise `OnAnyChanged` and
  `SettingsView` debounces the one write, the same contract `SettingsValues` has. All of them are
  registered once in `RootScope`, like `SettingsView` itself.
