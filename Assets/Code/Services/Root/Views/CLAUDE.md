# CLAUDE.md — Assets/Code/Services/Root/Views

Read `Assets/Code/Services/Root/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## Views/

`Views/Controls/` is **one foldout per panel, all open by default** — Settings > Controls shows the
common panel and every device at once, not a single device picked from a list.

New folder, `Assets/Code/Services/Root/Views/` — two screens shared by every `Services.*` scope,
moved here from `Services.Shared` (`SettingsView`) or introduced fresh (`ErrorView`):

- `Views/SettingsView.cs` — the shared full-screen Settings UI. **One instance for the session**,
  registered in `RootScope.ConfigureSharedUI` against `Root.uxml`'s own `settings-screen`, so the
  Settings the pause menu opens is the very same object the main menu opens; it used to be registered
  three times, once per screen scope. Its `UserSettings` field-binding logic
  (`Utils/SettingsValues.cs`) still lives in `Services.Shared`.
- `Views/ErrorView.cs` — crash/error overlay, shown via `ErrorReportService.OnError`; lets the player
  copy/save a report or open the reports folder. Registered the same way as `SettingsView`, in the
  panel's `overlay-host` so it draws above every screen.
- `Views/Keybindings/KeybindingsView.cs` — the Settings screen's Keybindings tab. Its rows are
  built in CODE from `ShortcutCatalog`, not laid out in `.uxml`, for the reason
  the shortcut catalog is the list's only source: the catalog decides how many there are, so a
  hand-written row per shortcut would be a second place to keep in step and would go stale the first
  time a shortcut is added. It derives from `View` rather than from `BaseControlsPanelView` even
  though the two want almost the same contract, and that is not cosmetic — the base hard-codes its
  settings to `GameData.Settings.Controls` and calls `ControlService.ResetSession()` inside every
  write, which a keybinding edit has no business doing.
- `Views/Controls/` — the Settings screen's Controls tab: `BaseControlsPanelView` plus
  `ControlsActiveView` (the live readout), `ControlsCommonView` (a foldout) and the
  `ControlsDeviceView` host adopting the four device foldouts
  (`ControlsKeyboardMouseView`/`ControlsTouchscreenView`/`ControlsGamepadView`/
  `ControlsDeviceGyroView`). **Each device foldout owns its shared fields** — Active, the platform
  note, the mode, the five knobs — through `BaseControlsDevicePanelView` and one
  `ControlsDeviceCommon.uxml` instanced per device, so the same element names repeat four times and
  are always queried from the panel's own root. The priority list, the unsupported banner and the
  single re-bound device block are gone (user-settings generation 2 removed the priority). The split
  is not cosmetic: the settings tree really is that many independent groups, and one 800-line view
  binding all of them made the per-device parts impossible to find and impossible to show
  conditionally without a switch per field. Two rules every panel follows, each because breaking it
  produces a SILENT bug — **`Write()` ignores edits made while pushing** (dropdowns have no
  `SetValueWithoutNotify` for their string value, so a push would otherwise write the pushed value
  back into the model as if the player had typed it), and **`MarkChanged()` resets the control
  session** (recency, the cursor and every driver's gesture state are derived from these settings, so
  a changed mode has to start from a clean slate). Panels never save: they raise `OnAnyChanged` and
  `SettingsView` debounces the one write, the same contract `SettingsValues` has. All of them are
  registered once in `RootScope`, like `SettingsView` itself.
