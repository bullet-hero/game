# The editor screen's UI panel cost

**99.4% of the editor screen's UI tree is closed windows, and walking them costs 4.6 ms of main
thread every frame.** The mechanism is in (`View.DetachWhenHidden`) and turned on for every closed
window that is safe to detach (`UI_PANEL_DETACH_ROLLOUT_PLAN_COMPLETED.md`). The docked panels and
tabs need a different fix and are not this plan's - see "What is left" at the end.

**Status:** COMPLETED 2026-10-17. The finding, the mechanism and the rollout landed and are tested.
Not done, and not part of it: virtualizing the docked panels (the timeline half went to
`TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md`) and re-measuring what shipped.

## The finding

`display: none` takes a subtree out of layout and out of drawing, but **not out of the panel** - the
`UpdatePanels` walk (bindings, styles, layout, transform) still goes through every element in it. The
editor keeps 37 closed windows in its tree; they are 18 211 of its 18 318 elements.

Measured by detaching every hidden subtree from the panel and sampling again (Unity 6000.6.0f1, Editor
Play mode, Profiler window open in both halves, medians over 180 frames):

| Editor | attached | detached | |
|---|---|---|---|
| elements | 18 318 (18 211 hidden) | 107 | |
| `UIElementsRuntimeUtilityNative.UpdatePanels()` | 3.978 ms | **0.091 ms** | **-3.89** |
| `UIElementsRuntimeUtilityNative.RenderOffscreenPanels()` | 0.109 ms | 0.093 ms | -0.02 |
| `UIR.DrawChain` | 4.277 ms | 4.039 ms | -0.24 |
| `CPU Main Thread Frame Time` | 8.080 ms | **3.513 ms** | **-4.57** |

| Menu | attached | detached | |
|---|---|---|---|
| elements | 2 329 (2 293 hidden) | 36 | |
| `UpdatePanels` | 0.650 ms | **0.077 ms** | -0.57 |
| `CPU Main Thread Frame Time` | 3.732 ms | 3.357 ms | -0.38 |

The editor with its closed windows detached is **cheaper than the menu with its own still attached**
(3.51 ms against 3.66 ms). The main thread drops by more than `UpdatePanels` alone accounts for, so
the walk is not the only thing the tree size was paying for.

### What this is not

- **Not drawing the UI.** `UIR.DrawChain` barely moves in any comparison. In a raw counter dump it is
  the most expensive line by far (up to 7.5 ms) and reads as "UI Toolkit is drawing" - it is Unity's
  own editor panels, the open Profiler window most of all. What draws OUR panel is
  `RenderOffscreenPanels`, and that costs under a tenth of a millisecond.
- **Not rendering the level.** Playhead on frame 0, selection cleared: BRG instances 587 -> 0 while
  `CPU Main Thread` stayed at 8.48 ms. (That rules out rendering, not simulating - the editor
  simulates while paused.)
- **Not the GPU.** 2.2-3.5 ms against 8.5 ms on the main thread.
- **Not ticks of hidden views.** Every one is guarded on visibility already (`EditorLevelsView.Tick`,
  `SettingsView.Tick`, `StatsOverlayView.Tick`), and `EditorView.Refresh*Status` /
  `EditorPanelsService.AnimatePanels` do not write to an element unless the value changed.

### How it was measured

A throwaway harness (`Assets/Code/Test/TestPanelCost.cs`, removed once it had answered): a
self-installing `MonoBehaviour` that resolved `ScreenPanel` off `RootScope`'s container, held
`ProfilerRecorder`s on the four markers above, and on a key press walked the panel collecting every
top-level element at `resolvedStyle.display == None`, detached them all, sampled 180 frames, and put
them back by the recorded parent and index. Worth rebuilding the same way if these numbers ever need
re-taking; it is not worth keeping in the tree.

## Where detaching breaks

Eight places. The first three are blocking - the harness ignored all of them, which is why it was a
measurement and not a fix.

### 1. `View.IsVisible` starts lying (blocking)

`Assets/Plugins/SimpleUITK/View.cs`:

```csharp
public bool IsVisible => Root.style.display.value == DisplayStyle.Flex;
```

A detached element keeps its `display` at `Flex`, so the property answers "visible". The worst
consequence is inside `ViewManager` itself:

```csharp
private void ShowForce(View view)
{
    if (view.IsVisible) return;   // a detached window is already "visible" -> Show becomes a no-op
    view.ShowManaged();
}
```

A window hidden by detaching would therefore **never open again**.

Readers of the property, every one of which starts acting on a closed window: `EditorPanelsService
:321-322`, `EditorLevelsView:257,324`, `LevelHistoryView:125,142`, `LogView:151`, `RawView:226`,
`LevelsView:167,214`, `HintRouter:93,103`, `ErrorView:108`, `SettingsView:337`, `HintTooltipView:76`,
`LoadingScreenView:87,115`, `StatsOverlayView:112`. Plus `ViewLayerTests:129`.

One place fixes it: let `View` hold its own visibility state (a field written by `ShowImpl`/
`HideImpl`) instead of deriving it from the style. How a view is hidden then stops being part of the
contract.

