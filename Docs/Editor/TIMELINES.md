# The editor's timelines

**What an author sees is public: `DocsPublic/en/docs/2_editor/7_reference/3_timelines.md`** - that page
is the source for behaviour, labels and defaults, and a change is not finished until it says so. This
file keeps the internals.

Split out of `Assets/Code/Services/GameEditor/Timelines/AGENTS.md` and
`Assets/Code/Services/GameEditor/Timelines/Drawers/AGENTS.md`, which keep the summary and link here.

## The six timelines (`Timelines/`)

`BaseTimelineView` is the pan/zoom/scroll/click/pinch framework plus a `TimelineSegmentTree` spatial
index, the per-tab `timeline-buttons` row, the `timeline-time` playhead readout, and the
tool/snapping plumbing (see "Timeline tools" below). It has **six** concrete users (not two):

- `LevelTimelineView` - one clip per object, lane = `Layer`.
- `LocalTimelineView` - one point per keyframe of the selected object, lane = `KeyTrack`.
- `AudioTimelineView` - `LevelTrack` clips, draws waveforms.
- `EventsTimelineView` - level-global event keyframes (Camera/PostProcessing/Player/`GameEvents`)
  plus the one lane whose items are clips rather than points, **Beat**: the level's tempo map,
  selected through `BeatSelectionService` and edited through `Operations/Beat/*`.
- `PrefabTimelineView` - Prefab Mode's own timeline: a data editor over the active template's own
  `Objects`, bounded by the template's own timeline - its root's span (`Prefab.Root`) - rather than
  any specific placement's own `Span`. Clips are drawn at what each object PLAYS as
  (`FrameSpanFitMath.TryResolve`, exactly as `LevelTimelineView` does), which is what makes a child
  anchored to the root follow the template's length instead of its own authored one. **It uses the
  ordinary `SelectionService`**, which is scope-relative - inside a template the set holds that
  template's own ids - so click, ctrl-click and marquee behave exactly as they do on the level
  timeline. It has no live preview: no `TimeArrowDrawer`, no `PlayData` sync, frames are the
  template's own - see `Docs/Editor/PREFAB_MODE.md`.
- **`BeatTimelineView` is the sixth, and the only one outside the bottom panel's `TabView`** - it is
  the Beat window's own strip (two lanes: the level's audio as read-only waveform clips, its beat
  segments as editable ones). It works there because `BaseTimelineView` resolves every element it
  needs through `Root.Q`, i.e. inside its own subtree, and decides whether to draw from
  `IsDisplayedInHierarchy` plus a parent-chain retry rather than from any tab's selected state -
  which is exactly what a modal needs, a closed window being a hidden subtree. It is the one surface
  that carries the `timeline-beat-snap` button.

`Timelines/Utils/` holds the data contracts the concrete timelines implement
(`ITimelineItemsSource`/`ITimelineLaneSource`/`ITimelineMarkerSource`), `TimelineMarkerMath`
(level-global marker frames → one timeline's own frame space), `TimelineBindings<T>` (int id ↔
domain object), `TimelineRulerMath` (shared step/range math so grid lines and frame labels always
agree), `AudioWaveformCache`/`AudioWaveformElement` (downsampled bipolar waveform peaks + `Painter2D`
rendering, used by `AudioTimelineView`), `ITimelineKeyNavigation` (shared by
`LocalTimelineView`/`EventsTimelineView` so `InspectorKeyView`'s prev/next buttons work uniformly
across both) and `TimelineNavigationMath` (the arrow keys' four cones - see
`Docs/Editor/ARROW_NAVIGATION.md`).

- **A LEVEL SURFACE MUST GUARD ITSELF AGAINST A TEMPLATE'S IDS.** An `ObjectId` is unique only inside
  its own scope, so a template's inner id can numerically equal a level object's. Entering Prefab
  Mode moves the bottom panel to the Prefab tab but does not lock it there, so `LevelTimelineView`
  stays reachable and carries a `SelectionApplies` gate on every path that reads or writes the
  selection. The same gate is in `FrameHierarchyView` (its rows come from `LevelFrameState`),
  `SelectionRevealService`, `PingSelectionService` and the three viewport overlays. A surface that
  resolves through `GameData.ActiveObjectScope` needs no gate and must not grow one.
- **How real level data feeds the framework** (`LevelTimelineView` / `LocalTimelineView`):
  `RebuildFromLevelState`/`RebuildTracks`, a full-rebuild-not-diff policy on every
  `LevelEditor.AnyApplied`. **A hidden timeline defers that rebuild**: the subscription goes through
  `BaseTimelineView.RebuildOrDefer`, which only records the debt while the view is not displayed, and
  `PollVisibility` repays it (`EnsureDataFresh`) before anything is revealed or drawn. A member an
  OUTSIDE caller can reach while the view is hidden (`TryGetNeighborKey`/`TryFocusKey`) starts with
  `EnsureDataFresh`. Inspectors and level panels do the same through `Utils/HiddenRefreshGate`
  (`BaseInspectorObjectView.RefreshOnEveryEdit` for the object inspectors). A VISIBLE surface still
  rebuilds synchronously - deferring it would reorder it against the other listeners of the same
  dispatch.
