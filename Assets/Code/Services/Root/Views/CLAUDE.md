# CLAUDE.md - `Assets/Code/Services/Root/Views`

Read `Assets/Code/Services/Root/CLAUDE.md` first - it carries the mental model, the folder index and
the layer-wide invariants. This file is folder-local.

The two screens shared by every `Services.*` scope - `SettingsView` and `ErrorView` - plus the
Settings tabs. Each is ONE instance for the session, registered in `RootScope.ConfigureSharedUI`.

## Invariants and traps

- **Which sections start folded is authored in the `.uxml` `value`s** and pinned by
  `SettingsDependencyTests` - it flipped twice; read that test's comment before flipping it again.
- **A second face never writes the model** (`SegmentedDropdown`, `ValueChips`, `XYPad`,
  `ScreenAnchorPicker`, `StickCurvePreview`): it writes its field, and is refreshed after every push.
- **Controls panels: `Write()` ignores edits made while pushing, and `MarkChanged()` resets the control
  session** - breaking either is a SILENT bug. Panels never save; `SettingsView` debounces the one
  write. Each device foldout's shared fields come from one `ControlsDeviceCommon.uxml`, so always
  query from the panel's own root.
- **`KeybindingsView` builds its rows from `ShortcutCatalog`** and derives from `View`, NOT
  `BaseControlsPanelView` (which writes `GameData.Settings.Controls` and calls
  `ControlService.ResetSession()`).
- **`QuickSetupView` owns no setting** - presets are `QuickSetupPresets` patches and the lit card is
  derived, so no generation bump. Only its buttons close it (no `SubscribeBackdropClose`, a no-op
  `SubscribeCancelWindow`), like `TutorialOfferView`. Its cards are `Button`s with EMPTY text.
- **`ErrorView` ignores a report whose panel is gone** (teardown). `Docs/Architecture/APP_QUIT.md`.

## Docs

| Question | File |
|---|---|
| The Settings screen, Controls and Keybindings tabs, Quick Setup | `Docs/Architecture/SETTINGS_SCREEN.md` |
| The field-binding plumbing (`SettingsValues`) and the second-face controls | `Docs/Architecture/SHARED_UI.md` |
| The error window and what feeds it | `Docs/Architecture/ERROR_REPORTING.md` |
| Shortcuts, rebinding and capture | `Docs/Architecture/KEYBINDINGS.md` |
