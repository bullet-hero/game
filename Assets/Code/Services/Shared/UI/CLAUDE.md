# CLAUDE.md - Assets/Code/Services/Shared/UI

Read `Assets/Code/Services/Shared/CLAUDE.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


- **`UI/SafeAreaInsets.cs`** - the device-cutout math: converts `Screen.safeArea` into panel-space
  insets for a root of a given layout size, plus a `Normalize` that returns it as a fraction of the
  screen. Pure math, no state, no Unity object - which is why it sits here rather than beside
  `Services.Root`'s `SafeAreaService`, the only current caller: the camera framing and HUD work that
  will want the same numbers lives in other `Services.*` assemblies. It resolves in FRACTIONS on
  purpose, so the panel's `ScaleWithScreenSize` mode never has to be reimplemented, and it is the one
  place the Y axis is flipped (`Screen` is bottom-up, every UI Toolkit inset is top-down). It also
  owns `MinInset` (12 panel points), the floor every edge takes when the device reports no cutout -
  a `Mathf.Max` against the resolved cutout, never a term added to it, which is the whole of the PC
  story. What the insets are then written to is always a MARGIN, never a padding - see
  `Docs/Architecture/UI_LAYOUT.md`.

- **`UI/ContextMenuItem.cs` + `UI/ContextMenuAnchor.cs` and `ViewsUnmanaged/ContextMenuView.cs`** -
  the game's ONE context menu, moved down from `Services.GameEditor` when the level browser needed
  one. Its element lives in `Root.uxml`'s `overlay-host`, which is the only place above every screen
  AND above the modals a screen draws over itself - the editor's copy was declared in
  `EditorScreen.uxml` and therefore rendered UNDER `EditorSettingsScreen.uxml`, where its own
  browser lives. `ContextMenuItem.Destructive` is a ROLE, not a colour: the view writes
  `btn1`/`btn-dangerous1` per opening, because a pooled button outlives the row that set it.
  Building a row out of an `EditorCommand` stayed behind as `Services.GameEditor`'s
  `EditorContextMenuItems` - the registry cannot follow the item type down here.

- **`UI/ToggleImageButtonWrapper.cs`** - wraps a `Button` + two `Texture2D`s (enabled/disabled) into a
  boolean toggle: `Value` is a `ReactiveProperty<bool>`, clicking flips it, `SetValue` swaps
  `backgroundImage` and the `:checked` pseudo-state. Used standalone (`new`, not DI) wherever a screen
  needs one image-swap toggle button (e.g. `EditorView`'s play/pause button) - not registered in any
  scope.

- **`UI/ButtonMaskGroupWrapper.cs`** - the multi-button "which of these N buttons are currently
  active" state holder, backed by `BH.Shared.Collections.BitMask64` (so it can track well beyond the
  8-ish buttons a naive bool array would comfortably manage). `Add(...)` has three overloads: bind to
  a `View`'s `Show`/`Hide`, bind to a same-named sibling `VisualElement` by name, or bind with no
  auto-behavior (caller supplies `onEnable`/`onDisable`). Diffs old vs. new mask via
  `BitMask64.GetEnableMask`/`GetDisableMask` on every click so only the buttons whose state actually
  flipped get their `Enable()`/`Disable()` called - currently only consumed by `Services.GameEditor`
  (`EditorSettingsView`/`LevelSettingsView`'s tab groups) but
  lives here as screen-agnostic UI plumbing, same reasoning as `UIUtils`.

- **`UI/BusyButtonView.cs`** - the visible half of that single slot: disables a button and lays a
  turning spinner over it. It is only ever an affordance; nothing may rely on it to keep two saves
  from overlapping. The spinner element is created here rather than authored into nine `.uxml`s
  across four screens; the look is `Style.uss`' `.busy-spinner`.

- **`UI/AlignmentPresetGridWrapper.cs`** - a 3x3 alignment picker built out of nine already-
  authored buttons found by a shared name prefix. A near-twin of `Services.GameEditor`'s
  `AlignmentPresetsView` and deliberately not a reuse of it (that assembly is not referenceable from
  here, and its four shape-centroid presets mean nothing outside level content); what the two share
  is the convention - both take their nine points from `BH.Shared.alignment`. It **emits** the
  picked point and owns no value, which is what lets one grid drive a model field, a pair of numeric
  fields, or both.

- **`UI/SegmentedDropdown.cs` + `UI/ValueChips.cs`** - faces over a field that is already bound.
  `SegmentedDropdown` hides a short `DropdownField`'s popup input and draws its choices as a
  `ToggleButtonGroup` (`.btngroup1`) in that slot; a press sets the dropdown's INDEX, so its own
  ChangeEvent reaches whichever binder owns it (`SettingsValues`, `LocalizedEnumDropdown`, a Controls
  panel). It stops PointerDown and NavigationSubmit at the group - both would otherwise bubble into the
  field and open its menu. `ValueChips` does the same for an `IntegerField` (one press per common
  number) and copies the field's enabled state on `Refresh`. Neither hears a silent push, so the owner
  calls `Refresh` after every push.

Traps and measurements behind these widgets (busy button, context menu, segmented faces, tab arrows, gestures, modals): `Docs/Architecture/SHARED_UI.md`; directional focus: `Docs/Architecture/UI_NAVIGATION.md`.
