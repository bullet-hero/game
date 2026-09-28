# Editor panels and tabs

**What an author sees is public: `DocsPublic/en/docs/2_editor/7_reference/15_panels.md`** - that page is the source for behaviour, labels and defaults, and a change is not finished until it says so. This file keeps the internals.

Which panel is open, which tab is live, and who arbitrates. `EditorPanelsService` is the arbiter
for every panel in `ViewsUnmanaged/`, `Inspector*/` and `Timelines/`, which is why it is recorded
here rather than inside any one of them.

## `EditorPanelsService`

single source of truth for left/right/bottom panel open state + which tab
  each is on + whether the two full-screen settings screens are up; also computes `PlayData`'s
  loop range (local-object loop vs. whole-level loop) every tick.
  **A right-panel tab is hidden while its own placeholder is showing** (`UpdateRightTabAvailability`,
  polled with the rest): the five inspector tabs are empty independently and often all at once, and a
  tab that costs a click to discover it has nothing is worse than no tab. The condition is read off
  each tab's placeholder element rather than re-derived, so the tab and its content can never
  disagree - the owning view stays the only thing that decides. All five empty hides the `TabView`
  itself behind one "No inspectors" (`right-panel-placeholder`), and a selection that empties the
  *current* tab moves it to the first tab that has something. Tab headers are reached by USS class
  (`unity-tab__header`) since a `Tab`'s header is not inside the `Tab`; a count mismatch there logs
  once and leaves every tab visible rather than guessing. The panel frame it sizes is
  **nested, not a flat row**: `container` is `[main-panel, right-panel]`, `main-panel` is
  `[top-panel, bottom-panel]`, `top-panel` is `[left-panel, container-panel]` - so the bottom panel
  runs under the left one and is narrowed only by the right one, while the left one is shortened by
  the bottom one. The share math is `Utils/PanelLayoutMath`; this service only assigns the results,
  and it assigns them to **`style.flexGrow`, never to `style.width`/`style.height`** - every element
  in the frame is authored `flex-basis: 0` / `min-width: 0` / `min-height: 0` so the ratios are the
  only thing sizing it. Read that file's header comment before touching either side: it covers the
  left panel's rescale and, more importantly, why a percentage cannot be used here (two flex levels
  deep it stops resolving, `bottom-panel` falls back to its content height, and the timelines
  silently draw nothing while their tab headers, buttons and scrollbars all still look fine).
  **A panel is a WIDTH now, not a bool**, and one handle per panel is its whole chrome. There used
  to be two buttons each - a floating arrow while closed, an X inside the panel while open, swapped
  by `display` - and that is exactly what made a swipe impossible: the element a gesture holds on to
  may not stop existing halfway through it. `left-panel-handle`/`right-panel-handle`/
  `bottom-panel-handle` are always present, and four things about them are decisions:
  - **They ride the panel's own edge, and three of them get there differently.** The right handle
    sits at `right: 0` of `top-panel`, which IS where the right panel begins, and the bottom one
    lives in the fixed `timeline-panel` strip, which rides on top of the bottom panel - both track
    the boundary by LAYOUT, with nothing written per frame. Only the left panel's edge is interior
    to `top-panel`, so that one takes `PanelLayoutMath`'s own resolved share as a percentage. The
    two horizontal handles live in `panel-handles`, an inset overlay declared as `top-panel`'s LAST
    child: UI Toolkit has no z-index, so painting over `container-panel` is hierarchy order or
    nothing.
  - **A drag is clamped into `[0, Max]` and a release decides**, both in `Services.Shared`'s `Utils/PanelSwipeMath`
    (pure, `Tests/PanelSwipeMathTests`). **A panel may REST closed or anywhere in [Min, Max], and
    nowhere else**, and **Min IS the panel's ordinary width** - each of the three is the narrowest
    its own layout survives, so anything under it breaks that panel's content rather than making it
    smaller. All nine numbers are authored in `EditorSettings.asset`, Min DUPLICATING the width on
    purpose so an author sees and moves them together; the `flex-grow` values in `EditorScreen.uxml`
    are a reference for whoever opens that file and never the real ones. Duplication is what
    `ShippedRanges_*` exist for - they read the ASSET rather than a fresh instance, since its numbers
    are not the code defaults (the right panel is 40 there against a default of 25), and drift
    between the two is the one failure this leaves: a Min under the width parks a panel narrower
    than its layout survives, a Max under it leaves no legal open width at all. `PanelsGroup` orders
    them on read as a last resort, degrading either case to "no headroom" - which is what the left
    panel is anyway, its width being what the rest of the editor was laid out against.
  - **What lies under Min is therefore the band between closed and open**, not a narrower panel: a
    swipe crosses it freely and may not be left in it, so a release there settles on whichever end
    is NEARER (ties open). One gesture still shuts a panel, and one that got most of the way opens
    it fully instead of collapsing. Above Min the width the author let go at is what stays, and it
    is session state - never written back to the asset.
  - **The arrow's angle is measured against MIN** - not against Max. The panel has two stable
    states, so the arrow has two stable angles: 0° closed, 180° at Min and at every width past it,
    sweeping between them only across that band. A partial angle therefore means a gesture is in
    progress and nothing else; measured against anything wider, a panel resting at Min sat
    half-turned and read as "partly open", which is not a state it has.
  - **A click animates, everything else does not.** `SetPanelOpen` from a keybinding, from Minimize
    All or from a tab auto-opening its panel is instant - the animation narrates the author's own
    gesture, and a panel appearing because a keyframe was selected has no gesture behind it.
  - **The transitions are a type of their own** (`Services.Shared`'s `Utils/PanelSwipeState`, `Services.Shared.Tests`' `PanelSwipeStateTests`)
    because this is where the feature has already gone wrong once and none of it is reachable from
    EditMode inside a service that needs a `VisualElement` to construct. Two traps live there, both
    pinned by tests: **`Dragging` is raised by MOVEMENT, never by the press** (only a swipe is ever
    released, so a flag raised on the press stays up for good after a click - and `Step` refuses to
    animate a panel the finger is holding, so the click set a target nothing walked toward), and
    **the handle OWNS THE POINTER, which is why `BindHandle` removes the Button's `Clickable`**
    (`Services.Shared`'s `Utils/PanelSwipeHandle`). Sharing it with that manipulator broke this twice: it captures on
    pointer-down, so the handle's own second capture made UI Toolkit announce the first as lost - a
    `PointerCaptureOutEvent` one event after the press, correctly read as "someone took this from
    me", after which every move was ignored and a handle could be clicked but never dragged - and it
    releases on pointer-up BEFORE a callback registered after it is reached, so the capture-out
    arrived while the gesture was still being decided. `.btn1` styles `:hover` and `:focus`, both of
    which the element answers by itself, and no `:active`, so removing the manipulator costs nothing.
  - **The handle's own transitions are turned off** (`EditorStyle.uss`' `#container .panel-handle`).
    `.btn1` sets a `transition-duration` and no `transition-property`, which means ALL of them, so
    the handle's `left` and its `rotate` each eased over 0.15s while the panel they describe moved
    that same frame: the handle trailed the panel edge on a click and lagged the finger on a swipe.
    Naming the three colour properties keeps the hover fade. Both are ANIMATED ALREADY, by the
    service, and a second easing on top of an animation is not a slower animation but a wrong one.
  - **A swiped width lives as long as `EditorScope` does** - it is state on this service and nothing
    writes it to disk, so it survives closing and reopening a panel, Minimize All, and loading
    another level, and it is gone when the editor screen is.
