# Beat grid — design record

> **Status:** built and shipped; recorded 2026-09-08. Editor-side rebuild - the data model did not
> change.

The level's tempo map: what it is, why the authoring UI was rebuilt around one window, and which
alternatives were rejected on the way. The data model has not changed; this is a record about the
editor.

Read `Assets/Code/Services/GameEditor/Timelines/CLAUDE.md`'s "The Beat window" section for what shipped, and
`Assets/Plugins/BulletHeroSDK/Models/Game/CLAUDE.md` and `BeatMath` (SDK `Utils/`) for the model.

---

## 1. What the beat grid is

Authoring metadata, not a game mechanic — the same call *Project Arrhythmia* and *Geometry Dash*
both make. **Nothing in `GamePlayer` reads it.** It exists so an author can place content on the
music, and so generators can act on the beats the author actually sees.

`GameEvents.Beats` is a list of non-overlapping `FrameSpan` segments (`BeatSegment`), each a stretch
of constant tempo: `Bpm`, `Offset` (phase, in fractional frames), `BeatsPerBar`, plus a `Name` and a
`Color4`. A span list rather than a keyframe track because a keyframe track cannot express a **hole**
— an intro with no percussion, a break, the tail after the song — while its last point would reach
to the end of the level.

Where the beats fall is derived, never stored (`BeatMath`), rounding from each segment's own start
rather than accumulating, so the error stays at half a frame instead of growing per beat.

## 2. The state it was in

The feature shipped in `8b9fd72b` and worked. Nobody could tell how to use it, and the reasons were
structural rather than cosmetic — it was spread over **four independent surfaces**, none of which
showed the whole:

1. **Left panel, `beat-tab`** (`BeatPanelView`) — the tapper (TAP / `T`), *Create from taps*,
   *New segment*, *Clear all*, and a list of segments.
2. **Right inspector, `inspector-beat-tab`** (`InspectorBeatView`) — the selected segment's fields
   (Name / Span / BPM / Offset / BeatsPerBar / Color) **and a second tapper**, *Apply taps*.
3. **The Beat lane on the Events timeline** — segments as clips, with Edges / Scissors / slip.
4. **The `timeline-beat-snap` toggles** on four timelines.

What that cost, concretely:

- **The tapper was split in two over one history.** `BeatTapService` is one list with two consumers:
  the left panel committed the taps as a new segment, the inspector re-phased the selected one with
  them. Because the two buttons were never on screen together, that they drew on the same taps was
  invisible, and so was which of them a given moment allowed.
- **The feature could not be found.** `EditorCommandIds` carried **no beat entry at all**, so the
  command palette — the editor's own index of what it can do — did not know beats existed. Apart
  from the two tabs, `t` was the only way in.
- **Nothing was previewed.** `BeatTapMath.TryFit` already returned the tempo, the phase, the span
  **and** `MeanErrorFrames` ("how steady the hand was, which is worth showing rather than hiding",
  says its own comment). None of it was shown. The only way to learn what a take was worth was to
  commit it, look at the result, undo, and tap again.
- **The left panel held a `TabView` of two tabs** for this, so the hierarchy shared its panel with a
  feature most sessions never touch.

## 3. The constraint that had to be lifted first

`BeatPanelView`'s header stated, as a design decision, why the tapper was **not** a modal:

> tapping means watching the playhead and hitting a button in time with the music, over and over,
> while nothing is selected yet — so it cannot depend on a selection, and it cannot be a modal that
> has to be dismissed before the result can be looked at.

That is correct, and it rules out any window that merely *contains the tapper*. It does not rule out
a window that contains **the playhead, the waveform, the grid, the segments and a live readout of the
take in progress** — because then there is nothing behind it left to look at. That is the whole
design: the constraint is lifted by making the window self-sufficient, not by overriding it.

## 4. Alternatives rejected

- **A non-blocking card over the editor.** Cheaper — no strip of its own, and the real timeline stays
  visible underneath. Rejected on two counts: every modal in this project blocks, so it would be a
  new pattern maintained for one screen; and on a phone the card covers half the screen anyway, which
  is the case it was supposed to avoid.
- **A tab in Level Settings, beside History and Rules.** Cheapest of all, and beats genuinely are
  level metadata. Rejected because Level Settings is a full-screen overlay with no transport: tapping
  along with the music inside it is impossible, so the tapper would have had to stay outside and the
  split — the actual defect — would have survived the rewrite.
- **A purpose-built lightweight strip** instead of a real `BaseTimelineView` subclass. Rejected on
  inspection: `BeatGridDrawer` implements `ITimelineDrawer`, whose `Initialize` takes a
  `BaseTimelineView`, so reusing it requires one regardless. Everything else — pan, pinch, zoom, the
  frame↔pixel mapping, hit testing, the playhead, drawer pooling, the drag/trim/blade gesture — would
  have been rewritten, and it would have created a **second place where a beat segment is drawn and
  edited**, which is exactly the pairing `TimelineBeatMath`'s own header warns against.
