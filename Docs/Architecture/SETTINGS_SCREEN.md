# The Settings screen

Split out of `Assets/Code/Services/Root/Views/AGENTS.md` and `Assets/Code/Services/Root/Utils/AGENTS.md`,
which keep the summary and link here.

The shared full-screen Settings UI and what hangs off it - the Controls and Keybindings tabs, Quick
Setup and the page fold buttons - all in `Services.Root`. The field-binding plumbing it drives
(`SettingsValues`, `SettingsEnumOrders`) and the "second faces" controls are `Services.Shared`'s:
`Docs/Architecture/SHARED_UI.md`. What a setting does once written: `Docs/Architecture/ENGINE_SETTINGS.md`.

## `SettingsView`

`Views/SettingsView.cs` is the shared full-screen Settings UI, moved to `Services.Root` from
`Services.Shared`. **One instance for the session**, registered in `RootScope.ConfigureSharedUI`
against `Root.uxml`'s own `settings-screen`, so the Settings the pause menu opens is the very same
object the main menu opens; it was once registered three times, once per screen scope. Its
`UserSettings` field-binding logic (`Utils/SettingsValues.cs`) still lives in `Services.Shared`.

**The settings screen folds what tunes the engine and opens what a player touches** (Graphics:
Framerate, Display; Interface: Gameplay, Game Interface; Game Editor: Saving, Camera, Grid; General's
two resource rows under Advanced). Authored in the `.uxml` `value`s, pinned by `Services.Shared.Tests`'
`SettingsDependencyTests`, recorded by `FoldoutCollapseGroup` on `Register` so the collapse button
reads the page right. It flipped twice - see that test's comment before flipping it again.

**Second faces over existing fields** - segments over short dropdowns (`SegmentedDropdown`), chips
under the frame-rate caps (`ValueChips`), a pad for the stats anchor and the finger offset (`XYPad`),
the touch layout picker (`ScreenAnchorPicker`, which hides the two anchor dropdowns it replaces on
screen) and the stick curve (`StickCurvePreview`). None writes the model: each writes its field, whose
own binder stays the one writer, and each is refreshed after every push because a silent push is the
one change it cannot hear.

### `FoldoutCollapseGroup` (`Utils/`)

One settings PAGE's `fold every section / unfold everything` button. State is a DEFAULT plus the
sections that disagree with it, exactly as GameEditor's `HierarchyExpansion` holds the frame
hierarchy's answer, and for the same reason: a press is one write plus a Clear, and `checked` reports
the default rather than polling the page. Two instances live in `SettingsView`, one per page that
authors sections (Graphics, Game Editor) - the state is per page because the button is. Two things
are not optional: the sections come from that page's own named `ScrollView` (a Query from the root
would hand each button both pages, since `ui:Tab` carries no name), and an incoming
`ChangeEvent<bool>` is filtered by `target`, since every `toggle1` row inside a section raises one
that bubbles straight through its foldout. Session-only, written to no setting.

## The Controls tab (`Views/Controls/`)

`BaseControlsPanelView` plus `ControlsActiveView` (the live readout), `ControlsCommonView` (a foldout)
and the `ControlsDeviceView` host adopting the four device foldouts (`ControlsKeyboardMouseView`/
`ControlsTouchscreenView`/`ControlsGamepadView`/`ControlsDeviceGyroView`).

- **One foldout per panel**, and on every show only the device steering right now is open
  (`ControlsDeviceView.ExpandOnly`, else the platform's first active device) - every device is still
  listed and one click away, not a single device picked from a list.
- **Each device foldout owns its shared fields** - Active, the platform note, the mode, the five knobs
  - through `BaseControlsDevicePanelView` and one `ControlsDeviceCommon.uxml` instanced per device, so
  the same element names repeat four times and are always queried from the panel's own root. The
  priority list, the unsupported banner and the single re-bound device block are gone (user-settings
  generation 2 removed the priority).
- **The split is not cosmetic**: the settings tree really is that many independent groups, and one
  800-line view binding all of them made the per-device parts impossible to find and impossible to
  show conditionally without a switch per field.
- **Two rules every panel follows, each because breaking it produces a SILENT bug**:
  **`Write()` ignores edits made while pushing** (dropdowns have no `SetValueWithoutNotify` for their
  string value, so a push would otherwise write the pushed value back into the model as if the player
  had typed it), and **`MarkChanged()` resets the control session** (recency, the cursor and every
  driver's gesture state are derived from these settings, so a changed mode has to start from a
  clean slate).
- **Panels never save**: they raise `OnAnyChanged` and `SettingsView` debounces the one write, the
  same contract `SettingsValues` has. All of them are registered once in `RootScope`, like
  `SettingsView` itself.

## The Keybindings tab

`Views/Keybindings/KeybindingsView.cs`. Its rows are built in CODE from `ShortcutCatalog`, not laid
out in `.uxml`, because the catalog is the list's only source: the catalog decides how many there
are, so a hand-written row per shortcut would be a second place to keep in step and would go stale
the first time a shortcut is added. It derives from `View` rather than from `BaseControlsPanelView`
even though the two want almost the same contract, and that is not cosmetic - the base hard-codes its
settings to `GameData.Settings.Controls` and calls `ControlService.ResetSession()` inside every
write, which a keybinding edit has no business doing. The rest: `Docs/Architecture/KEYBINDINGS.md`.

## Quick Setup

**`QuickSetupView`** is a questionnaire, one category per page (Language and sound, Graphics,
Controls; the steps above are tabs, Next only suggests), opened from Settings > General and once on a
first launch (`GameData.FirstLaunch`: there was no `settings.json` at boot).

- **A card over whatever opened it** (`ManagedMode.View`), registered beside `SettingsView`, which
  re-pushes itself on `Closed`.
- **It owns no setting**: every preset answer is a `Utils/QuickSetupPresets` patch over existing
  fields, and which card is lit is derived by comparison on every push - no stored choice, so no
  generation bump. The cards are `Button`s with EMPTY text and child labels (the Button trap).
- **Controls asks nothing**: it points at the tutorial, a scope swap offered only from the menu or the
  sandbox (`ScopeManager.ActiveKey`) and asked for through `GameData.TutorialRequested`.
- **Saves exactly like `SettingsView`** (one debounced write, then `GameData.SettingsChanged`).
  `ShowAndWaitAsync` is for the first-launch caller, which offers the tutorial only after it closes -
  and not at all when the Controls page already opened it.
- **Only its buttons close it** (the cross, Done), and the same holds for `Services.Shared`'s
  `TutorialOfferView`: neither subscribes `SubscribeBackdropClose`, and each claims Back with a no-op
  `SubscribeCancelWindow` so the press is swallowed instead of reaching the screen underneath. An
  accidental close skipped the questionnaire, and an accidental No on the offer is stored for good.

### `QuickSetupPresets` (`Utils/`)

The Quick Setup preset questions (Performance, Comfort) as patches over existing `UserSettings`
fields, per platform. Performance owns the costly master switches (effects, post-processing -
`Minimum` turns both off), Comfort the twelve effects one by one and the avatar's shatter, so the two
write disjoint fields; the platform default is always one preset (built from the same seed a fresh
install writes, never restated as numbers), and a fixed number is compared only while its target is
Fixed. `Services.Root.Tests`' `QuickSetupPresetsTests` pins all three properties. Lives in
`Services.Root` rather than in `Services.Shared` because the default it must match comes from
`GameSavesFlow.ApplyPlatformGraphics`.