Separately: `ViewManager.IsVisible(Type)` answers **from the stack**, not from the style, and is safe
- `EditorEscapeService:91-92` uses that one.

### 2. `IsDisplayedInHierarchy()` lies the same way (blocking)

`Assets/Code/Shared/Extensions/UIElementsExtensions.cs:155` walks the parent chain and checks
`display` alone. A detached subtree has a clean chain, so it answers `true`. The method's own XML doc
already records this: "Says nothing about panel attachment - check `panel != null` separately when
that matters".

Readers: `BaseTimelineView:991,1034,1470,1516`, `FrameHierarchyView:709,799,950`,
`InspectorResolvedView:249,277`. All of them use it to decide whether the work is worth doing - and on
a detached subtree they would start doing it, against frozen geometry.

### 3. The scheduler stops ticking (blocking)

`element.schedule` does not run while the element has no panel. And the scheduler is exactly what the
"am I visible again" mechanism is built on:

- `BaseTimelineView:1507` - `_hiddenRetry`, the parent-chain poll;
- `FrameHierarchyView:939` and `InspectorResolvedView:265` - the same;
- `BaseTimelineView:908` - `_focusMarkerFollow`;
- `SyncArrowFromPlayData` with `.Every(...)` in `LevelTimelineView:645`, `LocalTimelineView:868`,
  `AudioTimelineView:496`, `EventsTimelineView:905`;
- `LevelHistoryView:91` - `RefreshTimes`.

Detaching a subtree takes away its only way of learning that it came back. For windows that is
solvable - we perform the reattach ourselves and know the moment - but it means `Show` has to do what
the retry used to.

### 4. `ViewLayer`'s teardown contract

`Assets/Plugins/SimpleUITK/ViewLayer.cs`, in its own header: "TEARDOWN ORDER IS THE WHOLE CONTRACT:
the views are unregistered while their elements are still in the tree... detaching first hands every
one of them a subtree that is no longer parented to a panel."

A window left detached when the screen unloads is the very case that was written against. Everything
detached must be restored before `Dispose`.

### 5. Focus

`EditorPanelsService.TogglePanel` already notes that "UI Toolkit leaves the focused element focused
when it is displayed away", and blurs by hand. Detaching is worse: the `focusController` can hold a
reference to an element that is no longer in the panel. Blurring has to become part of detaching
rather than staying the caller's problem.

### 6. Geometry after reattaching

A reattached element has `NaN` dimensions until the next layout pass. The patterns for that already
exist - `EditorPanelsService.ApplyPendingFocus` (deferred focus) and `BaseTimelineView:1034` (the
`float.IsNaN(contentViewport.layout.width)` guard) - but every newly detachable screen has to honour
them: geometry cannot be read in the same frame as `Show`.

### 7. Sibling order and `AutoSorting`

`ScreenPanel` relies on the order of its two hosts: "AutoSorting brings a shown view to the front of
its OWN parent, so a screen can never rise above the loading indicator or the error window while the
two hosts are siblings in this order." Restoring by the recorded index preserves the order, but how
`AutoSorting` behaves on a reattached element needs checking on its own.

### 8. USS transitions

Reattaching runs styling again, so a transition declared on the element may play when the window
opens. Cosmetic, but visible.

## What is done

- **`View` holds its own visibility** (`SimpleUITK/View.cs`). `IsVisible` is a field seeded from the
  same inline style it used to read back, so a view authored hidden in UXML still starts hidden and
  nothing downstream changed - but the answer no longer depends on HOW the view was hidden, which is
  what (1) above required.
- **Show and hide run through `ApplyShow`/`ApplyHide`**, not through `ShowImpl`/`HideImpl` directly.
  Those two are virtual and overridden across the project, and an override may forget its `base`
  call, so anything that must happen for every view cannot live in the base implementation. Attach
  happens BEFORE `ShowImpl` and detach AFTER `HideImpl`, which is the order `ViewLayer` states.
- **`Dispose` reattaches first**, satisfying (4) by construction rather than by a rule somebody has to
  remember.
- **`Initialize` detaches a view authored hidden**, which is the one detach such a view would
  otherwise never get: `ViewManager`'s `HideViewOnRegistry` pass declines the moment it reads
  `IsVisible` as false.
- **`ViewManager.InternalShow` moved `BringToFront` to after the show.** While detached a subtree has
  no parent, so AutoSorting had nothing to reorder within and silently did nothing - the window came
  back at its old sibling index instead of on top. That was risk (7), and it was real.
- **THE MASS IS BUILT AT RUNTIME, NOT AUTHORED, and that is what the first pass got wrong.**
  `EditorScreen.uxml` holds 1 413 elements in all, only 378 of them in hidden subtrees - against
  18 211 hidden elements measured at runtime. Everything else is built by code: list rows, timeline
  clips, the Keybindings rows built from the catalog, the resource lists. So picking windows out of
  the UXML by eye picks up about 2% of the cost, which is why opting ten of them in changed nothing
  anyone could feel.
  **The single biggest one is `SettingsView`** - registered on the ROOT container, so it is closed on
  every screen including the menu, where 2 293 of the 2 329 elements are it and what it holds. It is
  worth more on its own than every editor window put together.
