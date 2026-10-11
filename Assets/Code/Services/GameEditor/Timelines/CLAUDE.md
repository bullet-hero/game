# CLAUDE.md - `Assets/Code/Services/GameEditor/Timelines`

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first - it carries the composition root, the folder
map and the assembly-wide conventions. This file is folder-local; every rule below is stated in full
in `Docs/Editor/TIMELINES.md`, under the section named in brackets.

## Folder index

- `Timelines/` itself - `BaseTimelineView` (the framework) and its six users: Level, Local, Audio,
  Events and Prefab in the bottom panel's `TabView`, and `BeatTimelineView`, the Beat window's strip
  outside it [The six timelines].
- `Utils/` - the `ITimeline*Source` data contracts and the pure math the views share (ruler, snap,
  drag, marquee, occlusion, fold rules, edge scroll, pick cycle), most of it tested from `Tests/`.
- `Drawers/` - one `ITimelineDrawer` per layer; it has its own `CLAUDE.md`.

## Invariants and traps

- **`BaseTimelineView.Config.laneHeight` and the timeline's three drawer configs are ONE number**,
  and it lives in `Settings/GameEditor/EditorSettings.asset`, not in the initializers [Lane height].
- **The main view clamps, the two side views copy what came out**: `SetHorizontal`/`SetVertical`
  read the main scroller back. `WheelScrollScale` is applied in `InitializeImpl`, never a
  constructor [Lane height].
- **Mode per timeline, snapping global, capability per timeline** - `TimelineToolModeService`,
  `SupportedModes` folded through `Resolve` ("unsupported behaves as Selection"); `OnModeChanged`
  carries the SCOPE, not the mode [Mode, gestures, commits].
- **The drawer performs the gesture, the view commits it**; the mode is latched at pointer-down
  (`_dragMode`), and an edge drag commits the same `OpLevel*Span` a typed number does [same].
- **A new tuning number is a plain field on `EditorSettings`, never a `*Drawer.Config` member** - a
  new struct field reads back as `0` out of every existing asset [Mode, gestures, commits].
- **Marquee clears on two rungs only** (an empty click, Escape), never on a tool change, and the
  early return in `OnItemPointerDown` must stay its first statement [Marquee].
- **A level surface guards itself against a template's ids** (`SelectionApplies`); a surface that
  resolves through `GameData.ActiveObjectScope` must not grow the gate [The six timelines].
- **A fold removes rows and never moves one**: hidden = any ANCESTOR folded
  (`TimelineCollapseRules`), a placement needs no special case, a hidden clip gives no lane, snap
  candidate or arrow target, and nothing a fold does is an edit [Folding a subtree].
- **Mirroring `PlayData` never notifies** (`SetFrameWithoutNotify` and its siblings): writing a
  snapped frame back into `PlayData.timeLevel` made the level run ~11-15% slow [The playhead].
- **A playhead move is `MarkArrowDirty`, not `MarkDirty`**, and drawers move elements with
  `style.translate`, never `style.left/top` [The playhead].
- **Visibility is `IsDisplayedInHierarchy()`**, and a timeline's poll latches both directions: on
  the way out it calls `ITimelineDrawer.ReleaseAll`; a hidden view defers its rebuild
  (`RebuildOrDefer`, repaid by `EnsureDataFresh`) [The playhead; The six timelines].
- **Markers are level-global**; Local rebases and drops them in `TimelineMarkerMath.CollectLocal`
  AND `LocalTimelineView.CollectSnapFrames`, which must stay in lockstep [The playhead].
- **Beat positions are derived (`BeatMath`), never stored**, and a segment is addressed by its
  `Span.StartFrame`. The take preview is a second `ITimelineBeatSource` so a provisional grid never
  becomes a snap candidate [The Beat window].
- **The Beat window sits outside `#container`**: a `#container`-scoped rule in `EditorStyle.uss`
  must list `#beat-view` too, or the window comes up unsized [The Beat window].
- **The ruler's line step is derived from its label step** (`SelectMinorStep`); the transport's
  `time-label` ignores `TimeFormat`, and a playhead readout never spells a bar [What a ruler
  counts in].
- **A timeline that draws nothing at all** is the overlay UI path (`OverlayUIPanelService` +
  `OverlayUICompositeFeature`) before it is `BaseTimelineView` [The six timelines].

## Docs

- `Docs/Editor/TIMELINES.md` - all of the above in full, plus the drawers.
- `Docs/Issues/BEAT_HISTORY.md` - why the Beat window replaced four surfaces.
- `Docs/Editor/ARROW_NAVIGATION.md` - the arrow keys across the hierarchy and the five timelines.
- `Docs/Editor/PREFAB_MODE.md` ("The Prefab timeline") - the Prefab tab from Prefab Mode's side.
