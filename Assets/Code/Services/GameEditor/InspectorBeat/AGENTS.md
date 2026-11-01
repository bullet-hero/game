# AGENTS.md - Assets/Code/Services/GameEditor/InspectorBeat

Read `Assets/Code/Services/GameEditor/AGENTS.md` first - it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## InspectorBeat/

`InspectorBeatView`, a SIXTH right-panel tab root (`inspector-beat-tab`),
  bound to `BeatSelectionService` rather than to any keyframe routing: a beat segment is not a
  keyframe, it has a span and sits on no track. **It is a READOUT AND A DOOR, not an editor** - one
  `BriefInfoView` line plus an *Open Beat window* button. It used to hold every field a segment has
  and a SECOND tapper over the shared `BeatTapService` history, and all of that moved into the Beat
  window (see `Docs/Editor/TIMELINES.md`, "The Beat window"). Two things kept the tab from going with them:
  `EventsTimelineView` opens it on a pick, and without a tab that click reads as having merely
  highlighted the clip (its own comment says so); and `BriefInfoFormatter.ForBeat` carries
  `GraphRule.BeatSegmentsOverlap`, otherwise reachable only by reading the Rules tab.
