# Frame origin - why the timeline counts from one

> **Status:** built and shipped; recorded 2026-09-11. The convention it produced is stated in
> `Docs/Architecture/FRAMES_AND_SPANS.md`.

The record of moving the level format's frame numbering from 0-based to 1-based, in the core rather
than as a display offset. The convention itself is stated in
`Docs/Architecture/FRAMES_AND_SPANS.md`; this file is what that statement cost and what it ruled out.

## The decision

Authoring, the frame counter read `0` at the start of a level. The fix had to be in the CORE: the
number an author reads off the playhead, the number the model holds and the number in the file are
one number, and a `+1` applied at the UI boundary would have made three numbers out of it - every
log line, every JSON key, every bug report and every third-party tool reading the open format would
have disagreed with the editor.

Local keyframe frames moved with it. A keyframe's `Frame` is local to its owning object's span and
the keyframe inspector shows exactly that number, so leaving local frames 0-based would have put the
zero back in front of the author in a different window. **Any number called a frame starts at one.**

## Why it was affordable

Every RELATIVE frame computation is invariant under a uniform shift of the origin: `FrameDuration =
End - Start`, `Contains`, `Overlaps`, `CompareTo`, `ClampedInto`, keyframe ordering and the binary
searches over it, `Frame2Id` (a `NativeIntervalIndex` keyed by interval, not an array indexed by
frame) and `ColorCurvesGroup` (a dictionary keyed by frame). Two independent sweeps over `Core`,
`GamePlayer` and `Shared` found **no buffer allocated per frame-count and indexed by frame** - the
one exception is the warm bot's slot lattice, below.

So the shift concentrated in a handful of boundary definitions plus every place a literal `0` had
been written where "the first frame" was meant.

## What it bought beyond the counter

- **The format lost its only off-by-one.** `FrameSpanConverter` used to write an anchored start as
  `-(start + 1)` purely because `start` could be `0` and `-0` exists in neither JSON nor BSON. With
  `start >= 1` the negation stands on its own. The same hack lived in `JsonPrimitives`, the
  generated JSON codec, and had to be kept byte-identical to it; both are simple now.
- **`FrameRules.NoFrame` (zero) became available** as the one number meaning "there is no frame
  here", replacing frame-valued `-1` sentinels across the editor, the beat window, statistics and
  the framerate remapper. `-1` stays where it means a missing INDEX, which is a different question
  that is often asked by the neighbouring method.
- **Three latent defects surfaced**, all of them pre-existing conflations of a frame with a count:
  - `BeatTapMath` treated `timeLevel * framerate` - an elapsed distance recorded by
    `BeatTapService` - as a frame number.
  - `SpanFitGenerator` capped a parent's expansion at the timeline's LENGTH rather than at the
    boundary past its last frame, so a parent could never reach the level's final frame.
  - `FrameSpan.FromBounds` computed the duration BEFORE clamping the start, so an out-of-range start
    silently LENGTHENED the span (`[0, 100)` came back as `[1, 101)`, overlapping whatever sat at
    100). It clamps the start first now: the caller's END is what survives.

## The all-zero default that used to be a frame

The one failure the whole suite did not catch, and the shape to look for if the origin ever moves
again: a struct whose ZERO VALUE was a legal frame.

`RectInstance.DefaultInframe` was `new()`. An inframe object - the avatar, every editor gizmo, the
menu arena's hazards - is not on the timeline and has no span, so it stands in with that struct and
gets `startFrame = 0`. `FrameMath` nevertheless evaluates it through the same `FrameUtils
.ToLocalFrame` an authored object goes through, and that asserts against `MinFrame`. Every inframe
object therefore threw on the first frame, from inside `BuildInstancesJob` - a parallel job, so the
exception aborted the batch and NOTHING rendered. The menu drew empty and the editor logged
"Frame must be at least 1" once per frame; neither symptom names a frame origin.

Nothing pinned it because a default is not a call site: no test constructs `DefaultInframe` and no
signature mentions a frame. The stand-in is the smallest legal span now
(`[MinFrame, EndBoundaryOf(1))`), and `RectInstancesGroupTests
.AddInframe_CachesASpanTheFrameMathWillAccept` is what fails if it regresses.

The same question is worth asking of any type that reaches playback without going through a
`FrameSpan`: `FrameSpan` itself is biased so its zero value is legal, but a hand-rolled cache beside
it is not.

## What was NOT shifted, and why

`FrameRules` names three kinds of number and only one of them moves.

| Kind | Shifts | Examples |
|---|---|---|
| **Frame** - a position | yes | `Keyframe.Frame`, `Marker.Frame`, `Checkpoint.Frame`, `FrameSpan.StartFrame`, `PlayData.frameLevel`, `BestRun.Frame`, `EffectData.StopLocalFrame` |
| **Count** - a length | no | `FrameDuration`, `BucketFrameDuration`, `LongestCleanFrames`, `TailFrames`, a generator's `warnFrames` |
| **Delta** - a difference | no | `BeatSegment.Offset`, every drag's `deltaFrame`, `StaggerGenerator`'s stride, `FrameScrubMath` |