- **Deleting the inspector's Beat tab outright.** Rejected once the Events lane was kept:
  `EventsTimelineView` opens that tab on a pick, and its comment says why — without it "the click
  appears to do nothing but highlight". The tab shrank to a readout and a button instead.
- **Collapsing the left panel's one-tab `TabView`.** Deferred, not rejected: it costs a header band
  and nothing else, the panel's close button rides that same band, and the left panel is where a
  second tab would go next.

## 5. What shipped

One full-screen editor modal, `BeatWindowView`, modelled on `generators-view` — a working surface,
not a question — carrying:

- its own **time strip** (`BeatTimelineView`, the sixth `BaseTimelineView` and the first outside the
  bottom panel's `TabView`): two lanes, the level's audio as read-only waveform clips and the beat
  segments as editable ones, with the grid drawn across both;
- its own **transport** (play/pause, a frame readout, a scrub slider), because the level keeps
  playing and the author must be able to stop and rewind without closing the window;
- **one tapper with both destinations side by side**, *Create from taps* and *Apply to selected*,
  their availability decided by `BeatCommitPolicy`;
- a **live readout and a ghost grid** for the take in progress (`BeatTapPreviewSource`);
- the segment list, the create/clear buttons, and every field the inspector used to hold.

Entry points: a toolbar button in the right-anchored group (a fourth row), the `Open Beat Grid`
command, and `shift+t` beside `t`'s tap.

Kept unchanged: the Events lane, the four snap toggles, every `OpLevelBeat*` operation. **No new
operation was added.**

## 6. Decisions inside the window

- **The level plays while it is open, and that is a requirement.** Taps taken on a stopped clock all
  land on one frame, `BeatTapMath.TryFit` returns false, and the tapper refuses. A window that paused
  on open would break the one gesture it exists for. `GeneratorsView` is the precedent for touching
  playback not at all.
- **`T` fires only while the window is open** (`BeatTapService.IsCapturing`). Taps accumulating with
  nothing on screen to show them — no count, no tempo, no undo — was the old panel's real defect, and
  a key that fires from anywhere is what made that state reachable. The flag lives in the service
  rather than the subscription moving into the view, because the focused-text-field guard needs the
  panel root and splitting the two would restate it in a view.
- **The ghost grid is a second `ITimelineBeatSource`**, not a mode of `TimelineBeatBinding`. That
  binding also answers what a drag SNAPS to, and a provisional grid must never become a snap
  candidate. Its lines come from `TimelineBeatMath` over a one-element segment list, which is what
  makes "the ghost is exactly what you will get" structural rather than a claim.
- **The strip carries no `timeline-beat-snap` button.** Its subject *is* the beat grid, so snapping a
  segment to it would be snapping it to itself. The ordinary magnet stays — a segment edge catching a
  marker or an audio clip's edge is a real answer. Same shape as the Prefab tab's own omission, for
  the opposite reason.
- **Read-only** (the history walk) drops the commit buttons through the same policy and greys the
  field block. `LevelEditor.IsLocked` refuses the operations either way, but a field that accepts a
  number and silently discards it is worse than one that will not take it.
- **`AudioWaveformPainter` was lifted out of `AudioTimelineView`** rather than copied: the mapping is
  the inverse of `BuildAudioJob`'s, and a second hand-written version would be a second thing to keep
  in step with playback.

## 7. What is tested, and what is not

Two new pure seams, both in `Services.GameEditor.Tests`:

- `BeatCommitPolicyTests` — every combination of taps, fit, selection, level and read-only. This is
  the rule the whole "self-explanatory" claim rests on, and it is pure precisely so it can be tested
  without a level, a panel or a tap.
- `BeatTapPreviewSourceTests` — the preview's one real failure mode is lying about what a commit
  would produce, so the tests compare its lines against the committed grid's for the same numbers.

Deliberately **not** written: a `BeatWindowMath` for the strip's frame↔pixel mapping. That mapping is
already owned by `BaseTimelineView`, `TimelineRulerMath` and `TimelineItemGeometry`; a fourth copy
would be the very defect this project's timeline docs warn about.

Unchanged and still green: `GameEditor.Tests/BeatSegmentOperationTests` (which is the regression net
behind "no new operations") and `Services.GameEditor.Tests/BeatTapMathTests`.

## 8. Localization

Ten keys were added and three renamed. The renames keep their ids, so both translations and every
UXML binding survived:

- `hint_editor_beat-panel_header` / `_body` → `hint_editor_beat-window_header` / `_body`
- `editor_beat_text` → `editor_beat-window_title` (value changed to "Beat Grid" / "Сетка долей")

Left in place but no longer referenced, deliberately rather than deleted — they carry translated text
and an unused entry costs nothing: `editor_beat_tab`, `editor_inspector-beat-apply_taps` and its
tooltip, `editor_inspector-beat-taps_status`, `editor_inspector-beat-taps_count`.

Keys were written straight into the table and the CSV exported afterwards, never added by importing
the CSV — see `Assets/Addressables/CLAUDE.md` §7 for the measurement behind that rule.