- **Three screens opted in beside the windows**: `SettingsView` (root), `EditorSettingsView`,
  `LevelSettingsView`. All three are managed views, so `ViewManager` hides them and the detach runs
  off that; none uses `element.schedule` or reads geometry when shown.
- **Fifty-seven views opted in** (`grep "DetachWhenHidden => true"` outside the tests is the list):
  - the first pass, beside the three screens: `LogView`, `GeneratorsView`, `ClipboardView`,
    `InteropReportView`, `SearchPaletteView`, `ExpansionMaskView`, `ResourceDeleteConfirmView`,
    `SearchPickerView`, `ThemeRefSelectorView`, `CurveEditorView`, `GradientEditorView`,
    `StringLocalizedEditorView`. Each was checked against (3) and (6): none uses
    `element.schedule`, none reads `resolvedStyle`, `worldBound` or `layout` when shown.
  - `UI_PANEL_DETACH_ROLLOUT_PLAN_COMPLETED.md` added the rest: `BeatWindowView`; the root overlays
    `ErrorView`, `QuickSetupView`, `DangerousActionView`, `LevelDeleteView`, `StorageConsentView`,
    `TutorialOfferView`, `UpdateRequiredView`, `HintWindowView`, `StatsOverlayView`; the resource
    editors `ShapeEditorView`, `ThemeEditorView`, `EffectEditorView`; `UnsavedChangesView`; every
    view `LevelSettingsView` adopts except `LevelResourceConflictView`; and `EditorLevelsView`,
    `EditorCreateLevelView`, `LibraryView`, `CopyLevelView` under `EditorSettingsView`.
  - The three places a detached view misbehaved were fixed first: `View.HostPanel` answers for a
    detached view (`ErrorView` asks it), `BaseTimelineView.IsOnScreen` checks the panel where a
    guard runs outside the scheduler, and `ColorWheelView.FlushPendingCommit` commits a slider
    settle before the Beat window hides.
- **Pinned by `Services.Shared.Tests`' `ViewDetachTests`** - fourteen cases, including the
  sibling-index restore, the stale-index clamp, the reattach before `DisposeImpl`, the managed
  show-after-hide that the old style-derived `IsVisible` turned into a no-op, the stack order, and
  `HostPanel` both attached and detached.

## What is left

- **The rollout is `UI_PANEL_DETACH_ROLLOUT_PLAN_COMPLETED.md`; what it deliberately skipped is
  listed there** (`CommunityView`, the resource conflict views, the menu/game/sandbox screens).
- **`beat-view` is opted in now**, via `IsOnScreen` and `FlushPendingCommit`. `beat-strip` -
  `BeatTimelineView`, a `BaseTimelineView` with the `_visibilityPoll` parent-chain poll and no
  `.Every(...)` arrow sync of its own - lives inside it (`EditorScreen.uxml`). The poll pauses while
  the window is out and resumes on attach, which the timeline's visibility latch already handles.
- **The docked panels and tabs** (hierarchy, inspector, timelines) stay as they are: they rest on
  `_visibilityPoll` and `IsDisplayedInHierarchy`, and the fix for them is virtualization, not
  detaching.
- **The hidden TABS, which are probably what is left of the mass.** An inspector has six tabs and a
  timeline five, one visible in each, and every hidden timeline tab holds a clip per object of the
  level. Those are hidden by `TabView` writing `display`, not by `View.Hide`, so nothing here reaches
  them - and each one rests on `_visibilityPoll` besides. This is the virtualization job, and it is
  where the next measurement should look first. The timeline tabs were taken by
  `TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md` (a hidden timeline gives its pooled clips up); the
  hierarchy and the inspector tabs are untouched.
- **A measurement of what shipped.** The 4.6 ms figure comes from detaching EVERY hidden subtree,
  including the tabs; the windows and the three screens are a part of that, not all of it. Nothing
  has been measured since.
  **The element count is no longer a throwaway harness** - `Services.Root`'s `PanelCensusService`
  reports it permanently as the `BH.UI.Elements` / `BH.UI.HiddenElements` / `BH.UI.DetachedViews`
  profiler counters and in
  the overlay's profiling block. See `Docs/PROFILING.md`; that is the number to watch here.

The menu numbers say this is worth continuing, not only in the editor: 2 293 of its 2 329 elements
are closed windows too, and they cost 0.57 ms of a 3.7 ms frame.

## Side finding

`Assets/Code/Services/Root/Services/UINavigationService.cs` has `LogLayerChanges`,
`LogDeclinedSubmits` and `LogMoves` all on. The last one's comment says "Temporary: it is on to settle
one open report and comes off with it", and `LogMove` calls `CountNavigable` twice per invocation,
each of which allocates a `List` and scans a container. It does not run per frame (only on a
directional press), so it is unrelated to the cost measured here. If that report is closed, the flags
should come off.
