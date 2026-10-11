# Keybindings

Every keyboard shortcut is a **setting**, resolved from `UserSettings.Keybindings` on top of a
code-owned catalog, and dispatched by one service - `Services.Shared`'s `KeybindingsService`.
Nothing else subscribes to input.

`Docs/Issues/KEYBINDINGS_HISTORY.md` is the design record of the move; this file is the standing
contract.

The service is app-wide (registered in `RootScope`, like the one panel it guards focus against).
**Which screen is live is state, not a constructor argument** - each screen's `RootChildService`
pushes its `ShortcutContext` on load and puts it back to `Global` on unload, and `Global` is
deliberately what is live between two screens.

## The service surface

`KeybindingsService.cs` resolves every shortcut from `UserSettings.Keybindings` on top of
`Keybindings/ShortcutCatalog`'s shipped defaults and matches against `Keyboard.current` directly. It
replaced a wrapper over the project-wide `InputActionAsset` (see "Shortcuts are POLLED").

- **API**: `On(shortcutId)` (a UniRx stream - never write a hand-rolled `Subscribe*` here again, see
  "Dispatch"), `IsHeld(shortcutId)` for modifier shortcuts a wheel or a click qualifies against,
  `Matches(KeyDownEvent, shortcutId)` for the focus-scoped handlers that must stay on `KeyDownEvent`
  (the timelines'/hierarchy's arrows), `GetBindings`/`GetDisplay`, `Rebuild()`, and
  `BeginCapture`/`EndCapture`/`Captured` for the settings screen.
- **Cancel's two subscriber kinds are two calls**: `SubscribeCancelWindow` for a WINDOW (a screen, a
  modal, a tool window, the context menu - only the topmost runs) and `SubscribeCancel` for an
  OBSERVER (`UiSoundRouter`, `MultiSelectModeService`, `EditorEscapeService`, which asks
  `HasCancelWindow` before deciding the press was meant for it). Observers run first, then the topmost
  window.
- **Registered in `RootScope`, app-wide**, and `ITickable` - `.AsImplementedInterfaces()` already picks
  that up.
- **`Keybindings/` holds the pure half**: `ShortcutBinding`/`ShortcutId`/`ShortcutContext`/
  `ShortcutKind`, `ShortcutCatalog`, `ShortcutResolver`, `ShortcutConflictFinder`, `ShortcutFormatter`,
  `ShortcutKeyNames`/`ShortcutKeyCodes` and `ShortcutKeyBindingMaskBridge` (see "Key tables").
  **Adding a shortcut means adding a `ShortcutId` const and a `ShortcutCatalog` row**; the
  `.inputactions` asset is not involved. Renaming an existing id is breaking (see "The catalog").
- **A `Press` compares modifiers exactly** (`ShortcutBinding`; a `Hold` by subset), so a bare-letter
  binding does not fire under Ctrl - Ctrl+T is not the `t` tab key. Tap Tempo ships unbound (see
  "Tabs `q w e r t`" below).

## The store is sparse

`KeybindingsSettings.Overrides` (SDK) is a `Dictionary<string,string>` of shortcut id to binding
string, holding **only what the player moved**. An id that is absent takes the catalog's default, so
improving a default reaches everyone who never rebound it, and "reset" is a removal rather than a
write.

An id present with an EMPTY value is the player having unbound it - a different state from absent,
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
the avatar genuinely need - `Move`, `Navigate`, `Submit`, `Cancel`, `Point`, `Click`,
`RightClick`, `MiddleClick`, `ScrollWheel`.

## `Press` matches modifiers exactly; `Hold` matches them as a subset

Exactness is what removes any longest-match tie-break: Ctrl+Shift+P cannot also fire Ctrl+P's action,
and a bare T does not fire under Ctrl. A held modifier refines a gesture already happening, so
Ctrl+wheel keeps panning whether or not Shift is down.

