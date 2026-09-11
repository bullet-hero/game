# CLAUDE.md — Assets/Code/Services/GameEditor/Timelines/Drawers

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first — it carries the composition root, the folder map and the assembly-wide conventions. This file is folder-local.


## Drawing a lot of clips (`TimelineItemsMesh` + `TimelineItemsDrawer.NeedsElement`)

A `VisualElement` per clip is a cost that grows with the LEVEL, and it is paid in a paused editor
with nothing moving: style resolution, a layout entry, a clipping context and a draw range, per
clip, per frame. A level whose objects are collapsed onto a handful of layers and frames — an
AfterBeat import's own shape — puts thousands of them on screen at once, which is where that stops
being affordable. **Two draw paths therefore share one drawer.**

- **`NeedsElement` is the whole rule**, and it is written as four reasons rather than one number: a
  POINT marker is an icon and the mesh draws flat rectangles; an AUDIO clip's waveform lives in a
  real element's `Content` slot; a SELECTED clip is always an element (which is what lets the mesh
  have no notion of selection at all, and keeps a drag preview writing to something that exists);
  and everything else needs an element only from `MinElementWidthPx` (8px) up — the width at which
  a clip stops having a body to grab between its two trim handles.
- **`TimelineItemsMesh` draws the rest as one mesh**, `MeshGenerationContext.Allocate` in batches of
  16 000 quads (the 65535-vertex cap `AudioWaveformElement`'s header already records). It gives up
  rounded corners, borders, `:hover`, `:checked` and the label — none of which mean anything at three
  pixels wide. Its fill is a custom USS property (`--item-fill`) rather than a literal, which is why
  `EditorScreen.uxml` references `TimelineStyle.uss` as well as the two item templates do: the
  element is built in code, so a sheet reaching it only through `CloneTree` would never apply.
- **Hit testing did not change and did not have to** — it was always a point query against the
  segment tree, never an element pick. So a mesh-drawn clip is still clickable, and clicking it
  selects it, at which point the next `Draw` gives it a real element with its selection border. That
  is also why `SetItemSelected` now marks the view dirty: selection decides which path an item takes.
- **The release pass moved AFTER the draw pass** for the same reason: "does this id need an element"
  is no longer answerable from the viewport query alone — a clip that merely got too small is still
  visible and still has to give its element up.
- **A label is a third threshold** (`MinLabelWidthPx`, 24px): under it the `Label` is
  `display: none`, which takes the text mesh, the shaping AND the per-item string build
  (`ITimelineItemsSource.GetItemText` allocates one) out of the case that produces thousands of clips
  at once. `ItemElement.TextStale` is what makes a label that was hidden write its text again.
- **A clip clips, its container rounds** — see `ItemElement`'s constructor. UI Toolkit clips a square
  element in the shader and a ROUNDED one with a stencil mask; the two used to be the same element,
  so every clip on screen was its own mask and broke the batch. `.timeline-item-clipper` takes the
  radius and the plate off the clipping element; the container carries both at identical bounds.
- **Snap candidates are COLLECTED then SEALED**, not inserted in order (`TimelineSnapMath`) — the
  sorted insert was quadratic in the object count and was paid at the start of every drag.
- **A rebuild REPLACES the spatial index in one call**, `BaseTimelineView.RebuildTimeline(items)`,
  and every one of the five timelines hands it its own `_items` dictionary — which is what that
  dictionary always held. It replaced `ClearTimeline()` (a `Dispose` + `new` of the whole native
  index) plus one `AddTimelineItem` per item (a sorted insert, so a tail shift each, plus a shift of
  every lane after one that outgrew its capacity). See `Shared`'s CLAUDE.md on `TimelineSegmentTree`
  for `Build`/`Clear`/`LaneMaxWidth`. `AddTimelineItem`/`RemoveTimelineItem` stay for the one
  incremental caller (`LevelTimelineView.UpdateTestItem`).
- **Anything allocated per rebuild is a field instead**, since a rebuild runs after every applied
  operation: `BaseTimelineView._rebuildBuffer` and `LevelTimelineView._spanResolveCache` both used
  to be `new`'d with one entry per object in the level, per edit.

## A lane label is a name or a number, and it truncates rather than shrinks

`LaneTextDrawer` serves all five timelines out of one `Config`, and two things about its labels are
decisions:

- **The font follows the lane's height** (`FontHeightRatio`, 0.6, clamped to 8-30px), and the two
  templates (`TimelineLaneText.uxml`, `TimelineLaneGroupText.uxml`) carry **no**
  `-unity-text-auto-size` any more. `best-fit 1px 30px` answers a label too narrow for its text by
  shrinking the glyphs — to one pixel, since that is what the floor said — so on a phone's gutter a
  long track name became a grey smear and the `Ellipsis` this drawer sets could never fire: with
  auto-size the text always "fits". Raising a timeline's `laneHeight` is therefore also how its
  labels get bigger, which is what makes that one setting worth having.
- **The label is pinned to both edges of the gutter** (`left: 0; right: 0`). An absolutely
  positioned element with neither edge set is sized by its own content, which is the other half of
  why nothing ever truncated.
- **Alignment comes from the SOURCE, not the config** (`ITimelineLaneSource.CenterLaneText`). A lane
  that is a layer is a number — Global/Prefab/Audio — and it is centred with no gutter padding; a
  lane that is a track name — Local, Events, Beat — reads from the left and truncates on the right.
  The word `Layer` used to precede the number on the first three and was dropped: it is the same on
  every row, and on a phone it was the half that fit.

## Selecting an item reveals a READABLE edge, not its start

`BaseTimelineView.ScrollIntoView` asks `TimelineItemGeometry.TryResolveRevealScrollX` for the
smallest scroll that leaves `RevealWidthPx` (96px, four times `MinLabelWidthPx`) of the item on
screen, toward whichever edge is nearer. It used to scroll an item "fully into view", which for a
clip longer than the viewport meant jumping to its first frame — away from the stretch of level the
author was reading, to show a name that `ResolveLabelOffsetPx` slides into view from any fraction of
the clip anyway. An item already showing that much does not move at all, and one narrower than the
margin (every point item) is revealed whole.

## Timelines/Drawers/

`ITimelineDrawer` implementations (grid lines, frame labels, lane
  labels, clip/point items, the playhead arrow, the level's markers), each independently
  pooled/virtualized. `MarkersDrawer` is the second one owning **two** layers (a line in the content
  + a flag in the ruler) — read its header for why that forces the flag to the ruler's bottom edge
  rather than a later registration index.
