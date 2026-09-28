# Arrow-key navigation

**What an author sees is public: `DocsPublic/en/docs/2_editor/5_workflow/3_speed-and-shortcuts.md`** - that page is the source for behaviour, labels and defaults, and a change is not finished until it says so. This file keeps the internals.

A contract between `ViewsUnmanaged/FrameHierarchyView` and all five timelines, with the cone math
in `Models/`. No single folder owns it, which is why it is recorded here.

## Arrow-key navigation (the hierarchy, and all five timelines)

Two surfaces move their selection with the arrow keys, and they answer two different questions
because their content has two different shapes. Both exist because
`UIFocusUtils.DisableFocusNavigation` covers the whole editor panel: UI Toolkit's own collection
navigation runs on `NavigationMoveEvent`, which that swallows, so every arrow in this screen is
handled by hand.

- **A tree is a list, so the hierarchy navigates like one** (`FrameHierarchyView`, the same four
  moves `RawView` already had, and deliberately the same code shape): up/down walk the VISIBLE rows,
  right unfolds and then steps IN, left folds and then steps OUT. The parent is found by
  **indentation depth**, not by id - TreeView's "no parent" answer is a sentinel, and this tree's
  ids are `ObjectId`s, one of which (`Camera`) is `-1`. A keyboard move goes through the TreeView's
  own notifying `SetSelection`, so it reaches `SelectionService` exactly as a click does.
- **A timeline is a plane, so it navigates by direction** (`Timelines/Utils/TimelineNavigationMath`,
  driven from `BaseTimelineView`): a circle around the selected item's centre, cut into four by its
  diagonals, and the nearest centre inside the pressed cone wins. A diagonal belongs to BOTH cones it
  separates, so nothing is unreachable. Distances are measured in **unzoomed pixels**
  (`ConfigData.pixelsPerFrame`/`laneHeight`), never in frames and lanes: those are different units,
  and zoom scales both axes equally so it cancels out - the same press finds the same item at any
  zoom. Navigating from a multi-selection starts at its LEADING item along the press, so an arrow
  never steps back into the block the author can already see.
- **The base owns the keys, a concrete timeline owns three hooks**: `CollectNavigationItems` (what is
  drawn), `CollectNavigationOrigins` (what is selected) and `NavigateToItem` (put the selection
  there). Each timeline routes the last one into its own domain - objects, keyframes, audio tracks,
  beat segments, Prefab Mode's highlight - and **replaces** rather than toggles: an arrow can never
  mean "and this one too", and landing on something already selected must not clear it.
  `PrefabTimelineView` includes its root row, which selects `Prefab.Root` like any other object.
- **Focus is what routes the arrows, and nothing here is focusable by default - that has to be made
  so explicitly.** This is the bug the feature shipped with and the one thing to remember from this
  section: a UI Toolkit collection view does **not** take keyboard focus from a click, so a
  `KeyDownEvent` handler on a tab's root is simply never on the event's path and every arrow press
  silently does nothing. `RawView` has always made its own rows focusable for exactly this reason;
  `FrameHierarchyView` now does the same in `GetRow`, and `BaseTimelineView` makes its scroll body
  focusable and focuses it on pointer-down. The surface the author last clicked owns the arrows.
- **Focus follows the selected row inside the hierarchy** (`SelectIndex` → `GetRootElementForIndex`
  → `Focus`), because rows are recycled elements: the one holding focus can be scrolled away and
  rebound to another object, taking the keyboard with it. That in turn is why `OnFocusOut` ignores a
  focus move that stays INSIDE the tab - otherwise stepping between rows would clear the very
  highlight the selection still has (`FocusOutEvent.relatedTarget` answers it).
- **The arrows belong to the preview avatar while one exists**
  (`EditorInputRoles.ResolveTimelineNavigation`, the keyboard twin of the pointer rules that table
  already carries): `InputSystem_Actions` binds the arrows to `Move` alongside WASD, and
  `EditorAvatarService` deliberately keeps moving whatever holds focus - one press that walked the
  player across the canvas AND moved the selection on the timeline behind it belongs to neither.
  That is the only reason `BaseTimelineView` takes an `EditorAvatarService` at all; nothing else
  there reads it. The hierarchy and the raw editor carry no such guard, and the difference is
  focus: their arrows only act because the author clicked INTO them, which is a choice the avatar
  cannot be said to have made - a timeline answers on tab visibility alone, so it is the one that
  has to defer.
- **Scrolling follows by the minimum**, not by centring (`BaseTimelineView.ScrollIntoView`): stepping
  through neighbours that are already on screen must not drag the timeline out from under the author.
  `Focus`/`FocusLane` still centre, and still belong to the jumps that mean "go there" (the playhead
  readout, `TryFocusKey`, a scene-click's lane).
