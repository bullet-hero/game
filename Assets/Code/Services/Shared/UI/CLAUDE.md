# CLAUDE.md - `Assets/Code/Services/Shared/UI`

Read `Assets/Code/Services/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.

Screen-agnostic UI plumbing: wrappers built by the view that owns them (`new`, never DI), and faces
over fields that are already bound. What each type is for, and the traps behind it, is
`Docs/Architecture/SHARED_UI.md`.

## Invariants

- **`SafeAreaInsets` is the one place the Y axis is flipped** and resolves in FRACTIONS (the panel's
  `ScaleWithScreenSize` is never reimplemented); `MinInset` is a floor taken by max, never added; the
  insets are always written to a MARGIN, never a padding (`Docs/Architecture/UI_LAYOUT.md`).
- **There is ONE context menu** (`ContextMenuItem`/`ContextMenuAnchor` + `ViewsUnmanaged/ContextMenuView`)
  and it lives in `Root.uxml`'s `overlay-host`; never build a second. `ContextMenuItem.Destructive` is
  a ROLE written per opening, because a pooled button outlives its row. `EditorCommand` rows stay in
  `Services.GameEditor`'s `EditorContextMenuItems`.
- **`BusyButtonView` is only an affordance** - the guard is `BusyGateService`; the spinner is created
  here, styled by `Style.uss`' `.busy-spinner`.
- **`SegmentedDropdown` and `ValueChips` are faces, not controls**: a press writes the bound field's
  INDEX/value so its own `ChangeEvent` reaches the binder; neither hears a silent push, so the owner
  calls `Refresh` after every push. `SegmentedDropdown` stops PointerDown and NavigationSubmit at the
  group, or the field's menu opens.
- **`AlignmentPresetGridWrapper` emits the pick and owns no value**; a near-twin of the editor's
  `AlignmentPresetsView`, deliberately not a reuse (both read `BH.Shared.alignment`).
- **`ButtonMaskGroupWrapper` is a mask** (`BitMask64`) - only flipped buttons get `Enable()`/`Disable()`.

## Docs

- `Docs/Architecture/SHARED_UI.md` - every widget here: busy button, small wrappers, context menu,
  faces over bound fields, tab arrows, gestures, modals.
- `Docs/Architecture/UI_LAYOUT.md` - safe area and corners.
- `Docs/Architecture/UI_NAVIGATION.md` - directional focus.
