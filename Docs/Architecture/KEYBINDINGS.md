# Keybindings

Every keyboard shortcut is a **setting**, resolved from `UserSettings.Keybindings` on top of a
code-owned catalog, and dispatched by one service — `Services.Shared`'s `KeybindingsService`.
Nothing else subscribes to input.

`Docs/Issues/KEYBINDINGS_HISTORY.md` is the design record of the move; this file is the standing
contract.

The service is app-wide (registered in `RootScope`, like the one panel it guards focus against).
**Which screen is live is state, not a constructor argument** — each screen's `RootChildService`
pushes its `ShortcutContext` on load and puts it back to `Global` on unload, and `Global` is
deliberately what is live between two screens.

## The store is sparse

`KeybindingsSettings.Overrides` (SDK) is a `Dictionary<string,string>` of shortcut id to binding
string, holding **only what the player moved**. An id that is absent takes the catalog's default, so
improving a default reaches everyone who never rebound it, and "reset" is a removal rather than a
write.

An id present with an EMPTY value is the player having unbound it — a different state from absent,
and it must beat the default rather than fall back to it.

## The value is a string, and its grammar lives in exactly one place

The SDK's `ShortcutSyntax`: `(modifier "+")* key`, alternates separated by `|`, modifiers in the
fixed order `ctrl`, `shift`, `alt`, everything lowercase.

Canonical form is enforced (`RuleShortcutBindings`) because equality downstream *is* string equality:
`"Shift+Ctrl+P"` and `"ctrl+shift+p"` must not be able to coexist.

## The SDK owns the shape, the engine owns the keys

There is deliberately no `KeyToken` enum: `KeyBindingMask`'s own header rejects a hand-maintained key
table as "a second source of truth against the engine's own", and it is right.

`Services.Shared`'s `ShortcutKeyNames` and `ShortcutKeyCodes` are both GENERATED from
`UnityEngine.InputSystem.Key` and `UnityEngine.KeyCode` at static init. A key name nothing recognizes
degrades to the shipped default with one warning; **every failure degrades toward the default, never
toward unbound**, so no file can disarm the editor.

## Shortcuts are POLLED, not `InputAction`s

That is what made rebinding possible at all: `ApplyBindingOverride` can change a binding's path but
cannot turn a single binding into a `OneModifier` / `TwoModifiers` composite.

`Assets/Settings/InputSystem_Actions.inputactions` is now down to what `InputSystemUIInputModule` and
the avatar genuinely need — `Move`, `Navigate`, `Submit`, `Cancel`, `Point`, `Click`,
`RightClick`, `MiddleClick`, `ScrollWheel`.

## `Press` matches modifiers exactly; `Hold` matches them as a subset

Exactness is what removes any longest-match tie-break: Ctrl+Shift+P cannot also fire Ctrl+P's action,
and a bare T does not fire under Ctrl. A held modifier refines a gesture already happening, so
Ctrl+wheel keeps panning whether or not Shift is down.

Two `Hold` shortcuts may therefore share a key — multi-select and the timeline's pan modifier both
ship on Ctrl on purpose, and `ShortcutConflictFinder` does not report it. It reports per context, and
it **never repairs**: which of two shortcuts should move is the author's call, the same reasoning
`GraphIssue` records for levels.

## `Cancel` stays an `InputAction`

And stays out of the catalog. `Cancel` is bound to the `*/{Cancel}` *usage*, so Unity resolves it per
device (Esc, a pad's East button, an XR menu button) — reimplementing that over `Keyboard.current`
would be strictly worse, and "rebind Back" is not a request anyone makes.

`KeybindingsService.CancelFromGamepad` says whether the press being dispatched came from a pad. The
game screen asks it, because in play a pad's East is a dash (every pad button but Start and Select
is) and pausing is Start's job; inside the pause window East is Back again.

`Interact` used to be the second `InputAction` here - the avatar's manual blink, on `E` and a pad's
North. It is deleted: nobody had asked for it, and North is a dash now.

`SubscribeCancel` carries a focus guard: Escape gives a focused text field up first and closes on the
second press.

## Labels are resolved, never stored

`EditorCommand.ShortcutId` and `ContextMenuItem` go through
`EditorCommandRegistry.GetShortcutDisplay`, so a rebind reaches the command palette and every context
menu at once. The literals that used to sit there advertised `Ctrl+Z` / `Ctrl+Y` against bindings
that did not exist at all.

