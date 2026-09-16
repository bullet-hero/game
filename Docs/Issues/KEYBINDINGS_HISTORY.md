# Keybindings — moving every shortcut into user settings

> **Status:** built and shipped, 2026-08-23, with six deviations named in section 0.

## 0. Status — implemented 2026-08-23, with six deviations

Everything below shipped: the SDK group and its grammar, the catalog and resolver, the rewritten
`KeybindingsService`, the migrated call sites, the resolved command labels, the settings tab, and the
trimmed `.inputactions`. Six things differ from the design further down, each deliberate:

1. **No `KeyToken` enum in the SDK.** The design gave the SDK a full key enum; `KeyBindingMask`'s own
   header argues against exactly that, and it is right. The SDK validates the binding string's SHAPE
   (`ShortcutSyntax` + `RuleShortcutBindings`); the key TABLE is generated from the engine's own
   enums in `Services.Shared` (`ShortcutKeyNames`, and `ShortcutKeyCodes` for UI Toolkit's legacy
   `KeyCode`). Nothing is hand-maintained against Unity.
2. **`ShortcutModifiers` lives in the SDK, not `ModifierMask` in `Services.Shared`.** The grammar
   needs a modifier type to parse into, so one enum serves both halves instead of two.
3. **The catalog lives in `Services.Shared`, not `Core`.** `Core` does not reference
   `Unity.InputSystem`, and the catalog resolves to `Key`. `Core` is also unnecessary here:
   `InputPlatformRules` sits there because the first `settings.json` is built from it before any
   asset loads, and an absent keybindings group simply resolves to the defaults.
4. **`ScreenPanel` is not injected; `panel.Root` is passed as a ctor parameter** from each scope.
   `ScreenPanel` lives in `Services.Root`, which `Services.Shared` cannot reference — and the panel
   root is already available at `ConfigureChild` time, so `ControlService`'s `SetUiRoot` seam was not
   needed.
5. **P4 and P5 merged.** Keeping every old `Subscribe*` as a shim would have doubled the work for
   ~15 call sites the same pass had to touch anyway; the tree compiles at the end of the pass either
   way.
6. **`editor.save` (`Ctrl+S`) was added**, on the author's call — Save had a toolbar button and a
   palette entry but no binding at all.

Also worth recording: `EditorShortcut` gained `Undo`/`Redo`/`Save` (it is the focus-policy enum, not
a binding id, and it stays), and `SettingsView`'s `_navigation`/`_content` fields were deleted — they
queried element names `SettingsScreen.uxml` does not contain and were read by nothing.

Manual verification is the checklist in the session plan; the suite is 3540 EditMode tests with two
failures that predate this work (`RuleCoverageTests.TestEveryRuleNameKeyMatchesTypeName`, from an
unrelated in-flight `rule_value_*` rename, and `ControlInputTests.ResponseCurve_KeepsDirectionAndEndpoints`).


## 1. What exists today

Three unrelated mechanisms currently decide what a key does, and none of them is a setting.

### 1.1 InputSystem actions (`Assets/Settings/InputSystem_Actions.inputactions`)

Resolved once in `Services.Shared/KeybindingsService.cs` through `InputSystem.actions.FindAction(...)`
in field initializers, exposed as `Subscribe*` methods. Player map:

| Action | Keyboard binding | Consumers |
|---|---|---|
| `Move` | WASD + arrows (Dpad composite), gamepad/joystick/XR sticks | `EditorAvatarService.DriveAvatarGated` (arrows), UITK nav |
| `Look` | `<Pointer>/delta`, right stick | `KeybindingsService.LookDirection` |
| `Action` | `<Mouse>/leftButton`, Enter, gamepad West, touch tap | — (no live subscriber) |
| `Interact` | `E`, gamepad North | `BaseAvatarService` |
| `Space` | `Space` | `EditorView` play/pause |
| `Previous` / `Next` | `1` / `2`, dpad left/right | — (no live subscriber) |
| `Shift` | `leftShift`, leftStickPress | `BaseTimelineView` wheel modifier |
| `Control` | `ctrl`, leftTrigger | `MultiSelectModeService.ModifierHeld`, `BaseTimelineView` wheel |
| `Delete` | `delete` | `DeleteSelectionService` |
| `Copy`/`Paste`/`Duplicate` | `Ctrl+C`/`Ctrl+V`/`Ctrl+D` (OneModifier composites) | `ClipboardService` |
| `Search` | `Ctrl+F` (OneModifier) | `EditorView` |
| `SearchCommands` | `Ctrl+Shift+P` (TwoModifiers) | `EditorView` |
| `BeatTap` | `T` | `BeatTapService` |

