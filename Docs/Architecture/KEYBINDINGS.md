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
the avatar genuinely need — `Move`, `Interact`, `Navigate`, `Submit`, `Cancel`, `Point`, `Click`,
`RightClick`, `MiddleClick`, `ScrollWheel`.

## `Press` matches modifiers exactly; `Hold` matches them as a subset

Exactness is what removes any longest-match tie-break: Ctrl+Shift+P cannot also fire Ctrl+P's action,
and a bare T does not fire under Ctrl. A held modifier refines a gesture already happening, so
Ctrl+wheel keeps panning whether or not Shift is down.

Two `Hold` shortcuts may therefore share a key — multi-select and the timeline's pan modifier both
ship on Ctrl on purpose, and `ShortcutConflictFinder` does not report it. It reports per context, and
it **never repairs**: which of two shortcuts should move is the author's call, the same reasoning
`GraphIssue` records for levels.

## `Cancel` and `Interact` stay `InputAction`s

And stay out of the catalog. `Cancel` is bound to the `*/{Cancel}` *usage*, so Unity resolves it per
device (Esc, a pad's East button, an XR menu button) — reimplementing that over `Keyboard.current`
would be strictly worse, and "rebind Back" is not a request anyone makes. `Interact` is gameplay
input and belongs to `ControlService`'s device tree.

`SubscribeCancel` carries a focus guard: Escape gives a focused text field up first and closes on the
second press.

## Labels are resolved, never stored

`EditorCommand.ShortcutId` and `ContextMenuItem` go through
`EditorCommandRegistry.GetShortcutDisplay`, so a rebind reaches the command palette and every context
menu at once. The literals that used to sit there advertised `Ctrl+Z` / `Ctrl+Y` against bindings
that did not exist at all.

## Player-facing surface

The Settings screen's Keybindings tab (`Services.Root`'s `KeybindingsView`), whose rows are built
from the catalog rather than laid out in `.uxml`. Capture runs inside the service, since it is the
only thing that can stop every other shortcut from firing at the key being captured.

`UserSettings`' model generation did **not** bump for the new group — the same additive call
`InterfaceSettings` and `AntiAliasingGraphicsSettings` made.
