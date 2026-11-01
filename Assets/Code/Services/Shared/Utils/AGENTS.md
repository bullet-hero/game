# AGENTS.md - `Assets/Code/Services/Shared/Utils`

Read `Assets/Code/Services/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

Static helpers and pure math shared by more than one screen, most of them moved down from
`Services.GameEditor` when a second caller appeared below it. What each one is for is
`Docs/Architecture/SHARED_UI.md` ("Settings plumbing", "Other `Utils/` helpers").

## Invariants

- **`SettingsValues` is flat, one-field-per-line boilerplate BY DESIGN** - a new `UserSettings` field
  gets its own triad (field + `Q<T>` + `_Changed` + `Register()`/`Push()`/`Pull()` lines); never
  collapse it into reflection or a dictionary loop.
- **`ScopeExtensions.RegisterView`/`RegisterViewUnmanaged` THROW on a missing UXML element**, on
  purpose - a readable startup failure instead of a null-ref later.
- **`UIFocusUtils.IsEditingText(root)` is what every polled shortcut handler guards on**; it asks
  whether focus is somewhere ELSE.
- **`AnchoredPopupLayoutMath` FLIPS at an edge, never slides** (`Tests/AnchoredPopupLayoutMathTests`).
- **`MaskBits.Format` prints one digit per DECLARED single bit**, not per bit of the underlying type
  (`Tests/MaskBitsTests`); it is the testable half of `Elements/EnumMaskEditor`.
- **`ApplicationUtils.QuitAsync()` is the shared "exit game" path** - it carries the Android swapchain
  delay; never duplicate the delay at a call site.
- **`PanelSwipeMathTests` stays in `Services.GameEditor.Tests`** - it pins the editor's own
  `EditorSettings.asset`.

## Docs

- `Docs/Architecture/SHARED_UI.md` - settings plumbing and its traps, popup placement, mask bits,
  every other helper here.
- `Docs/Editor/PANELS.md` - the panel swipe.
- `Docs/Architecture/COMPOSITION.md` - managed vs. unmanaged view registration.
