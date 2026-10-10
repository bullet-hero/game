# CLAUDE.md - Assets/Code/Services/GameEditor/Timelines/Drawers

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.


## Drawing a lot of clips (`TimelineItemsMesh` + `TimelineItemsDrawer.NeedsElement`)

A `VisualElement` per clip is a cost that grows with the LEVEL, and it is paid in a paused editor
with nothing moving: style resolution, a layout entry, a clipping context and a draw range, per
clip, per frame. A level whose objects are collapsed onto a handful of layers and frames - the
usual shape of an imported community level - puts thousands of them on screen at once, which is where that stops
being affordable. **Two draw paths therefore share one drawer.**

- **`NeedsElement` is the whole rule**, and it is written as four reasons rather than one number: a
  POINT marker is an icon and the mesh draws flat rectangles; an AUDIO clip's waveform lives in a
  real element's `Content` slot; a SELECTED clip is always an element (which is what lets the mesh
  have no notion of selection at all, and keeps a drag preview writing to something that exists);
  and everything else needs an element only from `MinElementWidthPx` (8px) up - the width at which
  a clip stops having a body to grab between its two trim handles.
- **`TimelineItemsMesh` draws the rest as one mesh**, `MeshGenerationContext.Allocate` in batches of
  16 000 quads (the 65535-vertex cap `AudioWaveformElement`'s header already records). It gives up
  rounded corners, borders, `:hover`, `:checked` and the label - none of which mean anything at three
  pixels wide. Its fill is a custom USS property (`--item-fill`) rather than a literal, which is why
  `EditorScreen.uxml` references `TimelineStyle.uss` as well as the two item templates do: the
  element is built in code, so a sheet reaching it only through `CloneTree` would never apply.
- **Hit testing did not change and did not have to** - it was always a point query against the
  segment tree, never an element pick. So a mesh-drawn clip is still clickable, and clicking it
  selects it, at which point the next `Draw` gives it a real element with its selection border. That
  is also why `SetItemSelected` now marks the view dirty: selection decides which path an item takes.
- **The release pass moved AFTER the draw pass** for the same reason: "does this id need an element"
  is no longer answerable from the viewport query alone - a clip that merely got too small is still
  visible and still has to give its element up.
- **A label is a third threshold** (`MinLabelWidthPx`, 24px): under it the `Label` is
  `display: none`, which takes the text mesh, the shaping AND the per-item string build
  (`ITimelineItemsSource.GetItemText` allocates one) out of the case that produces thousands of clips
  at once. `ItemElement.TextStale` is what makes a label that was hidden write its text again.
- **A clip clips, its container rounds** - see `ItemElement`'s constructor. UI Toolkit clips a square
  element in the shader and a ROUNDED one with a stencil mask; the two used to be the same element,
  so every clip on screen was its own mask and broke the batch. `.timeline-item-clipper` takes the
  radius and the plate off the clipping element; the container carries both at identical bounds.
- **WHAT IS ENTIRELY BEHIND SOMETHING ELSE IS NOT DRAWN AT ALL** (`Utils/TimelineOcclusion`, run
  from `Draw` between the viewport query and the draw pass). It needed a Z-ORDER FIRST: clip elements
  are siblings in one layer, so their order was their pool rental order - arbitrary and unstable
  across sessions - and culling has to name the winner of an overlap. The rule is now **a wider clip
  lies UNDER a narrower one** (a short clip inside a long one is what an author is looking for and
  must never be the thing that vanishes), ties by left edge then by id, and **pinned items - selected
  or inside the gesture in flight - sit on top of their whole lane and are never culled.** Elements
  are never reordered in the hierarchy to achieve this; the order exists so the cull DECISION is
  deterministic, and a culled clip draws nothing, so its region has exactly one clip left in it.
  Survivors that merely overlap keep the arbitrary order they always had.
  - **Two z-classes, not one**: the mesh layer is registered before the element layer, so an element
    may be culled only by elements, a quad by any surviving element or by a quad above it.
  - **The test is deliberately conservative** - it culls less than a perfect one would, never more.
    Only two things count as complete cover: an occluder with the EXACT same span (its corner arcs
    land in the same places), or a candidate lying inside the merged SOLID interiors above it, each
    shrunk by `CornerClearancePx` (4px, a copy of `--radius-small`). A missed cull costs one element;
    a wrong one would lose a pixel the author authored.
  - **An audio timeline skips the sweep entirely** - its clips paint a waveform into their own
    content slot, so a covered one still has to be drawn - and a POINT marker neither occludes nor is
    culled, its icon being mostly transparent.
- **ALPHA IS NOT A FEATURE OF A TIMELINE ITEM.** `TimelineItemsDrawer.ResolveTint` is the one place
  that decides it and draws every source's tint opaque: the prefab tint on `EditorSettings`, a fold's
  warm cast (`TimelineCollapseTint`), an Events marker's authored colour, `SelectionTint.Invert`'s
  answer. A half-transparent clip lets what is behind it show through, which on a lane holding a
  thousand overlapping clips is not a colour anyone authored - and it is what would make the sweep
  above unsound. `_prefabItemTintColor` was re-picked as its own opaque composite when this landed.
- **A HIDDEN TIMELINE GIVES ITS ELEMENTS UP** (`ITimelineDrawer.ReleaseAll`, every pooled drawer
  implements it). Same mechanism as the pool's cap: an unselected tab was skipped by layout and by
  drawing and still walked by `UpdatePanels`, so it went on costing what it cost while it was open.
  `TimelineItemsDrawer` declines while a gesture is in flight and resets `_lastFrameWidth` /
  `_lastSourceVersion`, since every diff it keeps is now against a state that no longer exists.
- **Snap candidates are COLLECTED then SEALED**, not inserted in order (`TimelineSnapMath`) - the
  sorted insert was quadratic in the object count and was paid at the start of every drag.
- **A rebuild REPLACES the spatial index in one call**, `BaseTimelineView.RebuildTimeline(items)`,
  and every one of the five timelines hands it its own `_items` dictionary - which is what that
  dictionary always held. It replaced `ClearTimeline()` (a `Dispose` + `new` of the whole native
  index) plus one `AddTimelineItem` per item (a sorted insert, so a tail shift each, plus a shift of
  every lane after one that outgrew its capacity). See `Shared`'s CLAUDE.md on `TimelineSegmentTree`
  for `Build`/`Clear`/`LaneMaxWidth`. `AddTimelineItem`/`RemoveTimelineItem` stay for the one
  incremental caller (`LevelTimelineView.UpdateTestItem`).
- **Anything allocated per rebuild is a field instead**, since a rebuild runs after every applied
  operation: `BaseTimelineView._rebuildBuffer` and `LevelTimelineView._spanResolveCache` both used
  to be `new`'d with one entry per object in the level, per edit.

The measurements behind the mesh path and the occlusion sweep are in
`Docs/Plans/TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md`.

## A lane label is a name or a number, and it truncates rather than shrinks

`LaneTextDrawer` serves all five timelines out of one `Config`, and two things about its labels are
decisions:

- **The font follows the lane's height** (`FontHeightRatio`, 0.6, clamped to 8-30px), and the two
  templates (`TimelineLaneText.uxml`, `TimelineLaneGroupText.uxml`) carry **no**
  `-unity-text-auto-size` any more. `best-fit 1px 30px` answers a label too narrow for its text by
  shrinking the glyphs - to one pixel, since that is what the floor said - so on a phone's gutter a
  long track name became a grey smear and the `Ellipsis` this drawer sets could never fire: with
  auto-size the text always "fits". Raising a timeline's `laneHeight` is therefore also how its
  labels get bigger, which is what makes that one setting worth having.
- **The label is pinned to both edges of the gutter** (`left: 0; right: 0`). An absolutely
  positioned element with neither edge set is sized by its own content, which is the other half of
  why nothing ever truncated.
- **Alignment comes from the SOURCE, not the config** (`ITimelineLaneSource.CenterLaneText`). A lane
  that is a layer is a number - Global/Prefab/Audio - and it is centred with no gutter padding; a
  lane that is a track name - Local, Events, Beat - reads from the left and truncates on the right.
  The word `Layer` used to precede the number on the first three and was dropped: it is the same on
  every row, and on a phone it was the half that fit.

## Selecting an item reveals a READABLE edge, not its start

`BaseTimelineView.ScrollIntoView` asks `TimelineItemGeometry.TryResolveRevealScrollX` for the
smallest scroll that leaves `RevealWidthPx` (96px, four times `MinLabelWidthPx`) of the item on
screen, toward whichever edge is nearer. It used to scroll an item "fully into view", which for a
clip longer than the viewport meant jumping to its first frame - away from the stretch of level the
author was reading, to show a name that `ResolveLabelOffsetPx` slides into view from any fraction of
the clip anyway. An item already showing that much does not move at all, and one narrower than the
margin (every point item) is revealed whole.

## The marquee box (`TimelineMarqueeDrawer` + `TimelineMarqueeMesh`)

The only drawer here that renders a GESTURE rather than the level's own content, which is what makes
every decision in it different from its neighbours'.

- **It is registered LAST** on every timeline that has it, since registration order is z-order and a
  selection box belongs over the clips and over the playhead.
- **Quads in one mesh, not a `Painter2D` stroke and not four border elements.** The box is
  axis-aligned, so a dash IS a rectangle; UI Toolkit has no dash pattern of its own, so a stroked
  path would have to generate the same dashes by hand and pay the tessellator on top, and four
  elements cannot express dashes at all. The dashes are **two colours butted together**, the way the
  world's own selection border is drawn (`MarchingLinesPool`) - a gap would show the clip underneath
  and the motion would vanish against a busy lane - and the layout comes from `Models/DashLayout`,
  the same struct `MarchingDashesJob` uses. The phase carries ACROSS the corners, or all four flicker
  in step and the box reads as flashing rather than crawling.
- **The crawl ticks at 30 Hz and only while a drag is live** (`Root.schedule ... Every(33)`, paused
  on `Hide`, on a cancelled gesture, on a lost capture and on `Dispose`), and it repaints the MESH -
  `MarkDirtyRepaint` - never the view. `MarkDirty` would query the segment tree and walk every
  drawer's pool, flipping `display` as it goes, thirty times a second: a stutter with no visible
  cause.
- **The box is held in frames and lanes, so `Draw` re-resolves its rectangle** from the context's own
  `Scale`. Zooming mid-drag therefore leaves it on the same CELLS, which falls out for free.
- **Its two grid numbers come from the view, not from the settings group.** `Config.WithGrid` is how
  each timeline hands over the `pixelsPerFrame`/`laneHeight` its own items drawer uses (Audio's 64,
  Local's and Events' 26); drawing the box on a different grid from the clips it catches is the
  Local-tab mistake at the top of `Timelines/CLAUDE.md` all over again. The cosmetic half is one
  WHOLE new field on the timeline settings group, which is what keeps its colours out of the "reads
  back as transparent black" trap.
- **Colours are deliberately not derived from the world border's pair.** That one is opaque black and
  white, right for a border around one object and wrong for an overlay covering half a timeline.

## Timelines/Drawers/

`ITimelineDrawer` implementations (grid lines, frame labels, lane
  labels, clip/point items, the playhead arrow, the level's markers), each independently
  pooled/virtualized. `MarkersDrawer` is the second one owning **two** layers (a line in the content
  + a flag in the ruler). A drawer creates all its layers in `Initialize` and creation order is
  z-order per container, so ONE registration index serves both: the line must sit below the clips
  (register before `TimelineItemsDrawer`), which puts the flag layer below `FrameTextDrawer`'s, where
  a full-height flag would hide behind the numbers. Anchoring the flag to the ruler's BOTTOM instead
  of filling it makes the relative order stop mattering (the trick `TimeArrowDrawer.CreateFrameBar`
  uses too). Two drawers, one per container, were rejected: they duplicate the whole pool/diff loop.