**The command's own TEXT is resolved the same way and for the same reason** —
`EditorCommandRegistry.GetLabel` asks the string table for the command's `Id`, which is written in
the localization key grammar, and falls back to the English passed at registration. Registration
happens once when the screen comes up, so a label translated there would be frozen at whatever
language the editor opened in; leaving it unresolved is what had every add menu and the whole command
palette reading in English beside a table that already carried the Russian. A command with a label
PROVIDER (`SelectionSummaryService`'s "Select (3)") names itself and is never translated.

## A shortcut may decline instead of acting

The timeline toolbar block (`z` `x` `c` `v` `b` `n`) is the case that makes the rule worth stating.
The six letters are ONE block on the keyboard matching ONE block on every timeline's toolbar, left to
right: **fold cycle, magnet, Selection, Marquee, Scissors, Edges** — ordered by how often a tool is
pressed rather than by the `v`/`n`/`c` set non-linear editors use for pointer/trim/razor, so the two
an author lives in sit under the strongest fingers. **A timeline with fewer tools drops them from the
RIGHT** (the Local tab has `z` `x` `c` `v` and no `b` or `n`, since it draws keyframe points, which
have no span to trim or cut), so the block never gains a hole and no letter means a different tool
depending on which tab is up.

A press the active tab cannot honour does **nothing** — `TimelineToolShortcuts.CanApply`, plus
`CanSnap`/`CanCycleFolding` for the two toggles — rather than falling back onto Selection, which would
let one press on that tab throw away the tool chosen for another. The drawing-time fallback
(`TimelineToolModeService.Resolve`) is a different question and writes nothing back. The two toggles
are not tools and answer separately: the magnet is one GLOBAL piece of state, so the only question is
whether a timeline is on screen at all, while folding reaches only the two tabs drawing an object
tree (Level and Prefab).

They are polled without focus like every other shortcut here, and they are bare letters, so
`TimelineToolShortcutService` refuses them while a text field has focus
(`EditorInputRoles.ResolveShortcut`) and while the bottom panel is closed.

**`Ctrl+E` is in that category and is NOT one of them** (`ShortcutId.EditorFold`, `Fold Selection in Timeline`). It folds the selected objects' subtrees out of the object timelines and it is a MODIFIED key rather than a bare letter, because what it acts on is the SELECTION - so it is pressed from the inspector and the hierarchy as often as from the timeline itself, and every bare key in that category is already a tool or the tap. It runs through the command (`EditorCommandIds.FoldSelection`) rather than reaching `TimelineFoldService` directly, so the shortcut, the palette and the hierarchy row menu cannot disagree about when a fold is available; `TimelineFoldService.CanFold` is the one answer, and it declines when nothing pointed at has children.

## Two shortcuts that only duplicate a button, and why they exist anyway

`Ctrl+Shift+A` (`ShortcutId.EditorDeselect`) drops every selection at once — objects, keyframes,
audio and beat — and `Ctrl+Shift+E` (`ShortcutId.EditorPrefabExit`) leaves every open Prefab Mode
session. Both already had a control: the viewport's `multi-select-status` and `prefab-mode-status`
buttons run the same two calls. What they did not have is a key, and the overlay holding them is
hideable (`Ctrl+Up`) and a long way from the timeline — which is exactly where a keyframe selection
is built and where dropping it is wanted most.

Neither is an `Escape`. Escape is an `InputAction` on the Cancel usage rather than a catalog entry
(see above), and the editor has already spent it twice: `EditorEscapeService` opens the settings
screen with it, and a timeline marquee cancels with it. Adding a third meaning would make which one
a press gets depend on state the author cannot see.

Both run through a command — deselect through `EditorCommandIds.SelectionSummary`, which is the
control's own action rather than a second one beside it, and the exit through
`EditorCommandIds.ExitPrefab` — so the key, the palette and the button cannot disagree about when
either is available.

## Player-facing surface

The Settings screen's Keybindings tab (`Services.Root`'s `KeybindingsView`), whose rows are built
from the catalog rather than laid out in `.uxml`. Capture runs inside the service, since it is the
only thing that can stop every other shortcut from firing at the key being captured.

`UserSettings`' model generation did **not** bump for the new group — the same additive call
`InterfaceSettings` and `AntiAliasingGraphicsSettings` made.