UI map: `Navigate`/`Submit`/`Cancel`/`Point`/`Click`/`RightClick`/`MiddleClick`/`ScrollWheel` (owned by
`InputSystemUIInputModule`), plus ten bare digit actions `1`..`0` of which `1`..`7` are consumed by
`GizmosModeKeybindingService`. `Cancel` (`*/{Cancel}`, i.e. Esc) has thirteen subscribers — every
modal's close: `GamePauseView`, `GameView`, `EditorSettingsView`, `LevelSettingsView`, `ClipboardView`,
`ExitGameView`, `LevelAuthorsView`, `LevelLicensesView`, `LevelsView`, `StartMenuView`, `ErrorView`,
`SettingsView`, `HintWindowView`, plus `MultiSelectModeService`.

### 1.2 Hardcoded `KeyDownEvent` handlers (not in the asset, not rebindable)

- `Timelines/BaseTimelineView.cs:815` — Up/Down/Left/Right, timeline navigation.
- `ViewsUnmanaged/FrameHierarchyView.cs:425` — Up/Down/Left/Right, row navigation + expand/collapse.
- `ViewsUnmanaged/Raw/RawView.cs:353` — Up/Down/Left/Right.
- `ViewsUnmanaged/SearchPaletteView.cs:218` — Escape / Return / KeypadEnter / Up / Down.

### 1.3 Gameplay bindings that ARE already settings

`UserSettings.Controls` (SDK) holds `KeyboardMouse.DashKeys` (`KeyBindingMask`), `HoldButton`
(`MouseButton`), the gamepad `GamepadButtonMask`es and the gyro sources; `Services.Shared/Controls/
ControlBindings.cs` reads those masks against live devices. This is a **second, parallel binding
system** that already does what this plan asks for — but only for the avatar, and only over a curated
14-key enum (`KeyBindingMask`) that cannot express a letter, a digit or a modifier combination.

### 1.4 Pointer roles

`Services.GameEditor/Utils/EditorInputRoles.cs` fixes `LeftButton`/`RightButton`/`MiddleButton` and
`AvatarSteeringButton = MouseButton.Right` as consts, and decides hold-to-open-context-menu on touch.
Binding-shaped, but a deliberate table rather than a preference — **out of scope** here, noted so the
next reader does not look for it in the settings file.

## 2. Problems this plan fixes

1. **No rebinding at all** for anything in 1.1 / 1.2, on any platform.
2. **Two sources of truth**: an `.inputactions` asset and `UserSettings.Controls` masks.
3. **Labels are literals**: `EditorView.RegisterCommands` advertises `"Ctrl+Z"`, `"Ctrl+Y"`, `"Ctrl+C"`,
   `"Ctrl+V"`, `"Ctrl+D"`, `"Ctrl+F"`, `"Ctrl+Shift+P"`, `"Space"`, `"Del"`;
   `FrameHierarchyView.cs:251` advertises `"Del"`. Every one drifts the moment a key is rebound.
4. **`Ctrl+Z` / `Ctrl+Y` are advertised but not bound.** No `Undo`/`Redo` action exists in the asset —
   undo is reachable only from the toolbar and the command palette.
5. **`EditorInputRoles.EditorClaimedKeys` is a const** (`KeyBindingMask.Space`). Rebinding play/pause
   would leave the editor claiming a key it no longer uses, and not claiming the one it does.