Two more that look like frames and are not: `TimelineBarRulerMath`'s bar and beat numbers were
**already** 1-based (a musical counter an author says out loud), and lane indices are indices.
Shifting either would have been a double shift.

The conversion split follows the table: `FrameUtils.ToFrame`/`ToTime` take a position and carry the
origin; `ToFrameCount`/`ToSecondsCount` take a length and carry none.

## A frame is a name, a timecode is a measurement

The distinction the origin move made necessary, and the one that settles every question about how a
frame is displayed. **A frame is a CELL with a name**; names count from one, because the first of
anything is the first. **An instant is a POINT on the time axis**; measurements count from zero,
because nothing has elapsed at the start. Frame `f` names the cell covering
`[(f-1)/fps, f/fps)`, and the timecode of frame `f` measures the instant that cell BEGINS.

So `TimeTextFormatter` prints `MM:SS.FF` with every field counting from zero, the frame field
included. That field is not a frame number however much it looks like one: it is the subdivision of
a second, exactly as the seconds field subdivides a minute. At 60 fps the timeline's first frame is
`0:00.00`, its sixtieth is `0:00.59` and its sixty-first is `0:01.00`.

It was spelled `.01` through `.60` first, on the reasoning that "a frame is a frame wherever it
appears". Two things refuted it. **Truncation lied**: `0:00.60` cut down to `MM:SS` claims a second
that has not passed, so the short form stopped being a prefix of the long one. And **no editor
anywhere spells a timecode that way** - SMPTE, Premiere, Resolve and Avid all run `:00` to
`:fps-1` - so the one field an author already knew how to read was the one that disagreed with
everything they knew.

`FrameDigits` follows: measured against one below the framerate, since that is the field's largest
value.

The same split answers the ruler. A ruler labelling TIME marks the instants a second begins, which
are frames 1, 61, 121 - anchored on the timeline's first frame. A ruler labelling FRAME NUMBERS
marks the cells an author counts, which are 50, 100, 150 - anchored on zero, with the mark that
lands on zero drawn on frame 1, since zero is not a cell. `TimelineRulerMath.AnchorOf` is that one
decision, and both drawers take it.

A DURATION is neither: `600` frames at 60 fps last exactly `0:10`, and that is `ToSecondsCount`,
never the timecode of a frame. Printing a length through the frame path is what made a ten-second
level read as nine in the browser.

### The readout spells its sub-second field in milliseconds

The one place the two kinds of number stand side by side, and therefore the one place the correct
answer still reads wrong. A playhead readout sits next to the frame NUMBER field: on frame 60 that
field says `60` while a correct timecode says `.59`, and an author sees one quantity contradicting
itself rather than two different measurements. Nothing about either number is wrong, so nothing
about either number can be fixed - what has to go is the false correspondence.

So the readout (`TimeTextFormatter.Format(..., subSecondAsMillis: true)`) prints `0:00.983` where
the ruler prints `0:00.59`. Milliseconds cannot be mistaken for a frame number, and no precision is
lost: the exact sub-second position IS the frame number, which is already on screen. A RULER has no
frame number beside it and keeps the frame field.

### A label sits over the cell, a line sits on the boundary

The last consequence of the same distinction, and it decides where a number is DRAWN rather than
what it says. A grid line marks the boundary where a frame begins; the number names the frame, which
is the cell to the right of that boundary, so it is centred half a frame further along. Invisible
where a frame is a pixel wide and exactly right where it is not.

The two dim red lines are boundaries too: the leading edge of frame `MinFrame` and the trailing edge
of the last one, which is the end boundary rather than a frame. Doubling the whole grid into
per-cell pairs was considered and rejected - a boundary is shared by the two cells it separates, so
the second line of every pair carries nothing and at any real zoom the pairs merge into noise.

## The one place a frame really is an index

The warm bot's planning lattice: `WarmMath.SlotCount(frameDuration, stride)` sizes the slot arrays
off a frame COUNT while `SlotToFrame`/`FrameToSlot` address them by frame. Anchoring the lattice on
zero while the timeline started at one left the last legal frame one slot past the end of the
arrays. It is anchored on `FrameRules.MinFrame` now, and `ReflexMath.SnapAnchor` /
`ReflexLookahead.BuildSlot` take the same rebase.

## A SPAN is absolute; only a KEYFRAME is local

Two places had written down the opposite - that a child's span is stated relative to its parent's -
and both acted on it by moving a root's span and leaving its children where they were. It is not
true and never was: `FrameSpanFitMath` clamps a child's `StartFrame` against its parent's *by
numeric comparison*, `TryResolve` asks whether the two spans `Overlaps`, and the root `AGENTS.md`
invariant says a child's span must lie INSIDE its parent's - all of which are statements about one
shared timeline. What is local to its owner is a keyframe's `Frame`, and nothing else.