Two `Hold` shortcuts may therefore share a key - multi-select and the timeline's pan modifier both
ship on Ctrl on purpose, and `ShortcutConflictFinder` does not report it. It reports per context, and
it **never repairs**: which of two shortcuts should move is the author's call, the same reasoning
`GraphIssue` records for levels.

## `Cancel` stays an `InputAction`

And stays out of the catalog. `Cancel` is bound to the `*/{Cancel}` *usage*, so Unity resolves it per
device (Esc, a pad's East button, an XR menu button) - reimplementing that over `Keyboard.current`
would be strictly worse, and "rebind Back" is not a request anyone makes.

`KeybindingsService.CancelFromGamepad` says whether the press being dispatched came from a pad. The
game screen asks it, because in play a pad's East is a dash (every pad button but Start and Select
is) and pausing is Start's job; inside the pause window East is Back again.

`Interact` used to be the second `InputAction` here - the avatar's manual blink, on `E` and a pad's
North. It is deleted: nobody had asked for it, and North is a dash now.

`SubscribeCancel` carries a focus guard: Escape gives a focused text field up first and closes on the
second press.

## Dispatch: subscribers, context, mid-walk rebuilds

- **UniRx `Subject`s, not hand-rolled subscribe methods.** The service this replaced returned a
  disposable that removed the handler from an internal `CompositeDisposable` and never detached it, so
  every `Show()` of a modal added another live Escape handler and `Hide()`'s `Dispose()` did nothing. A
  `Subject`'s `Subscribe` returns a real unsubscribe by construction.
- **The screen changes, the service does not.** It is app-wide (one panel, one dispatcher), so "which
  screen is up" is state rather than a constructor argument: `RootChildService` sets the context as its
  screen loads and puts it back to Global as it unloads. Global is the resting state on purpose - between
  two screens no screen-specific shortcut may fire. Subscriptions are NOT touched: a screen's views
  subscribe in their own `Initialize` and release in their own `Dispose`, a stream nobody is subscribed
  to costs nothing, and the context decides only which entries are polled.