6. **Composites cannot be produced by a binding override.** `InputActionRebindingExtensions
   .ApplyBindingOverride` changes a binding's *path*; it cannot turn a single binding into a
   `OneModifier`/`TwoModifiers` composite. So "let the player put a modifier on Beat Tap" is
   **impossible** while editor shortcuts are routed through the `.inputactions` asset. This is the
   fact that decides the architecture below.

## 3. Storage options

The ask is "store as a string"; four shapes were considered.

### Option A — Unity's own override blob

`InputActionAsset.SaveBindingOverridesAsJson()` → one opaque string; `LoadBindingOverridesFromJson`
on startup. `PerformInteractiveRebinding` captures for free.

- **+** near-zero code; every device kind, every control path, handled by the engine.
- **−** opaque in `settings.json` (not diffable, not hand-editable, not validatable by SDK rules);
  the SDK would carry an engine-shaped blob, against Rule 4's engine-agnostic framing; covers
  neither §1.2 nor §1.4; and **cannot express problem 6** — the composite limit is Unity's, not ours.

### Option B — sparse dictionary `ShortcutId → binding string` (**recommended**)

```json
"keys": {
  "editor.duplicate": "ctrl+shift+d",
  "editor.beat_tap": "b",
  "timeline.nav.left": ""
}
```

Only entries differing from the catalog default are written; an empty string means "unbound".

- **+** readable, diffable, mergeable, small; one entry per logical action; SDK-validatable with the
  existing `Rule*` attributes; engine-agnostic (parsed to a `KeyToken` + modifier mask, mapped to the
  engine only at the edge, exactly like `ControlBindings` does for `KeyBindingMask`); covers §1.1 and
  §1.2 through one table; no composite limit, because we do the matching ourselves.
- **−** we own the grammar, the parser, the formatter and the conflict finder.

### Option C — one property per shortcut on a `KeybindingsSettings` class

Matches the existing `SettingGroups` shape exactly (a `[JsonProperty]` per field, `Copy`/`Pull`/
`Equals`).

- **+** no dictionary; every key is in `Names.cs`; rules attach per-property.
- **−** 35+ properties today and one more per new shortcut forever; every shortcut becomes an SDK
  model edit; cannot express a second binding without doubling the property count.

### Option D — extend `KeyBindingMask`

