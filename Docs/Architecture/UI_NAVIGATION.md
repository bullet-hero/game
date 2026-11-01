# Focus navigation (pad and keyboard)

`Services.Root`'s `UINavigationService` plus `Services.Shared/UI/`'s `NavigationScan` (which subtree
owns navigation, what is focused first) and `NavigationGeometry` (which element lies in a direction).
This file holds the rules, the traps and the reasons behind them, which the code carries only as
one-line pointers; `Assets/Code/Services/Root/Services/AGENTS.md` keeps a summary.

Everything outside the editor is playable with a pad or a keyboard alone. The service is registered
in `RootScope` beside `SafeAreaService`/`OrientationService` and given the same element they get -
the PANEL root, since a modal in `overlay-host` is a navigation layer as much as a screen is.

**The rules in short**, each expanded below:

- **A LAYER IS A USS CLASS, `nav-layer`**, read with `ClassListContains` and matched by no stylesheet.
  The active layer is the LAST one in tree order that is displayed, re-resolved every frame.
  `nav-first` picks the element that takes the first focus, `nav-skip` excludes a subtree.
- **THE BOUNDARY IS A BOUNCE, NOT A FENCE**: focus that lands outside the active layer is pushed back.
- **A PAD'S SUBMIT IS NOT A CLICK**: the service synthesises a `ClickEvent`, once, centrally, and
  **only when the focused element is inside the active layer** - a running level claims no layer,
  and South is both the dash and the device-abstract Submit, so without that gate a dash pressed
  whatever the engine's ring had wandered onto. `LogDeclinedSubmits` prints the ones it refuses.
- **THE MOVE IS ALWAYS CONSUMED**, and the direction resolved here rather than by the engine:
  geometry decides (`NavigationGeometry`, cross-axis weighted so a column stays a column); document
  order is the last resort, for the holes geometry cannot answer. Navigation stands aside entirely
  while a `.unity-base-dropdown` list is open - it brings its own.
