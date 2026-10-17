# Timeline rendering cost with ~1000 objects

**Status:** COMPLETED (opened and executed 2026-09-20). **Verification outstanding:** the frame-time
re-measurement (Step 5) has not been taken - it needs Play mode, which is the author's to give, and
the manual checks at the end are undone. Every code step landed and the suite is green: 1844 passed,
0 failed, 12.03 s (EditMode, `Services.GameEditor.Tests` + `Shared.Tests`, `1_very_easy` …
`4_hard`).

## What landed, and what is not proved

- **Steps 1-4 and 6 landed in full.** The alpha decision, `TimelineOcclusion`, the pool's cap and
  `ReleaseAll` on a hidden timeline are all in, tested and documented.
- **Steps 0 and 5 did not run.** Step 0 was skipped on the author's call; Step 5 needs the same Play
  mode session. So **nothing here has been shown to make the editor faster** - the mechanism is
  measured (`UI_PANEL_COST_PLAN_COMPLETED.md`), this particular fix to it is not. No
  `Docs/Issues/TIMELINE_COST_HISTORY.md` was written, because there are no numbers to protect yet.
- **Two things came out differently from the plan**, both recorded in place below: the cover test is
  the conservative reading (a shared edge alone does not count, so what is culled is exact duplicates
  and clips paved over by narrower ones), and `SelectionTintTests` already pinned the old alpha rule
  and moved with the decision.
- **One defect was found by the suite hanging rather than failing.** `DetachAllFree` looped forever
  on a pool whose elements were never parented, because `Detach` handed the element back to the very
  stack the loop was draining. `TryDetach` answers `false` now and the caller decides where the
  element goes; the test that caught it is
  `TimelineElementPoolTests.APoolWhoseElementsWereNeverParented_SurvivesTheCap`.

Takes the last open Hard item of `Docs/Plans/FIXES_4_PLAN.md`. It is the continuation
`Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md` names in its own "What is left": *"the hidden TABS, which are
probably what is left of the mass... This is the virtualization job, and it is where the next
measurement should look first."*

## Goal

Unfolding every object of a ~1000-object level leaves the editor at its vsync frame time, and
folding back leaves nothing behind - no element survives in the panel once it is no longer drawn.

The reported symptom: unfolding everything costs a 1-2 s hitch and then 40-45 ms frames; folding
back leaves 9 ms frames where the editor had been holding a steady 4 ms.

## Context

Two separate causes, and they are fixed separately.

**1. Too many clips need a real `VisualElement`.** `TimelineItemsDrawer.NeedsElement` already pushes
everything under 8 px wide into `TimelineItemsMesh`, so what is left is clips wide enough to read -
and on a level whose objects collapse onto a handful of effective layers, most of those sit on the
same lane **on top of each other**. A clip that is entirely behind another clip costs a style
resolution, a layout entry, a clipping context and a draw range, every frame, to render nothing.

**2. A released element never leaves the panel.** `Assets/Code/Shared/Collections/TimelineElementPool.cs`
states as its central invariant that an element is added to the hierarchy exactly once and never
removed - "release" is `display: none`. `UI_PANEL_COST_PLAN_COMPLETED.md` measured what that costs:
`display: none` takes a subtree out of layout and out of drawing but **not out of the panel**, and
the `UpdatePanels` walk still visits it. 18 211 hidden elements were worth 3.98 ms of `UpdatePanels`
and 4.57 ms of main thread. The pool has no cap and never shrinks, so one unfold pays for the rest
of the session. `BaseTimelineView.Redraw` compounds it: a hidden tab returns early
(`Root.IsDisplayedInHierarchy()`, `BaseTimelineView.cs:2081`) and therefore keeps every element it
last rented, at `display: Flex`, in the panel forever.

### Decisions already taken by the author

- **Occlusion, per lane.** A clip fully covered by another clip drawn above it is not drawn at all.
- **Alpha is dropped as a feature for timeline items.** Every item tint is forced opaque, so
  occlusion needs no per-item transparency test. This is a deliberate visual change, not a
  side effect - see Step 1.