**What the belief cost.** `PrefabPackUtils.Pack` normalized only the roots onto the template's
timeline while `PrefabMaterializer.ApplyPlacementFrameOffset` adds the placement's start back onto
EVERY copy, so packing a selection that started at frame F pushed every child F - MinFrame frames
later - out of its own parent. `LevelState`'s two halves then disagreed by more than the object's
whole lifetime: `Ids.Frame2Id` takes the RESOLVED span (an anchored child is clipped back onto its
parent's edge rather than dropped, see `FrameSpanFitMath.TryResolve`) while
`RectInstance.startFrame` stays AUTHORED, so the object was scheduled on frames that precede its own
start and `FrameUtils.ToLocalFrame` asserted `Frame must be at least 1` out of `BuildInstancesJob`.

**The second exception is a symptom, not a second bug**, and it is worth knowing because it names a
different subsystem: `BuildInstancesJob` also WRITES `ParentFrameIndexes`, so a throw at index N
leaves every later index in that batch holding the previous frame's values. The parenting job then
walks a stale chain and reports `Parent chain is deeper than LevelPlayerSettings.MaxChildInherit`.
Any assertion out of `BuildInstancesParentingJob` that arrives together with an exception from
`BuildInstancesJob` is downstream of it - fix the first one and look again before diagnosing depth.

**`ObjectSubtreeUtils.Materialize` held the same belief and was fixed the same way.** A paste onto
a different frame moved each root and left its children where they were, so pasting a parented
selection anywhere but its own start frame silently lost the children - unanchored ones stopped
playing, anchored ones reached the same `Frame must be at least 1` assertion. The LAYER offset stays
root-only there, and that asymmetry is the whole point: a layer really is parent-relative
(`LayerMath.GetGlobalLayer` sums the chain), a span really is not.

## The diagnostic that is worth repeating

**Set `FrameRules.MinFrame` to a value that is neither 0 nor 1 - 7 works - and run the SDK suite.**
Anything that fails for a reason other than a literal expectation is code that still has an origin
baked into it.

Run once during this change, it caught a real defect: `LastFrameOf`/`CountOf`/`EndBoundaryOf` had
been written as the identity, which is true only at origin 1. Sixty-four failures dropped to
twenty-three the moment they were expressed against `MinFrame`, and every one of the remaining
twenty-three was a test legitimately pinning a literal number.

This is also why the test suites speak in OFFSETS. A fixture's own `F(offset)` helper puts a number
on the timeline and the assertions read as distances, so a test says what the code DOES rather than
where the timeline starts. `BH.SDK.Tests.FrameOriginTests` is the single fixture that pins the
origin itself - deliberately the only one, so moving it again is a handful of failures in one file
rather than a thousand everywhere.

## What this changed about existing content

No migration, per the SDK's no-migrations rule - the game has no players. But three consequences are
worth knowing before comparing anything to a measurement taken earlier:

- **Every random value in every existing level changed.** `RandomKey` hashes `Frame` and
  `StartFrame`, so shifting the coordinates rerolls everything addressed by them. A bot-corpus
  measurement from before the change is not comparable to one after it.
- **Beat segments are identified by their start frame**, so every segment id shifted. Undo graphs and
  autosaves recorded before the change do not replay against a renumbered level.
- **Statistics files** key `DeathsByCheckpoint` on a checkpoint frame and store `BestFrame`; existing
  ones read back mis-keyed and one frame low.

## `FrameUtils` inside Burst: diagnose and clamp, never throw

`FrameRules.Assert*` THROWS, which is right in a managed operation, a converter or a validator: the
exception reaches `ErrorReportService` and the author gets a report screen with something to send.
`FrameUtils` helpers inline into Burst jobs instead, where the same throw takes down the whole batch
mid-frame rather than one object, and in a Burst player build takes the process with it. So every
`FrameUtils` entry point diagnoses and clamps - wrong-at-worst and bounded, the trade
`BuildInstancesParentingJob` makes for an over-deep parent chain.

- `UnityEngine.Assertions.Assert` is `[Conditional("UNITY_ASSERTIONS")]`: in a Release player the check
  and its arguments are gone and the clamp is all that survives (one `math.max`).
- The assert messages MUST stay literals: an interpolated one is rebuilt per object per frame and keeps
  the caller from Burst-compiling at all.
- **`ToLocalFrameClamped` is the render path's twin of `ToLocalFrame`, not a duplicate.** A resolved span
  can begin before the authored one when its START IS ANCHORED: `FrameSpanFitMath.Fit` puts the edge on
  the parent's, `Ids.Frame2Id` takes that resolved span, and the instance's `startFrame` stays authored
  because keyframes are stored local to it. Such an object is legitimately drawn on frames before its
  authored start (two BG tiles anchored on both edges, authored start 19 under a parent starting at 1,
  threw "Frame must be at least 1" on frames 1..18 on load). Clamping holds the first keyframe, which is
  what an anchor means. A local frame below the first is LEGAL there and passes in silence; through
  `ToLocalFrame` it is a defect and is reported. Losing that split makes every anchored object log an
  assertion on every frame it is drawn early.