- **`.nav-visible` is this project's `focus-visible`** - set by a move or a submit, cleared by a mouse
  MOVEMENT, put on the ACTIVE LAYER and never on the panel root. A surface that draws a ring without
  being a layer (the editor's search palette and picker) claims one through `RegisterRingScope`.
- **The editor is not navigable and gains an exit instead** - `Services.GameEditor`'s
  `EditorEscapeService`, on Back and on the pad's Start.

## The device the player is holding (`InterfaceDeviceService`)

`Services.Root`'s `InterfaceDeviceService` (`Services/InterfaceDeviceService.cs`) is the "what is the
player holding" half, and is
deliberately not `ControlDeviceResolver`: that one answers who steers the AVATAR and is gated by the
player's own checkboxes, the platform and the hardware, all wrong for a menu. It samples edges and
stick deflections (never `wasUpdatedThisFrame`, which a connected pad reports every frame), hides the
mouse cursor while a pad leads - enforced per frame, then handed back ONCE so `KeyboardMouseDriver`'s
own hide-while-steering keeps working - and reports every switch.

What DRAWS that switch is `Services.Menu`'s `DeviceToastView`, bottom right of the main menu for a
second, using the same `.controls-device-icon--*` picture Settings does - and it lives in that
assembly rather than in the panel root beside the stats overlay because it belongs to ONE screen: it
is an orientation aid for a session that has just started, and over a running level or the editor it
would be a notification about something the player is not thinking about. The FIRST answer of a
session is never announced (`Services.Shared`'s pure `InterfaceDeviceTracker`): arriving with a mouse
is the case nothing needs to be said about.

## The service (`UINavigationService`)

One service rather than four, because everything it does reduces to one question: which subtree owns
navigation right now (`NavigationScan` answers it and the "what to focus first" one; the service owns
the panel and acts).

- **What Unity already does, so none of it is reimplemented.** `InputSystem_Actions`' UI map is the
  project-wide asset, `DefaultEventSystem` drives the panel (no `EventSystem` in the scene, none
  wanted), `UI/Navigate` carries both sticks, the d-pad, WASD and the arrows, and the focus ring is
  `NavigateFocusRing`, a real geometric 2D search. The offscreen render texture changes nothing:
  navigation events are FOCUS-based, and `SendFocusBasedEvent` walks `GetSortedPlayerPanels` when no
  panel holds focus yet, so a pad steers the UI with no pointer ever having touched it.
- **What Unity does not do**: take the FIRST focus; scope the ring (`Focusable.excludeFromFocusRing`
  and `NavigateFocusRing` are `internal`, `FocusController.focusRing` has no setter, so it walks out of
  an open modal into the screen below); hide the ring from a mouse player (`.nav-visible` is this
  project's `focus-visible`, `Style.uss` records its rules); scroll a focused element into view.
- **The boundary is a bounce, and `SetEnabled(false)` on everything else was a measured mistake.**
  The measurement was taken on a DETACHED element, to which no stylesheet applies; attached, Unity's
  default runtime theme (fifteen `:disabled` rules) greyed every screen behind an overlay, and with
  `overlay-host` disabled Settings, the loading screen and the error window were dead the moment
  anything opened one. `FocusInEvent` bubbles to the root for every change; focus landing outside the
  active layer is pushed back to the layer's first target. A bounce is a worse ring than a fence (a
  move whose geometry points outside comes back instead of finding the nearer thing inside) and a far
  better one than a UI that greys itself. `_bouncing` guards recursion (`Focus()` raises another
  `FocusInEvent`); a layer with no target of its own is left alone, or focus is yanked into nowhere
  mid-scan; it bounces only while NAVIGATING, since a click outside means a stale layer and bouncing
  would fight the pointer for its own press.
- **The layer is re-resolved every frame**: a modal is shown by writing `display`, and nine of the
  eleven overlays are registered unmanaged and never reach `ViewManager`, so there is no event. The
  walk stops at the first layer on each branch (a handful of elements). It acts on the PANEL root, not
  `screen-host`, since a modal in `overlay-host` is a layer as much as a screen.
- **The ring DRAWN and the player NAVIGATING are two facts**, and collapsing them cost the result
  screen every button. `_navigationVisible` is focus-visible: a mouse MOVEMENT clears it. Navigating
  means "steered the UI with something other than a pointer", and a mouse twitch does not stop that
  being true, so a run finished on a pad opens the result screen focused and the first stick press
  shows the ring where it already is. It is measured on real input rather than on plugged-in devices,
  the distinction `ControlDeviceResolver` draws for the avatar. A mouse that has not MOVED must not
  clear it (some platforms send a move every frame, and a bumped desk would cost a pad player the
  ring) and touch is not a clearer either (a phone with a pad attached is ordinary, and a touch
  usually lands on the game rather than on the UI).
- **A screen does not open with a ring**: the first MOVE seeds focus, and that press is CONSUMED.
  Otherwise `ScrollView.OnNavigationMove` page-scrolls whenever it finds nothing focusable in the
  direction of travel, which with no focus inside it is always, so the press meant to pick the first
  item scrolled past it. Once the player has navigated, every later screen opens focused.
- **A focus request survives thirty frames** before it is dropped with a warning: `Focus()` on an
  element whose `resolvedStyle.display` is still `None` does nothing and reports nothing
  (`EditorPanelsService.ApplyPendingFocus`), and a screen is shown a frame before it is laid out. The
  width test is the layout half of the same question. Thirty frames covers a level browser's first
  scan and still reports a genuinely unfocusable layer while the author remembers what they opened.
- **The outgoing layer's focus is always given up**: a focused element goes away with its screen, and
  the panel restores it on the next repaint (`FocusController.SetFocusToLastFocusedElement`), which
  throws a `NullReferenceException` from the layout store at a moment unrelated to the swap. The ring
  class travels with the layer and the outgoing one is cleared unconditionally (it usually stays in
  the tree behind its replacement).
- **No layer means no focus, and the move is swallowed.** `game-screen` claims no layer; while focus
  sat on its Pause button EVERY submit pressed it, and a pad's submit is the SOUTH button, which is a
  dash like every pad button but Start and Select. The left stick generates moves, so returning early
  left the engine's own ring free to focus Pause (standing still and dashing was fine, walking and
  dashing opened the pause menu). Submit therefore acts on the navigation focus or on nothing: focus
  reaches stray elements from pointers, screen swaps and Unity restoring what it last had. Back is a
  device-abstract Cancel and needs no focus. The editor loses nothing (it is not navigable by design,
  and its two navigable screens carry `nav-layer`).
- **A focused text field owns every key**, including the WASD and arrows `UI/Navigate` is bound to;
  on a Russian layout every other letter was a move. The event is swallowed rather than returned from,
  or the engine's ring would act on what was declined. Nothing is lost: a text field reads its caret
  keys from `KeyDownEvent`, never from a navigation event. A focused slider owns its own axis: the
  event gets `IgnoreEvent` alone (not `Consume`) so the control steps by the engine's own rule.
- **A pad's submit is not a click.** Measured on a live panel: `Button.OnNavigationSubmit` calls
  `Clickable.SimulateSingleClick`, which raises the `clicked` DELEGATE and nothing else; a
  `ClickEvent` is synthesised only from a PointerDown/PointerUp pair. The project has 361 `ClickEvent`
  handlers against 25 uses of `clicked`, so submit played the click sound (the router listens for the
  navigation event) and did nothing else on almost every button. The event is turned into a click once,
  centrally, in the CAPTURE phase (`Button.OnNavigationSubmit` stops propagation, so a bubble handler
  never sees the events that matter). Both fire for a Button without a double action: the two mechanisms
  are disjoint (measured both ways); an element with BOTH kinds of handler would act twice and none
  outside the editor has both. A `ClickEvent` built rather than dispatched carries `button = -1`.
- **A tab header listens for `PointerDownEvent`** (`Tab.OnTabClicked`), so the synthesised click does
  nothing there (`selectedTabIndex` did not move). The selection is made through the public
  `TabView.activeTab` rather than by inventing a pointer press.
- **The shoulders cycle the open tab from anywhere**, the convention of console settings menus.
  Read straight off the pad: every `ShortcutCatalog` entry resolves to a `Keyboard` key and a shoulder
  button has no representation there; `ControlBindings` is where the other pad bindings are read. It
  asks the ACTIVE LAYER for a `TabView` and names no screen.
- **`.nav-visible` goes on the active layer and on registered ring scopes, never the panel root.**
  `EnableInClassList` raises `VersionChangeType.StyleSheet`, which re-matches every selector against the
  changed element's whole subtree: on the root that re-styled the entire panel, 119 ms of `UpdateStyle`
  per flip on the editor screen, where WASD (steering the preview avatar) toggled it per keystroke and
  every mouse move cleared it, with nothing on screen changing. Every `.nav-visible` rule is a
  descendant selector, so the smallest ancestor of the ring serves. The editor's search palette and
  picker light `.nav-visible .search-cell--focused` without being layers (a layer would start confining
  and seeding focus), so `RegisterRingScope` gives their root the class and nothing else; the element
  may be detached (`View.DetachWhenHidden`), the class survives reattachment.
- **Scrolling is done here, not by each list**: UI Toolkit scrolls to focus only for its OWN collection
  views, and only something holding the whole tree can walk from the focused element to its scroller.
  `ScrollView.ScrollTo` THROWS for an element outside the content container (scrollers, the viewport
  and anything a screen adds beside the content are descendants it refuses), so the service asks rather
  than catches: an exception in a `FocusInEvent` handler takes the rest of that focus change with it,
  which made Settings and the level browser stop responding.
- **Diagnostics**: one log line per layer change (a "nothing took focus" has look-alike causes), one
  per directional move (origin, choice, candidate counts per pass; a `ToggleButtonGroup` row once
  refused to walk sideways and nothing explained it on paper, `NavigationControlsTests`), and one per
  declined submit (quiet in the ordinary case: a submit with nothing focused targets the panel root).

## Geometry

- **Why the engine's search is not used.** `NavigateFocusRing.FindBestInDirection` is `internal`, but
  reaching it is not the problem: `ScrollView.OnNavigationMove` consults the engine's ring FIRST and
  page-scrolls whenever it answers "nothing that way". On a settings page that answer is constant
  (rows are a label, a control, sometimes a `?`, and holes where a text field used to be before text
  entry left navigation), so the ring crawled and handed control back only when the scroll ended.
- **Owning the search lets a move be consumed before a ScrollView sees it.** The first attempt
  consumed the move and walked the tree in document order, which fixed the settings column and broke
  every ROW (in the level browser's chips, "down" became "the next chip to the right"). Geometry is
  right for a row and a grid; document order is the LAST RESORT, for the hole case.
- **`NavigationGeometry.EdgeTolerance`**: rectangles sharing an edge are everywhere (a row of chips,
  a stack of rows) and float layout makes "share" mean "within a hair of"; without a tolerance a
  flush element counts as neither ahead nor overlapping and drops out of the search.
- It is arithmetic over `Rect`s only (no panel, no layout pass), so every rule is a plain unit test.

## Scan

- **The classes are read, never matched.** `nav-layer`, `nav-first`, `nav-skip` are
  `ClassListContains` tests with no stylesheet entry (the `safe-area-bleed` trick): a screen opts in
  from its own `.uxml`. The fourth, `nav-visible`, IS matched by USS and `UINavigationService
  .SetNavigationVisible` writes it onto the ACTIVE LAYER, never the panel root (a full restyle of the
  whole tree per toggle; see the block beside `.portrait` in `Style.uss`). The level editor needs two
  of the answers too: its escape hatch marks one screen a layer while the rest stays un-navigable.
- **Depth-first, the last layer wins**, because document order IS paint order: a later view is
  authored later in `Root.uxml`, and `ViewManager` brings a shown view to the front of its parent when
  `AutoSorting` is on, so no table of "which overlay outranks which" can disagree with the renderer.
  A layer does not stop the descent into ITSELF, which is what makes a modal authored inside a screen
  work (`game-pause-view` is a sibling of `game-screen` in one host, `dangerous-action-container`
  sits in `overlay-host`; one rule finds both).
- **An open dropdown is not part of any screen.** UI Toolkit adds its list straight to the PANEL ROOT
  (`unity-base-dropdown`, measured as a sibling of both hosts), so it belongs to no layer and the
  boundary threw the player out of it the instant it opened. The list brings its own navigation, so
  the scan stands aside while one is open. The class is Unity's own (`GenericDropdownMenu`).
- **First focus prefers an active BUTTON** (the middle rung of the preference order): a `Toggle` or a
  `TextField` earlier in the tree is a worse place to land. The level browser's search field is the
  first focusable on that screen, and starting there types every key press into it.
- **A scrolled list is searched before the screen around it.** The level browser's cards sit under
  the filter row, so the card scrolled just off the top is FURTHER from the focused card than the
  Refresh button above the viewport, by exactly the distance scrolled: Up left the list instead of
  scrolling it and the player could not get back to the top. Searching the scrolling container first
  states the real rule (a move leaves a list only when the list has nothing that way) and costs
  nothing in a layer with no `ScrollView`, which answers null. Rectangles are taken in the LAYER's
  coordinates so scrolled content compares correctly against everything outside it.
- **A control that reads its own axis keeps it.** A focused slider answers Left/Right by moving its
  value, so a move along that axis reaches the slider; the cross axis still navigates (that is how a
  player leaves a slider). Consuming every other direction is what stops a `ScrollView` from paging.
- **A caret owns both axes.** `UI/Navigate`'s Keyboard scheme is bound to WASD as well as the arrows,
  so every `w` typed into a field was also an Up move and the ring took focus out of the field
  mid-word; the arrows moved the ring instead of the caret. Nothing can be trapped by swallowing all
  four, because `ExcludeTextEntry` removes every text field from directional navigation, so a field
  is only ever focused by a click or tap, which is a player with a pointer to leave by.
- **`NavigateFocusRing.IsNavigable` is restated** (it is `internal`). `delegatesFocus` excludes a
  COMPOSITE control (Toggle, DropdownField, Slider, TextField all delegate to an inner `__input`
  child, and the ring lands on that child); the walk reaches the same child by descending.
  `excludeFromFocusRing` is the fourth term the engine tests and is `internal` too, which is why
  `nav-skip` exists instead of wrapping it. Visibility is `resolvedStyle` (display and visibility),
  exactly what `NavigateFocusRing.IsActive` tests, and it answers correctly on a detached element
  (an inline `style.display` resolves with no panel), which keeps every rule unit-testable.
- **A text field is not a target while nothing can type into it.** A pad can focus and edit a field,
  but a desktop or a console has no on-screen keyboard, so the player gets a caret they cannot fill.
  `tabIndex = -1` says it to the ENGINE's ring (`IsNavigable` tests `tabIndex >= 0`) while a mouse
  click still focuses it (the focus controller does not consult the ring for a pointer press);
  `focusable = false` would take the pointer away too. The type list mirrors `UIFocusUtils
  .IsEditingText` from the other end (that walks UP from the focused element, this DOWN from a
  layer, so one list cannot serve both).
- **A tab strip is the only way into a tabbed screen, and Unity ships it unreachable.** `Tab`,
  `TabView` and `Tab.tabHeader` are all `focusable = false`, so on Settings the header row and the
  open tab's content are two islands and a pad walks the header forever. Making the header focusable
  joins them, landing where a mouse player would click. `Tab.tabHeader` is public (no reflection;
  `TabHeaderScroll` reaches it for the neighbouring tooltip reason). What a submit on a header means
  belongs to the screen that owns the `TabView`.