- **The pool keeps a cap and detaches the overflow**, rather than detaching on every release.
- **A hidden timeline releases everything and the pool shrinks**, rather than holding its last draw.
- **Measurement is the existing `BH.UI.*` counters**, not a new throwaway harness.

### What must not break

- **Hit testing is a point query against the segment tree, never an element pick**
  (`TimelineItemsDrawer.TryResolveItemAt`). Nothing in this plan may make a culled clip unclickable:
  culling removes a drawn thing, never an indexed one.
- **A selected clip is always a real element** - that is what lets the mesh have no notion of
  selection and what keeps a drag preview writing to something that exists.
- **A gesture in flight owns its elements** (`TimelineItemsDrawer.IsGestured`). The release pass
  already spares them; the occlusion pass and the hidden-release path must too.
- **`Draw` must stay idempotent** (`ITimelineDrawer`'s own contract): no incremental assumption
  about what the previous draw left behind.
- **Rule 2**: no step here commits anything.

## Files

Modified:

- `Assets/Code/Shared/Collections/TimelineElementPool.cs`
- `Assets/Code/Shared/Tests/TimelineElementPoolTests.cs`
- `Assets/Code/Services/GameEditor/Timelines/Utils/ITimelineDrawer.cs`
- `Assets/Code/Services/GameEditor/Timelines/Utils/SelectionTint.cs`
- `Assets/Code/Services/GameEditor/Timelines/Utils/TimelineCollapseTint.cs`
- `Assets/Code/Services/GameEditor/Timelines/Drawers/TimelineItemsDrawer.cs`
- `Assets/Code/Services/GameEditor/Timelines/Drawers/BeatGridDrawer.cs`
- `Assets/Code/Services/GameEditor/Timelines/Drawers/FrameLinesDrawer.cs`
- `Assets/Code/Services/GameEditor/Timelines/Drawers/FrameTextDrawer.cs`
- `Assets/Code/Services/GameEditor/Timelines/Drawers/LaneLinesDrawer.cs`
- `Assets/Code/Services/GameEditor/Timelines/Drawers/LaneTextDrawer.cs`
- `Assets/Code/Services/GameEditor/Timelines/Drawers/MarkersDrawer.cs`
- `Assets/Code/Services/GameEditor/Timelines/BaseTimelineView.cs`
- `Assets/Settings/GameEditor/EditorSettings.asset` (one colour field - Step 1.4, through the Editor)
- `Assets/Code/Services/GameEditor/Timelines/CLAUDE.md`
- `Assets/Code/Services/GameEditor/Timelines/Drawers/CLAUDE.md`
- `Docs/Plans/FIXES_4_PLAN.md` (tick the item)
- `CHANGELOG.md`

Created:

- `Assets/Code/Services/GameEditor/Timelines/Utils/TimelineOcclusion.cs`
- `Assets/Code/Services/GameEditor/Tests/TimelineOcclusionTests.cs`
- `Docs/Issues/TIMELINE_COST_HISTORY.md` (Step 5, only once numbers exist)

No new assembly, so Rule 5 does not fire: `Shared.Tests` and `Services.GameEditor.Tests` both
already exist.

---

## Step 0 - Baseline, before touching anything

> **Skipped on the author's call (2026-09-20).** The baseline is the report in `FIXES_4_PLAN.md`
> itself - 40-45 ms frames unfolded, 9 ms folded back, against a steady 4 ms (vsync) - and Step 5
> measures only the "after". The procedure below stands for whoever wants the counters on a clean
> tree; it needs Play mode, which is the author's to give.

The numbers this plan is judged by. Do not skip it: without a baseline Step 5 has nothing to compare
against, and the 40-45 / 9 / 4 ms figures in `FIXES_4_PLAN.md` were read off a frame counter, not
off the profiler.

1. Unity Editor, Play mode, editor screen. Turn on `UserSettings.Interface.StatsProfiling` - the
   census walk is gated on it (`Docs/PROFILING.md`, "The flag gates the walk, not the label").
2. Load a level with roughly a thousand objects. The bot corpus (`TestLevels/BotCorpus`) holds real
   candidates.
3. Read `BH.UI.Elements`, `BH.UI.HiddenElements`, `BH.UI.DetachedViews` through
   `manage_profiler` / `get_counters`, plus the `BH.TimelineRedraw` marker and
   `CPU Main Thread Frame Time`, in **four** states, medians over ~180 frames each:
   - everything folded, Level tab selected;
   - everything unfolded, Level tab selected;
   - folded back again, Level tab selected;
   - switched to another bottom-panel tab after the unfold.
4. Write the four rows into a `## Baseline` section at the end of THIS file. Editor Play mode
   numbers are systematically inflated (`Docs/PROFILING.md`) - that is fine, both sides of the
   comparison are inflated the same way. Record the Unity version and that it is Editor Play mode.

**Checkable:** this file has a `## Baseline` table with four rows and no empty cells.

---

## Step 1 - Every timeline item tint is opaque

Occlusion is only sound if an item that covers another actually hides it. The author's call is that
alpha means nothing on a timeline item, so it is removed rather than tested for.

### 1.1 One choke point in the drawer

`TimelineItemsDrawer` reads `_source.GetItemTint(id)` in two places - the mesh path (`AddQuad`) and
the element tint pass. Replace both with one private helper:

```csharp
// ALPHA IS NOT A FEATURE OF A TIMELINE ITEM. A half-transparent clip lets whatever is behind it
// show through, which on a lane holding a thousand overlapping clips is not a colour anyone
// authored - and it is what would make TimelineOcclusion unsound, since a covering clip would
// stop hiding the one underneath. Every source's tint is taken for its RGB and drawn opaque.

/// <summary> The tint to draw item <paramref name="id"/> with, always fully opaque. </summary>
private Color? ResolveTint(int id)
{
    var tint = _source.GetItemTint(id);
    if (!tint.HasValue) return null;

    var color = tint.Value;
    color.a = 1f;
    return color;
}
```

Both call sites go through it. Nothing else in the drawer changes here.

### 1.2 `SelectionTint.Invert`

Read the file first. Whatever it does to RGB, make it return `a = 1f` explicitly rather than
carrying the input's alpha through. One line plus a short trailing comment.

### 1.3 `TimelineCollapseTint.Warm`

It currently ends with `mixed.a = baseColor.a;` and its doc comment claims *"a clip's opacity says
what kind of row it is, and a fold must not repaint it"*. That claim is now false. Set `a = 1f` and
rewrite the `<summary>` to say the cast keeps the base colour's hue and is always opaque. Leave the
two biases and the `Ordinary` / `Fold` constants exactly as they are.

### 1.4 `EditorSettings.asset` - `_prefabItemTintColor`

The asset currently holds `{r: 0.55, g: 0.35, b: 0.85, a: 0.85}`
(`Assets/Settings/GameEditor/EditorSettings.asset:181`). Forcing alpha to 1 in code makes a prefab
clip read noticeably more saturated than it does today, because today it composites 15% of the
timeline background through itself.

**This is a mutation of a serialized asset behind a live Editor - ask the author before doing it,
and do it through the Editor, never by writing the YAML** (`.claude/rules/unity-assets.md`: a write
to a `.asset` while Unity runs is undone by the next `SaveAssets`). The change is one field:

```
_prefabItemTintColor: {r: 0.4893, g: 0.3193, b: 0.7449, a: 1}
```

Those RGB values are the exact composite of the current colour over `--color-background3`
(`rgb(37, 37, 38)`), i.e. the closest opaque match to what a prefab clip looks like today on an
ordinary lane. It is a *starting point* - the clip actually composites over the timeline's own
content background, not over `--color-background3`, so show the author the result and let them
re-pick if it reads wrong. **Report the edit explicitly** whichever value lands.

If the author declines the asset edit, the code change still stands: the drawer forces opacity and
the asset's alpha simply stops being read.

### 1.5 Tests

`TimelineCollapseTint` has no fixture of its own; do not create one for a two-line change, the
occlusion fixture in Step 2 is where the test budget goes.

**`SelectionTintTests` does exist and pins the old rule** - `Invert_NeverTouchesAlpha` (two cases)
and the alpha half of `Invert_OutsideTheBand_IsItsOwnInverse`. Both have to move with the decision:
the first becomes "always answers opaque", the second keeps its round trip on an opaque source.

**Checkable:** `grep -n "\.a = " ` over the three files shows every tint path ending at `1f`; the
editor draws prefab clips and folded clips with no visible background bleeding through.

---

## Step 2 - Deterministic z-order and per-lane occlusion

### 2.1 Why an order has to be defined first

Today the z-order of clip elements is their sibling order in `timeline-items-layer`, which is pool
rental order - effectively arbitrary, and unstable across sessions. Two clips on one lane overlap
and *something* wins; nothing says what. Culling requires naming the winner, so this step makes the
order a rule. **That is a visible change**: the clip on top of a pile may not be the one that was on
top before. It was never specified, so this is a specification, not a regression - say so in the
`Drawers/CLAUDE.md` note at Step 6.

**The order, bottom to top, within one lane:**

1. wider clip first (a long clip lies under a short one, so a small clip inside a big one is never
   the thing that gets hidden);
2. then smaller `LeftPx` first;
3. then smaller `Id` first;
4. **pinned items always on top of everything else on their lane**, in the same relative order.
   Pinned = selected, or part of the gesture in flight (`IsGestured`).

Elements are never reordered in the hierarchy to achieve this - reordering hundreds of children per
`Draw` costs more than it saves. The order exists so that the *cull decision* is deterministic, and
a culled clip draws nothing at all, so the region it occupied has exactly one drawn clip left in it
and the arbitrary sibling order no longer decides anything there. Survivors that merely *partially*
overlap keep the arbitrary order they have today.

### 2.2 Two z-classes, not one

`timeline-items-mesh-layer` is registered before `timeline-items-layer`, so **every mesh quad is
below every element**. Occlusion must respect that:

- an element may be culled only by elements above it;
- a mesh quad may be culled by any surviving element, or by a mesh quad above it.

### 2.3 Which items may occlude, and which may be culled

- A **point** item (`IsPoint(id)`) is an icon with a transparent background image. It occludes
  nothing and is never culled.
- A drawer with an item **content slot** (`_onItemContentRefresh != null` - `AudioTimelineView`,
  which paints waveforms) skips the occlusion pass entirely. It has two lanes and nothing to gain.
- A **pinned** item is never culled.
- Everything else both occludes and may be culled.

### 2.4 Corner clearance

A clip element rounds its container by `--radius-small` (4 px), so its four corners are not filled.
A clip strictly inside another would show through those corner arcs. A clip with the *same* edge as
its occluder has its own arc in exactly the same place, so nothing shows through there.

That gives the containment test, per edge, with `CornerClearancePx = 4f`:

```
occluder covers [l, r]  ⟺  (occL == l  ||  occL + 4 <= l)
                       &&  (occR == r  ||  occR - 4 >= r)
```

Vertically every item on a lane has the same top and the same height, so the vertical arcs always
align and the vertical axis needs no clearance at all.

**The implemented rule is the conservative reading of that**, and it culls less than a perfect test
would rather than more - a missed cull costs one element, a wrong one loses a pixel the author
authored. Exactly two things count as complete cover:

1. an occluder above with the **exact same span** - its arcs land in exactly the same places, so
   there is nothing to show through;
2. the candidate lying inside the merged **solid interiors** of the occluders above it, each
   contributing `[LeftPx + CornerClearancePx, RightPx - CornerClearancePx]`, merged into a sorted
   disjoint `List<(float From, float To)>`.

A shared edge alone is therefore **not** enough (`[10, 20]` under `[10, 40]` is not culled), and
since a wider clip sorts BELOW a narrower one, a single occluder can never cover a wider candidate:
everything culled is either an exact duplicate or a clip paved over by several narrower ones.

### 2.5 `Utils/TimelineOcclusion.cs`

```csharp
/// <summary> One item as the occlusion sweep sees it: a lane, a pixel span, and which of the two
/// z-classes it is drawn in. </summary>
public struct TimelineOcclusionItem
{
    public int Id;
    public int Lane;
    public float LeftPx;
    public float RightPx;

    /// <summary> Drawn in the element layer (above every mesh quad). </summary>
    public bool IsElement;

    /// <summary> Selected or part of the gesture in flight: always on top, never culled. </summary>
    public bool Pinned;

    /// <summary> Fills its whole rect opaquely, so it can hide what is under it. False for a
    /// point marker, whose icon is mostly transparent. </summary>
    public bool Occludes;
}

public static class TimelineOcclusion
{
    /// <summary> The corner radius a clip's container rounds by (`--radius-small`). </summary>
    public const float CornerClearancePx = 4f;

    /// <summary> Sorts <paramref name="items"/> into draw order (bottom to top, lanes grouped) and
    /// fills <paramref name="culled"/> with the ids that nothing would show. Both collections are
    /// the caller's, reused between draws. </summary>
    public static void Cull(List<TimelineOcclusionItem> items, HashSet<int> culled);
}
```

Pure, static, no UI Toolkit types - which is what makes it testable without a panel. It lives in
`Timelines/Utils/` beside `TimelineItemGeometry` and `TimelineSnapMath`, the two other pieces of
maths pulled out of this drawer for the same reason.

### 2.6 Wiring it into `TimelineItemsDrawer.Draw`

Between the `_visible` build (section 2 of the existing method) and the per-id draw loop (section 3):

1. Fill a reusable `List<TimelineOcclusionItem> _occlusionBuffer` field - **a field, not a local**,
   for the reason `BaseTimelineView._rebuildBuffer` is one. One entry per visible id, with
   `LeftPx`/`RightPx` from the same `TimelineItemGeometry.ResolveWidthPx`/`ResolveLeftPx` calls the
   draw loop makes (hoist them so they are computed once, not twice).
2. `IsElement` = the existing `NeedsElement(id, isPoint, widthPx)`.
3. `Pinned` = `_selectedIds.Contains(id) || IsGestured(id)`.
4. `Occludes` = `!isPoint`.
5. `TimelineOcclusion.Cull(_occlusionBuffer, _culled)` into a reusable `HashSet<int> _culled` field.
6. The draw loop then iterates `_occlusionBuffer` **in the order the sweep left it** instead of
   iterating `_visible` - a `HashSet` has no order, and the mesh's quad order is now meaningful.
   `continue` on any id in `_culled`.
7. The release pass is unchanged: a culled id is not in `_needElement`, so whatever element it had
   goes back to the pool on the same `Draw`.

Skip steps 1-6 entirely (draw exactly as today, from `_occlusionBuffer` without culling) when
`_onItemContentRefresh != null`.

### 2.7 Tests - `Assets/Code/Services/GameEditor/Tests/TimelineOcclusionTests.cs`

Three attributes on every case (`.claude/rules/tests.md`), `Metadata.Category.VeryEasy` for the pure
ones and `Easy` where a case builds a few dozen items. Cases to pin:

- **identical spans**: ten items with the same `[l, r]` on one lane → nine culled, the survivor is
  the one the order puts on top;
- **paved by narrower clips above**: `[20, 80]` under `[0, 55]` + `[45, 100]` → culled (the two
  solid interiors merge across it);
- **paved with a gap**: `[20, 80]` under `[0, 40]` + `[60, 100]` → NOT culled;
- **one narrower occluder culls nothing** - it sorts above, and it cannot contain what is wider;
- **almost identical is not identical**: `[10, 90]` under `[10, 89.5]` → NOT culled;
- **an occluder narrower than its own two corners covers nothing**;
- **a pinned item is never culled**, even with an identical span above it;
- **a pinned item sorts to the top of its lane**;
- **a point neither occludes nor is culled**;
- **a mesh item is culled by an element**, and **an element is never culled by a mesh item**;
- **lanes are independent**: an occluder on lane 3 culls nothing on lane 4;
- **order is total and stable**: the same input in a different insertion order sorts identically;
- **an empty input is not an error**, and the culled set is always cleared.

**Checkable:** the fixture runs green; `TimelineOcclusion` has no `using UnityEngine.UIElements`.

---

## Step 3 - The pool caps what it keeps in the hierarchy

`Assets/Code/Shared/Collections/TimelineElementPool.cs`. Its header currently states the
never-remove invariant as the key principle; that statement is now half of the truth and must be
rewritten, not merely amended.

### 3.1 New shape

```csharp
public TimelineElementPool(Func<T> create, int warmupCount = 0, int maxAttachedFree = 0)
```

- `maxAttachedFree <= 0` → `Math.Max(warmupCount, DefaultMaxAttachedFree)` with
  `DefaultMaxAttachedFree = 32`.
- Two stacks: `_attachedFree` (released, `display: none`, still in the tree) and `_detachedFree`
  (released and removed from the tree).
- `Rent()`: pop `_attachedFree` if any; else pop `_detachedFree` and `_container.Add(element)`;
  else `CreateNew()`. Then `display = Flex` as today.
- `Release(element)`: `display = None`; push to `_attachedFree` while it is under the cap, otherwise
  detach.
- `Detach(element)`: `_container ??= element.parent`; if `_container` is still null, keep the
  element attached and push it to `_attachedFree` (it was never in a tree, so there is nothing to
  gain); otherwise `element.RemoveFromHierarchy()` and push to `_detachedFree`.
- `public void DetachAllFree()`: drains `_attachedFree` through `Detach`. Step 4's entry point.
- `FreeCount` keeps meaning "free, either way" - `_attachedFree.Count + _detachedFree.Count` - so
  no existing reader changes meaning. Add `AttachedFreeCount` and `DetachedFreeCount` beside it.

The factory keeps adding the element to the view's container, exactly as today; `_container` is
learned from the first element that passes through `Detach`.

### 3.2 The header comment

Rewrite it in English (the file is currently Russian - Rule 3: in-repo text is English). It has to
carry three things: that `display` toggling is still the cheap path and stays the default; that
`display: none` does **not** take an element out of `UpdatePanels`, with the `UI_PANEL_COST_PLAN_COMPLETED.md`
numbers as the reason a cap exists at all; and that re-attaching costs one `Add` paid only by a peak
that exceeded the cap.

### 3.3 Call sites

Seven drawers construct pools. Each passes `_config.warmupCount` today; leave that and let the cap
default from it, **except** `LaneLinesDrawer`'s accent-only pool, which passes `1` and would get a
cap of 32 from the floor - that is fine and needs no special case. Do not add a `maxAttachedFree`
field to the serialized `Config` struct: a new field on `EditorSettings.asset` reads back as `0` out
of the existing asset, which here would mean "derive the default" - harmless, but it buys nothing
that a constant does not.

### 3.4 `Assets/Code/Shared/Tests/TimelineElementPoolTests.cs`

Existing cases must keep passing. Add:

- releasing past the cap detaches: `element.parent == null` and `DetachedFreeCount` grows;
- a detached element comes back **into the same container** on `Rent`;
- `TotalCreated` does not grow when a rent is served from `_detachedFree`;
- `DetachAllFree()` empties `_attachedFree` and leaves nothing parented;
- a pool whose elements were never parented (a factory that does not add) never throws.

---

## Step 4 - A hidden timeline releases everything

### 4.1 `ITimelineDrawer`

Add a default-implemented member - the interface already uses one
(`ITimelineItemsSource.GetItemTint`), so the pattern is established:

```csharp
/// <summary> Give up every element this drawer currently holds, and let its pools shed what they
/// keep in the panel. Called when the timeline stops being visible: a hidden subtree is skipped by
/// layout and by drawing, but NOT by UI Toolkit's own per-frame panel walk, so a tab switched away
/// from went on costing exactly what it cost while it was open. The next Draw rebuilds from
/// nothing, which the idempotence contract above already requires. </summary>
void ReleaseAll() { }
```

Implement it in every drawer that owns a pool: release each active element, clear the active
bookkeeping, call `DetachAllFree()` on every pool it owns (`MarkersDrawer` and `LaneTextDrawer` own
two each). `TimelineItemsDrawer.ReleaseAll` additionally:

- returns immediately if `_dragging` - a gesture owns its elements;
- clears `_active`, `_needElement`, `_visible` and `_culled`;
- calls `_mesh.BeginFrame(); _mesh.EndFrame();` so the mesh layer drops its quads too;
- resets `_lastFrameWidth = -1f` and `_lastSourceVersion = -1`, so the next `Draw` rewrites width,
  height and text on everything it rents rather than trusting a diff taken against a discarded
  state. `_selectedIds` is NOT cleared - it is selection, not geometry.

### 4.2 `BaseTimelineView` - a poll that latches both directions

Today `_hiddenRetry` only starts after a `Redraw` was attempted while hidden, and stops as soon as
the view is visible. So nothing observes the transition *into* hidden - and with the editor paused
nothing marks the view dirty either, which is exactly the state the author reported (9 ms frames
after folding back).

Make it one always-running poll, at the existing `HiddenRetryIntervalMs` (200 ms):

- start it in `InitializeImpl`, alongside the rest of the scheduled work;
- hold `private bool _wasVisible` and act only on a change;
- became **hidden** → `foreach (var d in _drawers) d.ReleaseAll();` then `_redrawMissed = true`;
- became **visible** → exactly what `CheckBecameVisible` does after its guard today (pending
  reveal, then the redraw), unchanged;
- `Redraw`'s early return for a hidden view stays as it is, `_redrawMissed` included;
- `StartHiddenRetry` / `StopHiddenRetry` disappear; the poll is stopped in `Dispose` only.

Six timelines polling a parent chain five times a second is nothing measurable, and it is the only
signal that works for all four ways a timeline goes away: an unselected tab, a collapsed bottom
panel, a closed Beat window, and a screen unload.

**Checkable:** switch the bottom panel to another tab with a thousand clips drawn, and
`BH.UI.Elements` drops within 200 ms; switch back and the timeline draws correctly with no missing
clips and no stale labels.

---

## Step 5 - Re-measure and record

Repeat Step 0's four states exactly, on the same level, same Editor session shape. Append the
results beside the baseline in this file.

If the numbers hold up, lift both tables into a new `Docs/Issues/TIMELINE_COST_HISTORY.md` - that is
what `Docs/Plans/README.md` asks for: *"If the work produced measurements worth protecting from
being re-run, those go into an `Issues/*_HISTORY.md`, and the plan links to it."* Follow
`Docs/Issues/README.md` for the status line and the scope line. Link it from
`Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md`'s "What is left" (the hidden-tabs bullet) and from this plan.

If a number does **not** move - most plausibly because the 40-45 ms is dominated by something this
plan never touched - **stop and say so** rather than improvising a third fix. That is the failure
the plan/execute split exists to catch.

---

## Step 6 - Documentation

1. `Timelines/Drawers/CLAUDE.md`, in "Drawing a lot of clips": add the occlusion rule, the two
   z-classes, the corner-clearance number and why alpha was dropped from item tints. Correct the
   sentence that says a pooled element is only ever `display`-toggled.
2. `Timelines/CLAUDE.md`, in the per-frame-visibility bullet at the end of "Timelines/Utils/": the
   poll now latches both ways and a hidden timeline gives its elements up.
3. `Assets/Code/Shared/CLAUDE.md` if it documents `TimelineElementPool` - check and update the cap
   there rather than leaving two descriptions of one type.
4. `Docs/Plans/FIXES_4_PLAN.md`: tick the item, with the one-line italic cause note the other
   closed items in that file carry.
5. `CHANGELOG.md` - the client's. Use the `changelog` skill; do not hand-write the entry.
6. Rename this file to `TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md`.

---

## Verification

Per `Docs/TESTING.md`, this is a **Pinpoint assemblies** run: the two assemblies this plan writes
into, minus `5_extreme`.

- `Services.GameEditor.Tests` - `TimelineOcclusionTests` is new; `TimelineCollapseRulesTests`,
  `TimelineItemGeometryTests`, `TimelineSnapMathTests` must not move.
- `Shared.Tests` - `TimelineElementPoolTests`, extended.

Report the real totals from `run_tests`; if the total did not move after adding a fixture, the
assembly did not recompile (see `Docs/TROUBLESHOOTING.md` and the Bee log note in the root
`CLAUDE.md`).

### By hand - what the suite cannot answer

Editor screen, a ~1000-object level, Play mode:

1. **Folded → unfolded → folded.** Frame time returns to what it was before the unfold; the hitch
   on unfolding is smaller. Watch `BH.UI.Elements` in the stats overlay's profiling block.
2. **Overlapping clips still read correctly.** Pick a lane with a pile of clips on it: the topmost
   clip is drawn whole, with its label and its border; nothing flickers between two clips as you
   pan or zoom; a clip that pokes out from under another still shows the part that pokes out.
3. **A click still hits what it looks like it hits.** Click a culled region: the clip that is drawn
   there is the one that gets selected, and the pick cycle (repeated clicks at one point) still
   walks the whole stack including culled clips - hit testing is index-driven and unchanged.
4. **Selection survives culling.** Select a clip buried in a pile: it comes to the top, gets its
   border, and stays drawn.
5. **Drag a clip out of a pile.** It must not disappear mid-gesture (the `IsGestured` path), and
   must not blink back to its model position.
6. **Tab away and back** with the Level timeline dense: no missing clips, no clip with the wrong
   label, no clip stuck at the wrong width after returning.
7. **Prefab clips and folded clips** are the colours the author expects now that they are opaque.
8. **The Beat window's strip** (not in the TabView) still draws after being closed and reopened -
   it is the one `BaseTimelineView` whose visibility is a window, not a tab.
9. **Audio timeline** is untouched: waveforms still paint, since it skips occlusion entirely.

## Out of scope

- **`FrameHierarchyView`** and the rest of the docked panels. They have the same disease and
  `UI_PANEL_COST_PLAN_COMPLETED.md` already names them; this plan is the timeline only.
- **Detaching a hidden tab's whole subtree**, the `View.DetachWhenHidden` mechanism. That is the
  other half of `UI_PANEL_COST_PLAN_COMPLETED.md`'s "What is left" and is blocked on the timeline no longer
  depending on the scheduler - which Step 4 makes *more* true, not less, but the work itself is a
  separate plan.
- **The 1-2 s hitch's own cause.** Unfolding rebuilds the timeline and the hierarchy from the level;
  this plan lowers the steady-state cost and will shorten the hitch as a side effect, but it does
  not profile the rebuild path. If Step 5 shows the hitch dominating what is left, that is a new
  item, not a step here.
- **Rounded corners on mesh-drawn clips**, `:hover` in the mesh, or any other attempt to close the
  gap between the two draw paths. The gap is deliberate.
- **Level format, keyframes, spans.** Nothing here reads or writes level data.
