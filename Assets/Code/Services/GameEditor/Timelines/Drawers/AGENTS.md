# AGENTS.md - `Assets/Code/Services/GameEditor/Timelines/Drawers`

Read `Assets/Code/Services/GameEditor/Timelines/AGENTS.md` first - it carries the timeline-wide
rules, and `Assets/Code/Services/GameEditor/AGENTS.md` above it the assembly-wide ones. This file
is folder-local; every rule below is stated in full in `Docs/Editor/TIMELINES.md`, section
"Drawers", under the subsection named in brackets.

## Invariants and traps

- **Registration order is z-order per container**, and a drawer creates all its layers in
  `Initialize`: `MarkersDrawer` (two layers) registers before `TimelineItemsDrawer`, and
  `TimelineMarqueeDrawer` registers LAST [Drawers; The marquee box].
- **Per-frame movement is `style.translate`**; width/height are written only when the scale or the
  data changed, and pools diff `_needed` against `_active`.
- **`NeedsElement` decides element or mesh** (`TimelineItemsMesh`): a point, an audio clip, a
  selected clip, or one at least `MinElementWidthPx` wide gets an element. Selection changes the
  path, so `SetItemSelected` marks the view dirty, and the release pass runs AFTER the draw pass
  [Drawing a lot of clips].
- **Under `MinLabelWidthPx` a label is `display: none`**; `ItemElement.TextStale` makes it write its
  text again [Drawing a lot of clips].
- **A clip clips, its container rounds** (`.timeline-item-clipper`) - one element doing both is a
  stencil mask per clip and breaks the batch [Drawing a lot of clips].
- **Occlusion** (`Utils/TimelineOcclusion`): a wider clip lies under a narrower one, pinned items are
  never culled, the test is conservative, audio skips it and points neither occlude nor get culled
  [Drawing a lot of clips].
- **`TimelineItemsDrawer.ResolveTint` draws every tint opaque** - a translucent tint would make the
  occlusion sweep unsound [Drawing a lot of clips].
- **A hidden timeline gives its elements up** (`ITimelineDrawer.ReleaseAll`, every pooled drawer);
  `TimelineItemsDrawer` declines mid-gesture and resets its diff state [Drawing a lot of clips].
- **A rebuild is one `BaseTimelineView.RebuildTimeline(items)` call**, and anything allocated per
  rebuild is a field instead [Drawing a lot of clips].
- **A lane label's font follows the lane height** (`FontHeightRatio`): the templates carry no
  `-unity-text-auto-size`, or `Ellipsis` never fires; the label is pinned `left: 0; right: 0`, and
  its alignment comes from `ITimelineLaneSource.CenterLaneText` [A lane label].
- **A reveal scrolls the least that shows `RevealWidthPx`** of the item
  (`TimelineItemGeometry.TryResolveRevealScrollX`), never to its start [Selecting an item].
- **The marquee's crawl repaints the mesh** (`MarkDirtyRepaint`), never `MarkDirty`; its grid
  numbers come from the view through `Config.WithGrid`, never from the settings group [The marquee
  box].
- **A new field in a `*Drawer.Config` struct reads back as `0`** out of every existing asset - new
  numbers go on `EditorSettings` as plain fields.

## Docs

- `Docs/Editor/TIMELINES.md` ("Drawers") - every rule above in full.
- `Docs/Plans/TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md` - the measurements behind the mesh path and
  the occlusion sweep.