- **`BaseTimelineView`'s layered z-order trick** (`CreateContentLayer`/`CreateHorizontalLayer`/
  `CreateVerticalLayer`) is what every drawer depends on. The view used to also clear
  `UsageHints.GroupTransform` off its three ScrollViews, without which the timelines drew nothing at
  all: UI Toolkit's stencil clipping did not work while URP drew the overlay UI. Those calls are gone
  with the real fix - the UI renders into its own texture (`Services.Root`'s `OverlayUIPanelService` +
  `Shared`'s `OverlayUICompositeFeature`). If a timeline ever draws nothing again, those two are the
  first thing to check, not `BaseTimelineView.cs`.

## Lane height, the wheel and the two side views

Three separate things every timeline here gets wrong in the same way if they are set independently.

- **A timeline's `BaseTimelineView.Config.laneHeight` and its three drawer configs are ONE number.**
  The base config SIZES the scroll content; `LocalItems`/`LocalLaneText`/`LocalLaneLines` (and the
  Events set beside them) DRAW the lanes. Local had no config of its own and read the shared one, so
  its rows were drawn at 16 inside space reserved at 24 - and the lane label's font, which is derived
  from the lane height (`LaneTextDrawer.FontHeightRatio`, 0.6), came out at ten pixels against
  Events' sixteen. `EditorSettings.Timeline.LocalConfig` is what closed that; Local and Events are
  both 26 now, which is why their track strips line up. **The numbers live in
  `Settings/GameEditor/EditorSettings.asset`, not in the initializers** - a field already serialized
  there ignores the code default.
- **`WheelScrollScale` is how a timeline narrows one wheel notch** (`BaseTimelineView`, applied in
  `InitializeImpl` - it is virtual, so a base constructor reading it would run against a subclass
  whose fields are still unassigned). A notch is a fixed number of PIXELS, so the timelines with the
  shortest lanes travel furthest measured in rows: Local and Events take `0.5f`, everything else the
  engine's own step. It multiplies `ScrollView.mouseWheelScrollSize` rather than replacing it.
- **The main view CLAMPS and the two side views COPY WHAT CAME OUT.** The three ScrollViews share one
  offset but not one RANGE - a scroller's high value is its content minus its own viewport, and the
  main view's viewport is narrower by its visible vertical scrollbar. `SyncGutters` mirrors that
  reservation with padding and gets them close, which is not the same number: scrolling to the far
  end wrote a value the main view clamped and the ruler did not, so the ruler stood a scrollbar's
  width further right than the content it labels, on every tab. `SetHorizontal`/`SetVertical` read
  the main scroller back after writing it, which makes it the only thing that decides where the end
  is.

## Timeline tools (Selection / Edges / Scissors / Marquee + snapping)

Every timeline tab carries its own copy of one button row (`timeline-buttons`) and one frame readout
(`timeline-time`). Both are wired in `BaseTimelineView`, so a concrete timeline only says what it
supports.

### The button row and the header strip

- **The button row costs no vertical space**: it is `position: absolute; bottom: 100%; right: 0`
  inside its own `Tab`, i.e. parked in the `TabView`'s header strip, to the right of the tab labels,
  laid out `row-reverse` (so the leftmost button on screen is the last one in the UXML).
  `bottom: 100%` rather than a negative pixel `top` so it tracks the header's real height instead of
  a number that goes stale with the font size. It is still a **sibling** of the timeline body, so a
  view swapping the body for a placeholder hides it explicitly (`SetChromeVisible`).
- **The header strip is a STYLE, and all three panels share it.** Buttons here are the same 50px as
  the transport's own `toggle-play`, which does not fit a default tab header, so
  `UXML/Editor/EditorStyle.uss` gives `.tabview1 .unity-tab__header` a `min-height` - the per-screen
  sheet rather than the shared `Style.uss`, since the number is this screen's. A `Tab`'s header is
  not inside the `Tab` (it lives in the `TabView`'s header container) so it cannot be authored
  inline in the UXML, but that makes it a stylesheet's job, **not** code's: writing the height from
  `EditorPanelsService` per `Tick` was tried and removed. The left/right panels' own close buttons
  live in that same band (`position: absolute; top: 5px; right: 0`, 50px), which is the other half of
  why all three strips take one height - a strip taller in one panel than in the others reads as a
  misalignment, not a feature.
- **The strip SCROLLS, and the tool buttons are reserved out of it** (`Utils/TabHeaderScroll`, built
  once per TabView in `EditorPanelsService.Initialize`). Two questions, kept apart: the buttons win,
  as a right margin MEASURED off the active tab's own overlay (the block holds a different count per
  tab and `--size-editor-tool-strip` moves, so a written-down number would go stale) - and only the
  active tab is laid out at all, every other `Tab` being `display: none`, which is what makes one
  measurement enough. The tabs then scroll in what is left. UI Toolkit's own overflow answer is a
  pair of 24px `RepeatButton` arrows pinned to the ends of the strip (`unity-tab-view__next-button`),
  which is exactly where the tool buttons sit and is no phone target either way; `Style.uss` hides
  them for `.tabview1` and a real ScrollView wrapping the header container replaces them. Unity's own
  scrolling is not fought for it - with the pair never clicked, the transform it animates stays at
  zero (measured). The left and right panels take the scrolling half and name no overlay.
- **A tab carries only the tools it can honour, and the rest are absent ENTIRELY** - Local has two
  buttons (Selection and Marquee), everyone else four. `SupportedModes` is what makes a timeline
  ignore a global tool it cannot answer; the missing buttons only follow from it. Local used to carry
  NONE, on the grounds that a radio group of one explains nothing - which stopped being true the
  moment it had a second tool.
- **There is no "focus the playhead" button.** Pressing the frame readout centres the viewport on
  the playhead, holding it keeps the view following (`ConfigData.focusMarkerHoldDelay` before the
  follow engages). A number that already means the playhead needs no icon beside it to say so. The
  readout is a plain `Label` in a plain container - no `Clickable`, hence no `ClickEvent`: the tap is
  resolved from `PointerDown`/`PointerUp` with a pointer capture, and the follow schedule lives on
  `Root` because the box itself sits inside the body a placeholder swaps out.
- **The `timeline-time` label reads the playhead through `Redraw`, never through
  `TimeArrowDrawer.CurrentFrameChanged`.** That channel is the user-edit one and stays silent for
  `SetFrameWithoutNotify`, which is the playback path - subscribing to it would freeze the number
  exactly while the level runs. `PrefabTimelineView` has no arrow at all and shows an em dash.

### Marquee

- **Marquee is the one tool acting on empty space rather than on an item**, which is why it needed
  none of the machinery the other three share. A drag over the content draws a box quantized onto the
  frame/lane grid and, on release, ADDS everything it touched to that timeline's selection -
  `TimelineSegmentTree.Query` answers by intersection, so a clip merely grazed is caught. A box
  catching more than one item enters the sticky multi-select mode, exactly as a ctrl-click does, or
  the next plain click would throw the box away. The pieces: `Timelines/Utils/TimelineMarqueeMath`
  (pure, `Tests/TimelineMarqueeMathTests`), `Drawers/TimelineMarqueeDrawer` + `TimelineMarqueeMesh`
  (the dashes - see "The marquee box" below), `BaseTimelineView`'s
  `OnMarqueeSelected`/`ClearMarqueeSelection` hooks, and `EditorInputRoles.ResolveTimelineDrag` for
  who owns the press.
- **It never clears on a tool change, and the ladder is two rungs**: a click on empty space and
  Escape, in that order. A box selects, and the obvious next gesture is to act on what it caught with
  another tool; a third rung - leaving the tool - cleared what the box had just collected, which is
  the one thing an author asks for immediately afterwards. That rung is gone, and with it the
  `_wasMarqueeTool` latch it needed and the `Root.IsDisplayedInHierarchy()` gate that kept one tool
  switch from emptying all five selections at once. **Prefab gets it too** - that timeline drives the
  ordinary scope-relative selection now, so a box over ten of a template's clips states exactly what
  a box over ten of the level's does. **Events picks one of its two selections**
  (`ResolveMixedTarget` - keys win, 27 key lanes against one beat lane) and clears the loser, the
  same exclusivity a click there already enforces.
- **A press on a clip belongs to the box while the tool is up**, and that is arranged by the items
  drawer STANDING DOWN rather than by a second listener: `OnItemPointerDown` returns before it
  captures the pointer, so the press bubbles to the view's own gesture. The early return has to stay
  the first statement of that method - below the capture and the box only starts over empty space,
  which reads as "the marquee sometimes does not start".

### Items: Events' mixed lanes, picking, points, edge scroll

- **Events is the exception, and it is why `TimelineItemsDrawer.SpanToolsAllowed` exists.** Its Beat
  lane holds real clips while its other 27 lanes hold keyframe points, so a per-TIMELINE mask cannot
  answer whether Edges/Scissors apply - the per-ITEM veto does, latched at pointer-down alongside the
  mode itself, and a vetoed item degrades to Selection rather than refusing the gesture (the author
  keeps click-to-select on every lane whichever tool is active). Its sibling `ItemClass` is what lets
  one drawer render both kinds out of one template and one pool: beat items take
  `.timeline-beat-item` (`EditorStyle.uss`), which drops the point icon and gives them a CLIP's
  hover/`:checked` border instead of a point's icon tint - a point shows selection by tinting an icon
  this element does not have. Those selectors carry both classes (`.timeline-point.timeline-beat-item`)
  so they cannot tie with `TimelineStyle.uss`'s own `.timeline-point` rules and lose on sheet order,
  and `GetItemTint` deliberately returns **null** for a beat item: the grid's lines already carry the
  segment's colour, and an inline colour outranks any `:checked` rule, which is precisely what made a
  selected segment look unselected.
- **CLICKING THE SAME POINT AGAIN GOES ONE DEEPER** (`Timelines/Utils/TimelinePickCycle`,
  `Tests/TimelinePickCycleTests`), which is the viewport's own walk (`Models/SelectionData`) on a
  timeline. Two clips sharing an effective layer share a row and zoomed out several keyframe markers
  cover one another, so "nearest centre wins" answered with one of them and the rest could not be
  clicked at all. The same two conditions decide whether a press is the same press again - the
  POSITION unchanged and the CANDIDATE LIST unchanged, in ORDER, since the walk is an index into it.
  `TimelineItemsDrawer.TryCollectItemsAt` is what makes that order deterministic (nearest centre
  first, never the segment tree's own emission order), and a TIE goes to whatever `TimelineOcclusion`
  draws on TOP - narrower, then later left edge, then higher id. A tie going to the lower id, i.e. the
  clip drawn UNDER, is what it replaced: two clips with one span (a materialized child anchored across
  its placement) showed the child and selected the placement, every time. `TryGetItemAt` - the
  context menu's "topmost" - deliberately does NOT walk: a menu is opened once and is not a repeated
  click.
- **DRAGGING PAST THE EDGE SCROLLS THE VIEW** (`Timelines/Utils/TimelineEdgeScroll`, pure and tested;
  the ticker is `BaseTimelineView.BeginEdgeScroll`/`UpdateEdgeScroll`/`EndEdgeScroll`). It lives on
  the VIEW because the scroll does - `SetHorizontal`/`SetVertical` clamp against this view's own
  ranges - while each gesture hands over its own REFRESH, since only the gesture knows what to
  recompute once the content has moved under a pointer that did not. Two callers and two delays: an
  item drag waits `EditorSettings.Timeline.EdgeScrollDelaySeconds` (a clip dropped near the edge is an
  ordinary edit and must not send the view travelling), a marquee waits nothing (a box is a preview
  and is cheap to redraw). The pointer is remembered in WORLD space: a viewport-local one is correct
  on the frame it was taken and wrong on the next, the viewport being what is moving. The three
  numbers are plain fields on `EditorSettings.TimelineGroup` rather than members of a `*Drawer.Config`
  struct, for the reason stated under snapping - a struct has no field initializers.
- **A keyframe point keeps its size in PIXELS, not in frames** (`TimelineItemsDrawer.PointWidthPx`
  + its per-item `IsPointItem`, math in `Utils/TimelineItemGeometry`). A point is one frame wide in
  the segment tree, which is what keeps every query, snap and drag delta in frames - but drawing it
  one frame wide made the marker sub-pixel and unclickable zoomed out and a stretched bar zoomed in.
  The pinned box is CENTERED on the item's frame-space centre, so the marker never drifts off the
  frame it stands for, and the hit test is padded by exactly half that width and then measured
  against the box each candidate is actually DRAWN in - a widened query only offers more candidates,
  it never resolves a click onto something the author cannot see under the cursor (nearest centre
  wins, since zoomed far enough out several markers genuinely overlap). Events pins its keyframe
  lanes alone: its Beat lane holds real spans, which are still sized in frames. Same reasoning as
  `InframeSelectionService`'s constant on-screen line weight - a handle's job is to be grabbable.

### Mode, gestures, commits

- **The mode is PER-TIMELINE, the snapping is global, the capability is per-timeline.**
  `Services/TimelineToolModeService` holds one `TimelineToolMode` per `Models/TimelineToolScope`
  (Level/Local/Audio/Events/Prefab/Beat) plus the two global toggles `SnapEnabled` /
  `BeatSnapEnabled` (session state, `GizmosModeService`'s shape exactly - not persisted, and
  deliberately not `GameEditorSettings` fields: they are the current tool, not a preference).
  The mode WAS global, on the argument that only one tab is visible at a time so a per-tab mode
  would silently change under the cursor on a switch. What answers that is
  `EditorTimelineSettings.ToolResetOnTabChange` (**on** by default,
  `Services/TimelineToolTabResetService`): the tab arrived at comes back on Selection, so a switch
  always lands on the tool a click means everywhere. Off, the author has asked for the opposite and
  each tab keeps what was last chosen on it. Snapping stays global because it is a preference about a
  GRID rather than a tool. `OnModeChanged` carries the SCOPE, not the mode - a view compares it with
  its own `ToolScope` and re-reads `GetMode`, so there is one answer rather than an event payload
  that can disagree with the state behind it. **The Beat window's strip is not reachable from the
  tool KEYS**: they are polled against the bottom tab and that window is not in the TabView, so its
  tools are chosen with its own buttons. What IS per-tab as before is
  `BaseTimelineView.SupportedModes` (`TimelineToolModeMask`), folded through `Resolve` into
  "unsupported behaves as Selection" - one tested rule instead of six guards.
  Level/Audio/Events/Beat/Prefab support all four; Local takes Selection and Marquee alone, its items
  being keyframe *points* with no span to resize and no content to slip - a box needs neither, since
  it selects rather than edits, and frames-by-tracks is the grid it earns the most on.
- **The drawer performs the gesture, the view commits it.** `TimelineItemsDrawer` latches the mode
  at pointer-down (`_dragMode` - a shortcut fired mid-drag must not retarget a running gesture),
  resolves the grab zone through `Utils/TimelineDragMath.ResolveEdge`, and emits one of
  `ItemsDragged` (Selection), `ItemEdgeDragged` / `ItemsSlipped` (Edges) or `ItemCut` (Scissors).
  Edges and Scissors act on the clip **under the cursor**, not on the selection: a click has no second
  job in those modes. The edge preview is the one that writes `style.width` - a resize cannot be
  shown transform-only - and `ClearGesturePreview` restores it explicitly, because `Draw` only writes
  width when the scale or the data changed and `MarkDirty` would not undo it. The drag-to-move
  gesture itself is a threshold, a cosmetic live preview and a commit as `ItemsDragged`.
- **Snapping is pixel-radius, and candidates are collected once per gesture.**
  `Utils/TimelineSnapMath` (sorted candidates + binary search, `TrySnap`/`TrySnapSpan` where both
  edges of a moved span compete) plus `BaseTimelineView.CollectSnapFrames`, which each timeline
  extends with its own clip edges, the level's **markers**, the level's **beat grid** and its own
  bounds. `LocalTimelineView` converts every candidate into the bound object's span-LOCAL space,
  since that is what its own clips are drawn in. The threshold and the edge-handle width live on
  `EditorSettings` as plain fields, never inside a `*Drawer.Config` struct - a new field in one of
  those reads back as `0` out of every existing asset. Candidates are COLLECTED then SEALED, not
  inserted in order (`TimelineSnapMath`) - the sorted insert was quadratic in the object count and was
  paid at the start of every drag.
- **Beat snapping is a SECOND toggle, not more candidates under the magnet** (`timeline-beat-snap`,
  `TimelineToolModeService`, session state, ON by default - `BeatSnapEnabled` starts `true`). The
  two answer different questions - the magnet lines content up with other CONTENT (clip edges,
  markers, the level's end), the beat grid lines it up with the MUSIC - and one button meaning both would let the nearer of two unrelated
  answers win a drag. It is **one toggle and no subdivision**: a division setting existed (1/1…1/8)
  and was removed, because what an author snaps to is the grid they can SEE - a finer invisible grid
  is not a snapping preference but a different grid, and anything finer than a beat is authored by
  changing the segment's own tempo. `Timelines/Utils/TimelineBeatBinding` is what each view owns: it
  rebuilds the grid (global for Level/Audio/Events, rebased into the bound span for Local -
  `TimelineBeatMath`, the beat twin of `TimelineMarkerMath`), feeds `BeatGridDrawer`, and contributes
  the snap candidates - so what is DRAWN and what a drag CATCHES come out of one collection instead
  of two that have to be kept in agreement. The grid stays visible while the toggle is off; only the
  pull goes away. **The button exists only in the Beat window's strip** (`BeatTimelineView`, where the
  grid is the subject); the five bottom-panel timelines keep only the ordinary magnet, the Prefab one
  because a template's timeline is its own time, unrelated to the level's music. The toggle stays
  session state either way - only the button is absent.
- **What each gesture commits**: an edge drag → the existing `OpLevelObjectSpan`/
  `OpLevelAudioTrackSpan`/`OpLevelBeatSpan` (so a drag and a typed number in the inspector are one
  edit); a slip → `OpLevelObjectSlip` (new), `OpLevelAudioTrackOffsetTime`, or - on a beat segment -
  `OpLevelBeatOffset`, since the one thing a beat clip HAS inside its span is the grid's phase; a
  cut → `OpLevelObjectSplit` / `OpLevelAudioTrackSplit` / `OpLevelBeatSplit`. See `GameEditor`'s
  AGENTS.md for why slip and split are operations of their own rather than groups of keyframe moves.
- **Trimming the start edge retimes the content, on purpose.** Keyframe frames are stored local to
  the span, so moving the in-point slides them against the clip. Compensating would make the Edges
  tool's two gestures redundant - slip exists precisely to move content inside a span that stays put.

## Folding a subtree out of the timeline

The Level and Prefab tabs draw one clip per object on a lane that IS its effective `Layer` - flat,
with no nesting at all. A prefab of thirty objects therefore spends thirty lanes, and finding
authored content among them was the complaint this exists to answer. The pure rules are also
summarized in `Docs/Editor/EDITOR_VIEWS.md` ("Hierarchy and timeline rules").

- **A FOLD REMOVES ROWS AND NEVER MOVES ONE.** The lane a surviving clip lands on is the lane it
  would have had; two objects sharing an effective layer still share a row and still overlap there,
  which is legal authored data and not this feature's business. That is what makes the whole thing
  safe to add to a surface whose vertical axis means something.
- **The rule is one sentence, in one place**: an object is hidden when any ANCESTOR is folded
  (`Utils/TimelineCollapseRules.CollectHidden`). Its own state folds its children, never itself - a
  folded row still draws, and it is the row that says what it is hiding. `CollectParents` answers
  the other half, which is one question rather than two: an id something hangs off is both what gets
  an arrow and what folding would actually hide.
- **A PLACEMENT NEEDS NO SPECIAL CASE, and that is load-bearing.** A materialized child is an
  ordinary entry in the host scope whose `ParentObjectId` points at the placement
  (`PrefabMaterializer.RemapParents`), so folding a placement folds its contents through the same
  ancestor walk everything else takes - nested placements included, since a nested one's children
  hang off it. Reading `placement.ObjectIds` instead would answer exactly one level deep.
- **No memoization, deliberately**: `LevelRules.MaxObjectDepth` caps a chain at 15, so the walk is
  O(objects x 15) with no second dictionary and no dependence on the order `Objects` enumerates in -
  which memoizing would need, since a Dictionary does not promise parents before children.
- **A hidden clip is hidden from everything, not merely from the eye.** It contributes no lane to
  `SetLaneRange`, no snap candidate to `CollectSnapFrames` (which walks `_items`) and no arrow-
  navigation target - the same total absence an object clipped away by its parent already has. That
  is the `LocalTimelineView`-and-markers call again: what cannot be seen does not pull.
- **A reveal UNFOLDS rather than failing silently.** `SelectionRevealService.Revealed` on a hidden
  id runs `ExpandAncestors`, rebuilds and then scrolls, so Ping still works on an object inside a
  fold. A span a parent clipped away gets no such rescue - no amount of scrolling can show it.
- **The arrow is a PREFIX IN THE LABEL's text**, not an element beside it
  (`Timelines/Utils/TimelineFoldGlyph`). A clip's label is one pooled `Label` whose text is rewritten
  only when the data version moved and whose horizontal position slides so a half-scrolled clip keeps
  its caption; a second element would need its own pooling, its own visibility rule and its own copy
  of that offset. **A leaf gets nothing at all, not a blank of the same width** - a timeline row is
  not indented, so there is no arrow column for an empty slot to keep. That is the opposite call from
  a hierarchy row, where the arrow's slot IS the indent column.
- **A folded row is its OWN colour WARMED, never a colour of its own**
  (`Timelines/Utils/TimelineCollapseTint`): the near-black clip fill takes 40% of the fold's orange,
  the prefab violet 30% of it, and each keeps its own alpha. One flat amber for both shipped first
  and failed twice over - an ordinary row and a placement came out within a quarter-lerp of each
  other, so the fold erased the one distinction the colour column already carried, and the fill was
  bright enough that the clip's white label stopped being readable on it. A prefab takes the smaller
  share because it is mixing into a saturated hue rather than into a near-black. Both are derived in
  code rather than added as fields on `EditorSettings`, because a new field on that asset reads back
  as `default` - a transparent black clip - until somebody fills it in by hand. The ordinary base is
  a COPY of `--color-background3` (`TimelineStyle.uss`'s `.timeline-item`), since an unfolded
  ordinary clip takes no inline tint at all; the two must move together.
- **Four ways in, and only one of them is timeline-native.** A double click on a clip
  (`TimelineItemsDrawer.ItemDoubleClicked`, Selection mode only - Edges and Scissors already own a
  press on a clip); the `timeline-expansion-cycle` button in each tab's own button row, which reports
  the MODE rather than "something is folded somewhere", since the latter is unpressable into an off
  state - three rungs cannot ride on `:checked`, so it wears one of three classes instead
  (`Utils/ExpansionButtonClasses`, painted by `EditorStyle.uss`, which turns and recolours one arrow
  rather than swapping three pictures - and does it on an absolutely positioned CHILD of the button,
  since `rotate` would otherwise swing the button's own plate), and HOLDING it opens
  `ViewsUnmanaged/ExpansionMaskView` to edit what the middle rung means; the hierarchy row's menu; and
  `Ctrl+E` through `EditorCommandIds.FoldSelection` / `Services/TimelineFoldService`. **None of them
  is an edit** - nothing is written to the level, so there is no operation, no undo step and no busy
  slot.
- **The double click is resolved from the CLICKS, not from a UI Toolkit event.** An item's
  pointer-down starts a gesture and stops propagation, so no `ClickEvent` - let alone a repeated
  one - ever reaches the element. Both click paths report through `RaiseItemClicked`, since a clip
  too narrow for an element of its own is clicked through the view's tree query instead and has to
  be double-clickable on the same terms.
- **Inside a template the ROOT folds like anything else.** Everything hangs off `Prefab.Root`, so it
  is an ordinary parent - and it is the one row whose object is a FIELD rather than an entry in
  `Objects`, which is why `PrefabTimelineView` addresses it through `TryResolveFoldId` and why
  `TimelineCollapseRules` resolves parents through `ObjectScopeExtensions.TryGetObject`. An UNSET
  `ParentObjectId` is not resolved to the root, exactly as `FrameSpanFitMath` does not resolve it:
  one interpretation, in both places.
- **The state is `Models/HierarchyExpansion`, owned by `Services/ExpansionService`** - the same
  default-plus-exceptions model the frame hierarchy folds by, and with
  `GameEditorSettings.Interface.SyncTimelineExpansion` on it is the same INSTANCE. The defaults are
  both `Partial` (they used to disagree - hierarchy collapsed, timeline expanded), so synced needs no
  second set of defaults to keep in step. Session state: a level load clears it, so does FLIPPING
  that setting (the swap is resolved on read and would otherwise show up only at the next unrelated
  rebuild, with the timeline reading exceptions collected against the other default), and nothing is
  written to disk. `Tests/TimelineCollapseRulesTests` is what pins the rule.

## The Beat window (`ViewsUnmanaged/BeatWindowView` + `Timelines/BeatTimelineView`)

The level's tempo map, authored in one place. `Docs/Issues/BEAT_HISTORY.md` is the design record;
what follows is the shape that shipped.

**Where the beats actually fall is derived, never stored.** `BeatMath` (SDK `Utils/`) resolves
`Start + round(Offset + i * framesPerBeat)`, rounding from the segment's own start rather than
accumulating, so the error stays at half a frame instead of growing per beat. A segment is addressed
by its own `Span.StartFrame` everywhere - operations, selection, inspector - which works because
segments cannot overlap, and costs the same identity churn the level-global keyframe tracks already
pay: an edit that moves a segment changes its identity, so whoever held it re-selects at the new
start.

- **It replaced FOUR surfaces that never showed the whole of it**: a tapper and a segment list in
  the left panel (`BeatPanelView`, deleted), the segment's fields plus a SECOND tapper in the right
  inspector, the Beat lane on the Events timeline, and the snap toggles. The two tappers drew on
  ONE shared `BeatTapService` history and were never on screen together, so which of them a given
  moment allowed - and that they were the same taps at all - was discoverable from nowhere.
- **FULL SCREEN, and that is what LIFTS a recorded constraint rather than ignoring it.** The left
  panel's header argued a tapper could not be a modal: tapping means watching the playhead with
  nothing selected, and the result must not be hidden behind a window that has to be dismissed
  before it can be looked at. All of it is INSIDE the window now - the strip, the playhead, the
  waveform, the grid, the segments and a live readout of the take in progress - so there is nothing
  left behind it to look at.
- **The level keeps playing while it is open**, and that is a requirement rather than a leniency:
  taps taken on a stopped clock all land on one frame and describe no tempo at all
  (`BeatTapMath.TryFit` returns false). The picture is covered, the sound is not, and rhythm work
  needs the second one. The window carries its own transport for the same reason `GeneratorsView`
  needs none - without one the author could start a pass and never stop or rewind it without
  closing the thing they came for.
- **ONE tapper, BOTH destinations, side by side** - *Create from taps* and *Apply to selected* -
  with `Utils/BeatCommitPolicy` deciding which are live. Pure, so the rule the whole
  "self-explanatory" claim rests on is testable without a level, a panel or a tap
  (`Tests/BeatCommitPolicyTests`).
- **The take is previewed BEFORE it is committed** (`Timelines/Utils/BeatTapPreviewSource`): a
  readout of tempo, phase and mean error, plus a ghost grid on the strip. All four numbers were
  already in `BeatTapFit` and none were ever shown, so the only way to learn what a take was worth
  was to commit it, look, undo and tap again. The ghost is a SECOND `ITimelineBeatSource` rather
  than a mode of `TimelineBeatBinding`, and that split is the point: the binding also answers what
  a drag SNAPS to, and a provisional grid must never become a snap candidate. Its lines come from
  `TimelineBeatMath` over a one-element segment list, so "the ghost is exactly what you will get"
  is structural rather than a claim (`Tests/BeatTapPreviewSourceTests`).
- **`T` fires only while the window is open** (`BeatTapService.IsCapturing`, set on show/hide). The
  flag lives in the service rather than the subscription moving into the view, because the
  focused-text-field guard needs the panel root and splitting the two would restate it in a view.
- **The Events lane STAYS, and both surfaces drive the same `OpLevelBeat*` operations** - so an edit
  made on either is one entry in history and the other is simply a different view of it. Nudging a
  clip while looking at the camera keys it lines up with is what that lane is for. **No new
  operation was added for any of this.**
- **Entry points**: the `open-beat` toolbar button (a fourth row in the right-anchored group), the
  `Open Beat Grid` command, and `shift+t` (`ShortcutId.EditorBeatWindow`, beside `t`'s tap). Before
  this the feature had NO command-palette entry at all - `t` was the only way in that was not a tab.
- **Read-only** (the history walk) drops the commit buttons through the same policy and greys the
  field block; `LevelEditor.IsLocked` refuses the operations either way, but a field that accepts a
  number and silently drops it is worse than one that will not take it.
- **It sits OUTSIDE `#container`, and that costs it every rung until it is asked for.** The modals
  are declared as siblings of `#container` so they draw over it, and `EditorStyle.uss` scopes
  `.editor-tool`, `.editor-tool-row`, `.brief-status`, `.timeline-ruler-row`, the 58px strip rung
  and the transport scrubber's height to `#container` - so the window's play button, its strip's
  five tool buttons, its ruler row and its brief line all came up unsized, and its scrubber kept the
  shared 60px slider minimum and swallowed the whole transport band. `#beat-view` is listed beside
  `#container` on those rules for that reason; restating the numbers would be the literal Rule 6
  forbids. **This is the same trap the close-cross note in that sheet records**, and it is the first
  thing to check when anything in a new editor modal comes out the wrong size.
- The strip's floor is ADDED UP rather than guessed - its own `#timeline-buttons` row (58) plus the
  ruler (62) plus two lanes at `AudioLaneHeight` (64) plus the horizontal scroller. Under that it
  clips a lane and grows a vertical scrollbar over two rows.
- **Its layout is the one part of the window authored in `EditorStyle.uss` rather than inline**, and
  only the five properties that flip are: an inline `style=` beats every USS rule, so a property a
  `.portrait` block has to override cannot live on the element. In portrait the two columns become
  two bands and all three button pairs stack - *Create from taps* beside *Apply to selected* clips
  both at any width worth opening the window at, and a button whose label is cut cannot be told
  from a disabled one. **Nobody sees that on a phone**: the editor scope is locked horizontal, so
  what reaches those rules is a desktop window dragged narrower than it is tall.
- `Timelines/Utils/AudioWaveformPainter` was lifted out of `AudioTimelineView` when the strip grew
  an audio lane: two timelines now draw the same waveform for the same track, and that mapping is
  the inverse of `BuildAudioJob`'s - a hand-copied second version would be a second thing to keep
  in step with playback.

## What a ruler counts in (`TimelineTimeFormat`)

Every timeline ruler and both playhead readouts spell a frame the way one setting asks -
`UserSettings.GameEditor.Timeline.TimeFormat` (SDK `TimelineTimeFormat`: `Frames`/`Timecode`/
`TimecodeFrames`/`BarsBeats`), default **`Frames`**, which is what the rulers always printed. It was
added before 1.0.0, additive with a zero default, so no model generation moved and no migrator exists.

- **A format names the MAXIMUM detail a label may carry, never its exact text.** `Shared`'s
  `TimeTextFormatter` prints only the components that can differ between two neighbouring labels at
  the current step, so `TimecodeFrames` on a ruler stepping in whole seconds collapses into
  `Timecode` rather than spelling a column of `:00`. Every entry point therefore takes a step; a
  readout passes 1.
- **The step ladder follows the FORMAT** (`TimelineRulerMath.SelectMajorStep`). `Frames` keeps the
  1/2/5x10^k ladder; a time format takes **divisors of the framerate** below a second and whole
  seconds (1, 2, 5, 10, 15, 30, 60, ...) at or above one - which is what puts a label on a round
  fraction of a second instead of on frame 50 of 60. A framerate with no proper divisor at all (a
  prime) falls back to the plain ladder; a composite one that has simply run out of divisors takes
  a whole second.
- **Each format anchors where its own counting starts.** A time label names the instant a frame
  BEGINS, so a time ruler anchors on `FrameRules.MinFrame` (a whole-second step at 60 fps lands on
  frames 1, 61, 121 = 0:00, 0:01, 0:02, where zero would put them a frame early). A frame ruler
  anchors on ZERO, which is not a frame, so it reads the round numbers an author says aloud (50, 100,
  150); `MarkFrame` collapses the mark that lands on zero onto the first frame. Divisors matter below
  a second: step 3 at 60 fps gives :00 :03 ... :57 and back to :00, where 7 would drift across the
  second boundary. When none fits, a composite framerate (60 stops at 30) jumps to a whole second, a
  prime takes the plain ladder.
- **The line step is DERIVED from the label step by dividing it** (`SelectMinorStep`, largest of
  ÷10/6/5/4/3/2 that still fits). While both drawers picked out of one ladder anchored to the
  timeline's first frame, two independent calls could not disagree about where a mark goes; a time
  ladder has no such property, so "every label sits on a line" is now true by construction.
  `FrameLinesDrawer.Config` therefore carries `minLabelSpacingPx` as well, falling back to its line
  spacing when an existing asset deserializes it as 0.
- **`BarsBeats` is not an arithmetic progression and answers with a LIST**
  (`TimelineBarIndex` + `TimelineBarRulerMath`, thinned by INDEX rather than by distance so the
  labels do not move as the viewport scrolls). Both ruler drawers read that one collection. A
  stretch the tempo map does not cover collects nothing and falls through to the time ruler, which
  is what keeps an unmapped intro readable; `PrefabTimelineView` gets no index at all, the same call
  its missing beat-snap button makes.
- **The transport's own readout (`time-panel`'s `time-label`) ignores the setting entirely** and is
  always timecode plus frames. It is the one readout attached to no ruler, and the one place that
  has to answer "where am I" with both halves at once - the time to hear the level against and the
  frame to address it by. A timeline's own `timeline-time-label` does follow its ruler, since it
  labels that ruler's own space.
- **A playhead readout never spells a bar** (`TimeTextFormatter.ForReadout`): it sits wherever the
  clock left it, so "11.3" would name the beat it is nearest rather than where it is.
- **`FrameUtils.ToTimeText` delegates here** and keeps its own `MM:SS.FF` shape through one
  parameter - the inspector's frame captions read that, and it is not the author's setting.
- Player-facing surface: Settings > Game Editor > Timeline, and a **secondary press on the
  transport's `time-label`**, which opens the same four as a context menu - it sets what the RULERS
  spell, not what that label spells, and hangs there because that is where an author is already
  looking at time. The left button on that label was already spoken for - a tap opens the numeric
  input window, a drag scrubs - and that window stays a FRAME field whatever a ruler spells, since
  it opens a number pad on a phone and a colon cannot be typed into one.

## The playhead, markers and per-frame cost

- **Everything showing the playhead binds two ways, and only the user's direction may notify.** A
  frame number is a *snapped* time, so writing one back into `PlayData.timeLevel` throws away
  whatever the clock had accumulated past that frame's start. Do that on a timer and the master clock
  bleeds real time: the level ran ~11-15% slow, and audio (which correctly follows the DSP clock)
  hard-resynced every ~17 frames - heard as a stutter, and chased through two rewrites of
  `GamePlayer`'s `AudioProvider` before the cause turned out to be here. Three bindings had it, all
  now split into a notifying user path and a silent mirror path:
  - every timeline's `SyncArrowFromPlayData` → `TimeArrowDrawer.SetFrameWithoutNotify`
    (`OnArrowFrameChanged` stays the user path, as does `SetCurrentFrame` navigation),
  - `EditorView.Tick` → `FrameLabelField.SetFrameWithoutNotify` + its `FrameEdited` subject,
  - the same for `SpeedLabelField.SetSpeedWithoutNotify` / `SpeedEdited`, since that one quantizes
    to `FrameRules.SpeedStep` on the way in.

  `_timelineProgress` was always correct (`SetValueWithoutNotify`) - copy that shape. Anything new
  that mirrors `PlayData` into the HUD or a timeline must not report it as an edit.
- **Timeline drawers** never touch `VisualElement.style.left/top` for per-frame movement - always
  `style.translate` (transform-only, doesn't invalidate layout). Width/height changes are gated
  behind an explicit "did scale/data actually change" check for the same reason (see any
  `Drawers/*.cs` `Draw()` method for the pattern: pool `Rent`/`Release` by a `_needed` vs `_active`
  diff, then position every needed element every `Draw`).
- **A marker is level-global; a timeline's frame space may not be.** `GameEvents.Markers` frames are
  always level frames, and `MarkersDrawer` draws them on Level/Audio (where that IS the frame space)
  *and* on Local (where it is not). Local rebases every marker onto the bound object's/track's own
  span and **drops the ones outside it** - a marker the selection can't reach doesn't exist on that
  timeline, it isn't merely scrolled off. That conversion lives in two places that must stay in
  lockstep - `TimelineMarkerMath.CollectLocal` (what is drawn) and `LocalTimelineView
  .CollectSnapFrames` (what a drag snaps to) - and a global frame fed to either raw puts the marker,
  or the key snapped to it, on the wrong frame. Events draws no marker layer: markers already have
  their own lane there, and they carry their authored color through `GetItemTint` instead.
- **Moving the playhead is `MarkArrowDirty`, not `MarkDirty`.** A full `BaseTimelineView.Redraw`
  queries the segment tree and walks every drawer's pool, and a pool `Rent`/`Release` flips
  `display`, which invalidates the whole timeline's layout - for a cursor that moves on *every*
  changed frame (scrub, playback) across all four timelines. No drawer other than `TimeArrowDrawer`
  reads the current frame, so `MarkArrowDirty` redraws that one alone; a `MarkDirty` arriving
  afterwards upgrades the already-scheduled pass to a full one (never the reverse).
- **Per-frame UI work is gated on real visibility, and "real" means the ancestor chain.** A
  collapsed panel or an unselected tab keeps ticking a view's scheduled items and its VContainer
  `Tick`, while a hidden subtree's own layout stays frozen - so `resolvedStyle.display` *on the
  element itself* still reads `Flex`. Use `Shared`'s `VisualElement.IsDisplayedInHierarchy()`.
  Nothing notifies an element that an ancestor became visible again (a restored layout identical to
  the frozen one fires no `GeometryChangedEvent`), so a skipped update records a debt and a cheap
  parent-chain poll repays it - see `BaseTimelineView.PollVisibility` /
  `FrameHierarchyView.CheckBecameVisible`.

  **A timeline's poll LATCHES BOTH DIRECTIONS and therefore runs unconditionally**, where the
  hierarchy's still starts only after a skipped update. Nothing notifies an element that an ancestor
  HID it either, and a hidden timeline that keeps its last draw goes on costing UI Toolkit's own
  `UpdatePanels` walk exactly what it cost while it was open (`Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md`) -
  so on the way out it calls `ITimelineDrawer.ReleaseAll` on every drawer and sets `_redrawMissed`.
  Waiting for a `MarkDirty` to notice would never happen with the editor paused, which is the state
  the cost was reported in. One parent-chain walk five times a second, per timeline, buys both
  halves.

## Drawers (`Timelines/Drawers/`)

`ITimelineDrawer` implementations - grid lines, frame labels, lane labels, clip/point items, the
playhead arrow, the level's markers - each independently pooled/virtualized.

- **A drawer creates all its layers in `Initialize` and creation order is z-order per container**,
  so ONE registration index serves every layer a drawer owns. `MarkersDrawer` is the second one
  owning **two** layers (a line in the content + a flag in the ruler): the line must sit below the
  clips (register before `TimelineItemsDrawer`), which puts the flag layer below `FrameTextDrawer`'s,
  where a full-height flag would hide behind the numbers. Anchoring the flag to the ruler's BOTTOM
  instead of filling it makes the relative order stop mattering (the trick
  `TimeArrowDrawer.CreateFrameBar` uses too). Two drawers, one per container, were rejected: they
  duplicate the whole pool/diff loop.
- `TimelineItemsDrawer.cs` is the one that punches above its size: clip/point rendering (points at a
  pinned pixel width, see `PointWidthPx`), click resolution via a point-query against the same
  spatial tree, and the drag-to-move gesture (threshold, cosmetic live-preview, commit as
  `ItemsDragged`).

### Drawing a lot of clips (`TimelineItemsMesh` + `TimelineItemsDrawer.NeedsElement`)

A `VisualElement` per clip is a cost that grows with the LEVEL, and it is paid in a paused editor
with nothing moving: style resolution, a layout entry, a clipping context and a draw range, per
clip, per frame. A level whose objects are collapsed onto a handful of layers and frames - the
usual shape of an imported community level - puts thousands of them on screen at once, which is
where that stops being affordable. **Two draw paths therefore share one drawer.** The measurements
behind the mesh path and the occlusion sweep are in
`Docs/Plans/TIMELINE_ELEMENT_COST_PLAN_COMPLETED.md`.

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
  is also why `SetItemSelected` marks the view dirty: selection decides which path an item takes.
- **The release pass runs AFTER the draw pass** for the same reason: "does this id need an element"
  is not answerable from the viewport query alone - a clip that merely got too small is still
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
  across sessions - and culling has to name the winner of an overlap. The rule is **a wider clip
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
- **A rebuild REPLACES the spatial index in one call**, `BaseTimelineView.RebuildTimeline(items)`,
  and every one of the five timelines hands it its own `_items` dictionary - which is what that
  dictionary always held. It replaced `ClearTimeline()` (a `Dispose` + `new` of the whole native
  index) plus one `AddTimelineItem` per item (a sorted insert, so a tail shift each, plus a shift of
  every lane after one that outgrew its capacity). See `Shared`'s AGENTS.md on `TimelineSegmentTree`
  for `Build`/`Clear`/`LaneMaxWidth`. `AddTimelineItem`/`RemoveTimelineItem` stay for the one
  incremental caller (`LevelTimelineView.UpdateTestItem`).
- **Anything allocated per rebuild is a field instead**, since a rebuild runs after every applied
  operation: `BaseTimelineView._rebuildBuffer` and `LevelTimelineView._spanResolveCache` are fields
  rather than being `new`'d with one entry per object in the level, per edit.

### A lane label is a name or a number, and it truncates rather than shrinks

`LaneTextDrawer` serves all five timelines out of one `Config`, and three things about its labels
are decisions:

- **The font follows the lane's height** (`FontHeightRatio`, 0.6, clamped to 8-30px), and the two
  templates (`TimelineLaneText.uxml`, `TimelineLaneGroupText.uxml`) carry **no**
  `-unity-text-auto-size`. `best-fit 1px 30px` answers a label too narrow for its text by shrinking
  the glyphs - to one pixel, since that is what the floor said - so on a phone's gutter a long track
  name became a grey smear and the `Ellipsis` this drawer sets could never fire: with auto-size the
  text always "fits". Raising a timeline's `laneHeight` is therefore also how its labels get bigger,
  which is what makes that one setting worth having.
- **The label is pinned to both edges of the gutter** (`left: 0; right: 0`). An absolutely
  positioned element with neither edge set is sized by its own content, which is the other half of
  why nothing ever truncated.
- **Alignment comes from the SOURCE, not the config** (`ITimelineLaneSource.CenterLaneText`). A lane
  that is a layer is a number - Global/Prefab/Audio - and it is centred with no gutter padding; a
  lane that is a track name - Local, Events, Beat - reads from the left and truncates on the right.
  The word `Layer` used to precede the number on the first three and was dropped: it is the same on
  every row, and on a phone it was the half that fit.

### Selecting an item reveals a READABLE edge, not its start

`BaseTimelineView.ScrollIntoView` asks `TimelineItemGeometry.TryResolveRevealScrollX` for the
smallest scroll that leaves `RevealWidthPx` (96px, four times `MinLabelWidthPx`) of the item on
screen, toward whichever edge is nearer. Scrolling an item "fully into view" is what it replaced:
for a clip longer than the viewport that meant jumping to its first frame - away from the stretch of
level the author was reading, to show a name that `ResolveLabelOffsetPx` slides into view from any
fraction of the clip anyway. An item already showing that much does not move at all, and one
narrower than the margin (every point item) is revealed whole.

### The marquee box (`TimelineMarqueeDrawer` + `TimelineMarqueeMesh`)

The only drawer that renders a GESTURE rather than the level's own content, which is what makes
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
  Local-tab mistake in "Lane height, the wheel and the two side views" above all over again. The
  cosmetic half is one WHOLE new field on the timeline settings group, which is what keeps its
  colours out of the "reads back as transparent black" trap.
- **Colours are deliberately not derived from the world border's pair.** That one is opaque black and
  white, right for a border around one object and wrong for an overlay covering half a timeline.
