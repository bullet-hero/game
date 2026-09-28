# Settings UX plan

**Goal:** the Settings screen reads as simple without losing a single setting: advanced sections are
folded by default, a one-screen Quick Setup offers meaningful platform-aware presets, and a handful of
fields get a control shaped for what they are.

## Context

Testers report the settings as hard to use. Nothing may be removed. Decided with the author
(2026-09-28):

- Collapse: foldouts, state lives in the panel for the session only (never persisted).
- Quick Setup: ONE screen of segmented rows, applied live, reachable from the main menu and shown by
  itself once on a first launch (before the tutorial offer).
- Preset axes: Performance, Visual comfort, Controls, Language + master volume. **The platform
  default is always one of the offered presets and is what is preselected** on a fresh install, and a
  preset that means nothing on a platform is not offered there.
- Bespoke controls: segmented enums + framerate chips, a post-processing tile grid, a phone-layout
  picker for the touch anchors, a live stick-curve preview.

**No model change** (root Rule 11). Presets are code-side patches over existing fields; which preset
is active is DERIVED by comparing the live settings against each preset, so "Custom" is simply "none
matches". The first-launch signal is "settings.json did not exist at boot", held in `GameData` for
the session - the same shape as `GameData.TutorialOfferShown`.

## Files

Created:
- `Assets/Code/Services/Root/Utils/QuickSetupPresets.cs` - the axes, presets, Apply/Matches.
- `Assets/Code/Services/Root/Views/QuickSetupView.cs` - the screen.
- `Assets/UI Toolkit/UXML/Root/QuickSetupScreen.uxml`, `QuickSetupStyle.uss`.
- `Assets/Code/Services/Shared/Elements/SegmentedDropdown.cs` - a ToggleButtonGroup face over an
  existing DropdownField (the binding code stays untouched and keeps writing through the dropdown).
- `Assets/Code/Services/Shared/Elements/StickCurvePreview.cs` - Painter2D graph.
- `Assets/Code/Services/Shared/Elements/ScreenAnchorPicker.cs` - phone silhouette, 3x3 anchors.
- `Assets/Code/Services/Root/Tests/QuickSetupPresetsTests.cs`.

Modified:
- `SettingsScreen.uxml` / `SettingsStyle.uss` - foldout defaults, Interface/General foldouts, the
  post-processing tile grid.
- `SettingsView.cs` - section groups for Interface, segmented faces, refresh after every push.
- Controls panel `.uxml` + `ControlsTouchscreenView`, `BaseControlsDevicePanelView`,
  `ControlsGamepadView`, `ControlsDeviceView` - anchor picker, curve preview, active-device fold.
- `Root.uxml`, `RootScope.ConfigureSharedUI` - register `QuickSetupView`.
- `RootEntryPoint.LoadSettings`, `GameData` - `FirstLaunch`.
- `StartMenuScreen.uxml`, `StartMenuView.cs`, `MenuEntryPoint.cs` - the button and the first-launch show.
- `DocsPublic/game/{en,ru}.yaml` - new strings, then Import.
- `DocsPublic/{en,ru}` settings page; `Services/Root/Views/CLAUDE.md`.

## Steps

1. **Collapse.** Graphics: Framerate + Display open, the rest `value="false"`. Game Editor: Saving,
   Camera, Grid open. Interface: the four `.header` labels become `Foldout.settings-section`
   (Gameplay + Game Interface open, Statistics Overlay + Errors closed) inside
   `ScrollView#interface-sections`, with an `interface-collapse-all` button. General: the two
   resource rows move into a closed "Advanced" foldout. Controls: on every show, the foldout of the
   device steering right now (else the platform's first permitted device) opens, the others and
   Common close.
2. **Quick Setup model** in `Services.Root` (it needs `GameSavesFlow.ApplyPlatformGraphics`).
   Performance: Economy / Recommended / Max, per platform; Recommended = a fresh graphics group +
   `ApplyPlatformGraphics`. Comfort: Full (defaults) / Soft (chroma, lens, grain, motion blur,
   analog + digital glitch off) / Minimal (post-processing and shatter off). Controls: per platform,
   the primary device's mode (desktop: mouse follow / mouse drag / keys; mobile: drag / finger /
   joystick / tilt, tilt only with a sensor). Each preset touches ONLY its own axis' fields.
3. **Quick Setup view**: rows of `ToggleButtonGroup.btngroup1`, language dropdown, master volume
   slider, handedness row on touch platforms, "All settings" + "Done". Writes go through the model,
   then one debounced save, exactly like `SettingsView`.
4. **Entry points**: `quick-setup` button before `settings` in the start menu; first launch shows it,
   waits for it to close, then the tutorial offer.
5. **Bespoke controls** as listed above; each keeps the old field as the one writer.
6. **Strings + docs**, Import, rebind UXML ids.

## Verification

- EditMode `Services.Root.Tests`: every preset Applies then Matches; Recommended matches fresh
  defaults on Desktop and Mobile; applying one axis never changes another axis' match.
- `Services.Shared.Tests` localization suite (coverage, table, parity) stays green.
- Play mode in the Editor: menu -> Quick Setup, each row, Settings reflects it; screenshots of the
  menu, Quick Setup and every Settings tab.

## Out of scope

Persisting foldout state; any new setting; a Text/font section (none exists in Graphics); console/XR
presets.

## Outcome (2026-09-28)

Executed as planned. Deviations and findings:

- The collapse policy had been reversed once before (`SettingsDependencyTests` asserted every section
  open). The author's new request flipped it back to a SPLIT, not to all-folded; the test now pins the
  exact open sections per tab. Interface's `Alignment` sub-header was removed so the tab passes the
  "no flat headers on a sectioned tab" rule - the rows under it are labelled `Alignment X/Y` anyway.
- Found and fixed on the way: every dropdown row on the settings screen had lost its `?` -
  `.dropdown2` is `width: 100%` and did not shrink, so the hint was laid out past the row's end.
- The tile grid needed `min-width` on the toggle input: two-line Russian captions squeezed the checkbox
  to 5px.
- In-editor screenshots over D3D12 intermittently come back upside down regardless of settings (seen
  on a fresh start with untouched settings) - a capture artefact, not the game.
- Verified by hand in Play mode (landscape, desktop): menu button, Quick Setup rows and Custom state,
  "All settings", `ShowAndWaitAsync` completion, segments, chips, tiles, pads, curve, the touch picker
  with left-handed mirroring. NOT verified in the Editor: the first-launch auto-show (needs a missing
  `settings.json`), portrait layout, a real phone.
- Tests: `Services.Root.Tests` + `Services.Shared.Tests` + `Core.Tests`, 2062/2062.