- **`Cancel` has two kinds of subscriber.** A WINDOW is something Back closes (a screen, a modal, a tool
  window) and only the TOPMOST one may answer: the level screen and the credits modal drawn over it are
  both subscribed while the modal is open, and a broadcast closed both in one press. An OBSERVER merely
  watches the press go by (the interface sound, the editor's escape hatch, multi-select) and every one
  still runs. `ManagedMode.Window` hid the defect rather than avoiding it: a window-mode view puts the
  screen below into `display: none`, whose `HideImpl` disposes that screen's subscription, while every
  View-mode modal was closing its host with it.
- **The focus guard is asked ONCE PER PRESS**, not once per subscriber: each subscription used to ask,
  so the first handler released the focused field and returned, and the second found nothing focused
  and closed the screen anyway (Escape out of a search field closed the screen exactly as before the
  guard existed). A subscription is registered whether or not the `Cancel` action resolved: a missing
  action already means nothing ever dispatches, and refusing the subscription as well made the cases
  differ invisibly (`HasCancelWindow` would answer false with a modal open) and put dispatch out of
  reach of any test.
- **`DispatchPress` is split off `Tick`** so the guard can be tested without a keyboard: everything
  above it is the engine's (a device, per-frame edges, a modifier read) and cannot be produced in
  EditMode without the Input System's own test framework. What is worth pinning is "what happens when a
  handler changes the world mid-dispatch".
- **A handler may rebuild the list while it is walked, and a snapshot would be the wrong fix.** A
  shortcut that writes a setting raises `OnSettingsChanged`, one that opens a screen has its
  `RootChildService` push a context, and both end in `Rebuild`, which clears the list the `foreach`
  holds an enumerator over. F11 (`FullscreenToggleService` writes `UserSettings.Graphics.Display`)
  threw `Collection was modified` out of `Tick` on every press, once per frame, taking the whole keyboard
  down - nothing after the throw dispatches, including the Escape that would close the error window it
  raises. The entries after the rebuild belong to a state that no longer exists (the old context, the
  old bindings), so firing them is exactly what must not happen: the walk stops on a changed revision,
  at the cost of at most one dropped shortcut in the frame where another one changed the world.

## Labels are resolved, never stored

`EditorCommand.ShortcutId` and `ContextMenuItem` go through
`EditorCommandRegistry.GetShortcutDisplay`, so a rebind reaches the command palette and every context
menu at once. The literals that used to sit there advertised `Ctrl+Z` / `Ctrl+Y` against bindings
that did not exist at all.

**The command's own TEXT is resolved the same way and for the same reason** -
`EditorCommandRegistry.GetLabel` asks the string table for the command's `Id`, which is written in
the localization key grammar, and falls back to the English passed at registration. Registration
happens once when the screen comes up, so a label translated there would be frozen at whatever
language the editor opened in; leaving it unresolved is what had every add menu and the whole command
palette reading in English beside a table that already carried the Russian. A command with a label
PROVIDER (`SelectionSummaryService`'s "Select (3)") names itself and is never translated.

## A shortcut may decline instead of acting

The timeline toolbar block (`z` `x` `c` `v` `b` `n`) is the case that makes the rule worth stating.
The six letters are ONE block on the keyboard matching ONE block on every timeline's toolbar, left to
right: **fold cycle, magnet, Selection, Marquee, Scissors, Edges** - ordered by how often a tool is
pressed rather than by the `v`/`n`/`c` set non-linear editors use for pointer/trim/razor, so the two
an author lives in sit under the strongest fingers. **A timeline with fewer tools drops them from the
RIGHT** (the Local tab has `z` `x` `c` `v` and no `b` or `n`, since it draws keyframe points, which
have no span to trim or cut), so the block never gains a hole and no letter means a different tool
depending on which tab is up.

A press the active tab cannot honour does **nothing** - `TimelineToolShortcuts.CanApply`, plus
`CanSnap`/`CanCycleFolding` for the two toggles - rather than falling back onto Selection, which would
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

`Ctrl+Shift+A` (`ShortcutId.EditorDeselect`) drops every selection at once - objects, keyframes,
audio and beat - and `Ctrl+Shift+E` (`ShortcutId.EditorPrefabExit`) leaves every open Prefab Mode
session. Both already had a control: the viewport's `multi-select-status` and `prefab-mode-status`
buttons run the same two calls. What they did not have is a key, and the overlay holding them is
hideable (`Ctrl+Up`) and a long way from the timeline - which is exactly where a keyframe selection
is built and where dropping it is wanted most.

Neither is an `Escape`. Escape is an `InputAction` on the Cancel usage rather than a catalog entry
(see above), and the editor has already spent it twice: `EditorEscapeService` opens the settings
screen with it, and a timeline marquee cancels with it. Adding a third meaning would make which one
a press gets depend on state the author cannot see.

Both run through a command - deselect through `EditorCommandIds.SelectionSummary`, which is the
control's own action rather than a second one beside it, and the exit through
`EditorCommandIds.ExitPrefab` - so the key, the palette and the button cannot disagree about when
either is available.

## The catalog: ids, labels and why the defaults sit where they do

- **Ids are `const string`, not an enum** (as `EditorCommandIds`): they are dictionary KEYS in a
  file people edit, so an unknown id is a warning the resolver ignores and a retired id decodes to
  nothing instead of becoming whichever member inherited its number. The dot prefix is a namespace,
  not a hierarchy. Renaming an id breaks every `settings.json` carrying it (treat like SDK `Names`);
  adding an entry is always safe.
- **The defaults are code, not an asset** (the `InputPlatformRules` reason): the first settings file
  is built before any asset could load. A file stores only the difference, so a better default
  reaches everyone who never rebound.
- **`ShortcutEntry.LabelKey` is BUILT from the id**, which no scanner follows: `Audit Orphan Entries`
  lists every shortcut label as unreferenced, accepted rather than fixed (the alternative is one
  hand-kept literal per id). The `Category` keys are literals, so `Audit Keys` fails the build on a
  header whose text was never written.
- **`Press` vs `Hold` also decides conflicts**: a `Hold` consumes nothing (holding Ctrl is not an
  event anybody claims), so `ShortcutConflictFinder` compares only within one context and never
  reports a `Hold` against a `Hold` or a `Press` sharing its modifier.
- **Tabs `q w e r t`** sit over lvl / lcl / aud / evt / pfb exactly as the tab strip draws them;
  bare letters go through `EditorInputRoles.ResolveShortcut`'s focus refusal like the tools. Tap
  Tempo gave `t` up and ships UNBOUND (a tap is pressed in time with the music, so a modifier would
  be held through the run); the Beat Grid window has the button and the tab Shift+T.
- **Panel toggles are `Ctrl`+arrow** because they are polled and have no focus scope: the `nav.*`
  family on bare arrows is matched against a `KeyDownEvent` and reaches only a focused hierarchy,
  while a bare polled arrow would fold a panel on every list walk and steer the preview avatar.
  Direction is the answer: left, right, down name docked panels, up names the floating tool clusters.
- **`nav.*` is one family for every list-shaped surface**: someone rebinding "navigate left" means
  it everywhere, and splitting it adds four near-identical rows to Settings.
- **Preview is `Hold` on Backquote**: the author wants the level with nothing in front for a
  second, not a mode to leave; the key no panel, field or timeline wants. `EditorPreviewModeService`
  refuses it while a text field has focus.
- **`Ctrl+Shift+A` is Deselect All** (the drawing-tool convention); Escape is not available (see
  above). **`F11` is Global** (the window the game is drawn in; the consumer decides it does
  something only on desktop). **`Ctrl+S`** for `settings.save` lives in the Menu and Game contexts
  only, the editor owns it for the level; settings are written on every change, so it is a "make
  sure".

## Key tables

- `ShortcutKeyNames` is generated from `Enum.GetNames(typeof(Key))`: PascalCase to snake_case, a
  digit never starts a word (`digit1`), so `LeftArrow` is `left_arrow`. Aliases cover only
  spellings a person would reach for and get wrong; none is a second canonical form
  (`ShortcutSyntax` canonicalizes the STRING), so an alias parses and resolves but never round-trips
  out of `ToString`.
- `ShortcutKeyCodes` maps `Key` to the legacy `KeyCode` UI Toolkit's `KeyDownEvent` carries; the two
  enums share neither values nor all names, so it is built by NAME with a short closed alias list.
  Needed only where a shortcut must stay focus-scoped (timeline and hierarchy arrows).
- `ShortcutKeyBindingMaskBridge` is the one one-way lossy crossing between the two binding systems:
  the editor CLAIMS the key its play/pause sits on, so the control core does not also read it as a
  dash. The mask is gameplay's 14 curated keys; anything it cannot name maps to `None` (nothing to
  claim), not a degraded key.
- `ShortcutFormatter` prints a binding the way the keycap reads: ASCII only, no arrow glyphs (UI
  fonts are the project's own and authors substitute them; a missing glyph is a box exactly where
  the player looks for the key). Display names go through one method so a string-table lookup can
  replace the switch later.
- `ShortcutResolver` is pure and engine-free apart from the `Key` values. A modifiers-only binding
  is valid for `Hold` and rejected for `Press` HERE (the SDK grammar accepts the wider shape).

## Player-facing surface

The Settings screen's Keybindings tab (`Services.Root`'s `KeybindingsView`), whose rows are built
from the catalog rather than laid out in `.uxml`. Capture runs inside the service, since it is the
only thing that can stop every other shortcut from firing at the key being captured.

`UserSettings`' model generation did **not** bump for the new group - the same additive call
`InterfaceSettings` and `AntiAliasingGraphicsSettings` made.