Rejected: it is a `ushort` of 14 curated keys, deliberately not a full key enum ("a full key enum
would be a second source of truth against the engine's own"). Editor shortcuts need letters, digits,
function keys and modifier combinations. Dead end.

### Decision

**Option B**, plus the structural consequence of problem 6: **editor/UI shortcuts stop going through
the `.inputactions` asset.** A `ShortcutService` matches `Keyboard.current` against the resolved table
itself — the same shape `ControlBindings` already has for gameplay. The asset keeps only what is
genuinely device-shaped and consumed by `InputSystemUIInputModule`: `Move`, `Look`, `Point`, `Click`,
`RightClick`, `MiddleClick`, `ScrollWheel`, `Navigate`, `Submit`, `Cancel`. Everything else
(`Space`, `Delete`, `Copy`, `Paste`, `Duplicate`, `Search`, `SearchCommands`, `BeatTap`, `Shift`,
`Control`, the ten digits, `Previous`, `Next`, `Action`, `Interact`) is deleted from the asset.

### Binding grammar

Lowercase, `+`-separated, modifiers first in the fixed order `ctrl`, `shift`, `alt`; the key last.
`|` separates alternates for one action (`"w|up"`). Empty string = unbound.

```
ctrl+shift+p    t    delete    escape    up    f5    numpad_enter    mouse.middle
```

Normalized on parse, so `"Shift+Ctrl+P"` round-trips as `"ctrl+shift+p"` and equality is string
equality. `ShortcutBinding.TryParse`/`ToString` is the only place the grammar exists.

## 4. Plan

### Phase 0 — SDK: the group and the primitive

`Assets/Plugins/BulletHeroSDK`:

- `Models/Primitives/ShortcutBinding.cs` — readonly struct: `KeyToken Key`, `ModifierMask Modifiers`.
  `TryParse`/`ToString`/`Equals`/`GetHashCode`. No `UnityEngine` reference.
- `Models/Enums/Controls/KeyToken.cs` — the full key set (letters, digits, F1..F12, navigation,
  numpad, punctuation, modifiers as keys in their own right). A byte enum, values pinned by name so a
  reorder never re-numbers a saved binding.
- `Models/Enums/Controls/ModifierMask.cs` — `[Flags] byte`: `Ctrl`, `Shift`, `Alt`.
- `Models/SettingGroups/KeybindingsSettings.cs` — `Dictionary<string, string> Overrides`, plus
  `IModel`/`IMoveable` (`Reset`/`Copy`/`Pull`/`Equals`) like every other group.
- `Models/Names.cs` — `Keybindings = "keys"`.
- `Models/UserSettings.cs` — a seventh property. **Additive, no `[ModelGeneration]` bump**, on the same
  argument `InterfaceSettings` already records: a file written before the group existed has no `keys`
  key and Newtonsoft leaves the constructor default in place.
- `Rules/KeybindingsRules.cs` + a `RuleShortcutBinding` attribute — every value parses, every id is
  known to the catalog, no more than `MaxBindingsPerAction` alternates.
- Tests in `BulletHeroSDK.Tests`: parse/format round trip over every `KeyToken`, normalization,
  rejection of garbage, `Copy`/`Pull`/`Equals`/`Reset`, a `UserSettings` round trip with and without
  the `keys` key present.

### Phase 1 — Core: catalog, defaults, conflicts

`Assets/Code/Core/Models/Controls/`:

- `ShortcutId.cs` — `const string` ids, namespaced by context:
  `ui.cancel`, `ui.submit`,
  `editor.play_pause`, `editor.undo`, `editor.redo`, `editor.save`, `editor.copy`, `editor.paste`,
  `editor.duplicate`, `editor.delete`, `editor.search_content`, `editor.search_commands`,
  `editor.beat_tap`, `editor.multi_select`, `editor.gizmo.none` … `editor.gizmo.pivot`,
  `timeline.nav.up|down|left|right`, `timeline.zoom_modifier`, `timeline.hscroll_modifier`,
  `hierarchy.nav.up|down|left|right`.
- `ShortcutContext.cs` — `Global`, `Menu`, `Game`, `Editor`, `Timeline`, `Hierarchy`, `Modal`.
  Conflicts are resolved **per context**: the same key legitimately means two things on two screens.
- `ShortcutCatalog.cs` — id → default binding(s), context, category, localization key. Pure static
  table, no ScriptableObject, for the reason `InputPlatformRules` states in its own header (must exist
  before any asset loads).
- `ShortcutResolver.cs` — `(KeybindingsSettings, ShortcutCatalog) → resolved table`. Pure.
- `ShortcutConflictFinder.cs` — pure; given a resolved table, returns the clashes within a context.
- Tests in `Core.Tests`: every catalog default parses; no default conflicts inside any context; an
  override replaces exactly one entry; an unknown id in the file is ignored rather than throwing.

### Phase 2 — Services.Shared: the runtime

- `Controls/ShortcutKeyMap.cs` — the single `KeyToken → Keyboard.current[Key.X]` table, the engine
  edge, mirroring what `ControlBindings` is for `KeyBindingMask`.
- `ShortcutService.cs` — holds the resolved table, rebuilds it on a settings change (UniRx
  subscription, not per frame), ticks once per frame reading `Keyboard.current`:
  - `IObservable<ShortcutId>` per id (`Subscribe(ShortcutId)`), edge-triggered.
  - `bool IsHeld(ShortcutId)` for the two modifier-polling call sites.
  - `bool Matches(KeyDownEvent evt, string shortcutId)` for the UITK handlers of §1.2, so a
    focus-scoped key still reads its binding from settings.
  - Context gating: a screen pushes/pops its `ShortcutContext` the way `ControlService.ClaimKeys`
    already works.
- `KeybindingsService.cs` shrinks to the device-shaped remainder (`Move`, `Look`, `Interact`,
  `Action`) or is folded into `ControlService` outright.

### Phase 3 — call-site migration

`ClipboardService`, `DeleteSelectionService`, `GizmosModeKeybindingService`, `BeatTapService`,
`EditorView` (Space / Search / SearchCommands), `MultiSelectModeService`, `BaseTimelineView`
(ctrl+shift wheel), and the thirteen `SubscribeCancel` views move to `ShortcutService`. The
`EditorInputRoles.ResolveShortcut(shortcut, isEditingText)` guard stays exactly as it is — it is
about focus, not about bindings.

`BaseTimelineView` / `FrameHierarchyView` / `RawView` keep their `KeyDownEvent` path (focus-scoped on
purpose) but ask `ShortcutService.Matches`. `SearchPaletteView`'s Esc/Enter/Up/Down stay hardcoded —
modal navigation, deliberately not rebindable; record that decision in the file.

Bind `editor.undo` / `editor.redo` for real (`ctrl+z` / `ctrl+y`), closing problem 4.

### Phase 4 — labels stop being literals

`EditorCommand.Shortcut` and `ContextMenuItem.Shortcut` change from `string` to a `ShortcutId`;
`ShortcutFormatter.Display(binding, platform)` renders it (`Ctrl` vs `Cmd`, `Del`, arrow glyphs).
Removes every literal listed in problem 3.

### Phase 5 — the settings screen

New **Keybindings** tab in `SettingsScreen.uxml`'s `navigation` group + `Services/Root/Views/
Keybindings/KeybindingsView.cs`, following the Controls tab's adopted-panel shape rather than
`SettingsValues` (a rebind row is not a flat field):

- one section per `ShortcutCatalog` category, one row per action: label, current binding(s), a
  capture button, a per-row reset;
- capture opens a small modal ("Press a key…"), reads the next frame's `Keyboard.current`, Esc
  cancels, a reserved key is refused with a reason;
- conflicts within a context highlighted live from `ShortcutConflictFinder`;
- per-category and full reset, reusing the existing `controls-reset` pattern;
- saves through the screen's existing single debounced write (`_anyChangedRunner`).

Localization: **read `Assets/Addressables/CLAUDE.md` first** — the key grammar, the authoritative
copy and the sync tool are all there, and two of its traps fail silently.

### Phase 6 — the claimed-keys bridge

`EditorInputRoles.EditorClaimedKeys` stops being a const and becomes derived from the resolved
binding of `editor.play_pause`. That needs a `KeyToken → KeyBindingMask` bridge, since the gameplay
side still speaks the curated 14-key mask. Add the bridge; do **not** migrate `DashKeys` in this pass
— it is per-device avatar tuning, a different question from "which key runs which command", and
changing its wire values would break existing `settings.json` files for no gain.

### Phase 7 — verification

- New/updated tests in `BulletHeroSDK.Tests`, `Core.Tests`, `Services.Shared.Tests`,
  `Services.GameEditor.Tests`, each carrying its three attributes (Rule 8).
- Run the `BH.*` categories over MCP and report real numbers.
- Manual: rebind Duplicate to `Ctrl+Shift+D` in Settings → Keybindings, confirm the command palette
  and the hierarchy context menu both show the new label, confirm the old `Ctrl+D` does nothing,
  confirm a conflict with an existing Editor-context binding is flagged, restart and confirm it
  survived, then Reset and confirm the defaults come back.

## 5. Open questions for the author

1. **Alternates per action** — one binding or a primary + secondary? Decides whether the value is
   `"ctrl+c"` or `"ctrl+c|ctrl+insert"`. The grammar above allows it; the UI cost is a second column.
2. **Does `Controls` stay separate?** Recommendation above is yes: `Controls` is per-device avatar
   tuning, `Keybindings` is commands. Merging them would mean re-versioning `settings.json`.
3. **Does the `.inputactions` asset really shrink**, or does it stay as-is and simply go unread for
   the migrated actions? Shrinking is cleaner but is an asset edit beyond Rule 1's "small" allowance,
   so it needs explicit permission.
