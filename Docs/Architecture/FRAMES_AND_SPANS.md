# Frames, spans and the timeline

Split out of the project's root `CLAUDE.md`, which keeps the summary and links here.

One convention, expressed by a type rather than by agreement: a frame position, a lifetime and the
timeline's ends are all answered by `FrameRules`, `FrameUtils` and `FrameSpan`, never by arithmetic
written in place. A pair of loose `StartFrame`/`EndFrame` ints that playback read as inclusive and
the editor as half-open is the failure this replaces - two objects authored back to back both
rendered on the frame they shared. `Docs/Issues/FRAME_ORIGIN_HISTORY.md` is the record of moving the
origin to one.

## Numbering

- **THE TIMELINE COUNTS FROM ONE.** Frames are `1 … FrameDuration`; frame `f` covers
  `[(f-1)/fps, f/fps)`, so frame 1 begins at t = 0 and audio needs no compensation. The number an
  author reads off the playhead, the number the model holds and the number in the file are the same
  number - there is no display offset anywhere, by design.
- **A frame is a cell, time is a boundary.** A timeline of `FrameDuration` frames holds
  `1 … FrameDuration`; `FrameDuration + 1` is the end boundary, not a frame. The playhead sits on a
  cell, the loop end and the ruler's right edge on the boundary. Never write that relationship by
  hand: `FrameRules.LastFrameOf` / `CountOf` / `EndBoundaryOf` are the three derivations. Spelled
  out in place ("the last frame of a timeline N frames long" as `N - 1`), it is one more site to find
  and invert the next time the origin moves.
- **Three kinds of number, and only one of them shifts.** A **FRAME** is a position and starts at
  one. A **COUNT** is how many frames something lasts. A **DELTA** is a difference between two
  frames. Confusing the first two is the failure mode of this whole area, which is why
  `FrameUtils` carries `ToFrame`/`ToTime` for a position and `ToFrameCount`/`ToSecondsCount` for a
  length rather than one pair for both.
- **`FrameRules.NoFrame` is zero and is never a frame.** It is the answer when there is no frame at
  all: a lookup that found nothing, a field not yet set, a level holding no content. It is NOT an
  index sentinel - `List.IndexOf`, enumerator cursors and the blob's null-length prefix keep their
  own `-1`, and the two often sit in neighbouring methods.

## `FrameSpan`

- **`FrameSpan`** (`BH.SDK.Models.Primitives`) is the only lifetime type: half-open
  `[Start, Start + Duration)`, always `Start >= FrameRules.MinFrame` and `Duration >= 1` - no illegal
  value is representable, since the constructor clamps and BOTH fields are stored biased by their own
  floor. That bias is what makes the all-zero bit pattern the smallest LEGAL span rather than an
  illegal one, which matters because `default(T)`, `Reset()`, an unassigned struct field and a
  converter degrading a corrupt file all produce it.
- **Two packed ints, with the two anchor flags in their sign bits** (`FrameRules.MaxFrameDuration`
  is ~2^20, so bit 31 is provably free). The wire form is always exactly two numbers, each negated
  when its own edge is anchored (`FrameSpanConverter`) - the in-memory packing never reaches the
  file, and since no legal number is zero the negation needs no offset at all.
- **`FromBounds` clamps the START before taking the length**, so an out-of-range start loses the
  illegal end instead of silently lengthening the span.
- **A local frame is a frame, not an offset.** A keyframe's `Frame` is local to its owning object's
  span, and the span's own first frame is local `FrameRules.MinFrame` - `FrameSpan.ToLocalFrame` /
  `ToGlobalFrame` are the only conversion. This is what the keyframe inspector shows, and it is why
  the origin moved in the first place.
- **`LastFrame` converts a half-open span to an inclusive one**, and the only consumer is `Core`'s
  `IdsGroup`, which feeds the vendored interval tree - that tree matches on `[From, To]` with both
  ends included and has no half-open query. Nothing else may convert.
- **Blending never involves a span.** `FrameMath.GetLerpT` interpolates by time between two
  neighbouring keyframes; the span only clips which frames exist.

## Containment

- **A child's span must lie inside its parent OBJECT's**; a root object is *not* bounded by the
  level's own length - running past the end of the level is legal, it simply never plays.
- **Inside a PREFAB TEMPLATE there is exactly one root object and it is `Prefab.Root`**: everything
  else hangs off it, whether it says so or leaves the reference unset, so it has a parent object like
  any other and is clipped and anchor-resolved against `Root.Span` (which is the template's whole
  timeline). `FrameSpanFitMath` resolves that parent through `ObjectScopeExtensions.TryGetObject`,
  never through `Objects` - the root is a FIELD.
- **The runtime's failure mode for a violated child is that it is NOT DRAWN**: `BuildInstancesJob`
  tells an orphan (a child whose parent is absent from this frame) from a real root and clears its
  Active for that frame. Composing it against the scope root instead draws it at its own local
  transform, i.e. at the origin.
- **Silent either way, so containment is enforced by resolving on read, never by storing the
  clipped value**: `RectObject.Span` is the AUTHORED span and only an explicit edit of that object
  writes to it, while `Core`'s `FrameSpanFitMath.TryResolve` computes what it actually plays as
  (`false` = nothing of it plays), exactly like `LayerMath.GetGlobalLayer` computes an effective layer
  without collapsing `obj.Layer`. That is what makes shrinking a parent reversible.
- **The split runs through `LevelState` too, and swapping the halves is silent**: `Ids.Frame2Id`
  takes the resolved span, `RectInstance.startFrame` stays authored, because keyframes are stored
  local to it. `GameEditor`'s `SpanStateResync` re-mirrors a subtree after an edit.
- **Validation says nothing about an overhang**: it is legal authored data behaving exactly as
  designed, and reporting it (`GraphRule.ChildSpanOutsideParent`, removed) meant an issue logged on
  every load of a level that was fine. Fitting the lifetimes is an edit the author asks for - the SDK
  generator `mod_span_fit` (`SpanFitGenerator`).
- **No graph finding carries a repair**: every one of them is a content decision the author has to
  make, which is why `GraphIssue` has no fix machinery at all.

## Anchors

- **`FrameAnchor.Start`/`End` mean "this edge follows the parent's".** Moving a start onto the
  parent's own start anchors it - on the move, not on the state: an edge already sitting there whose
  anchor the author explicitly unticks stays unticked (`FrameSpanView.Emit`). Forcing on the state
  instead makes the Start toggle impossible to untick, since it re-ticks itself inside the very emit
  that cleared it.
- **An anchor decides what PLAYS, and only an animation is safe from it**: `FrameSpanFitMath.Fit`
  puts an anchored edge on the parent's edge and `TryResolve` feeds that resolved span straight into
  `Frame2Id`, so an anchored child stretches with a growing parent and keeps playing even when its
  authored span has drifted off the parent entirely - where an unanchored one would leave the level.
  What an anchor never touches is `RectInstance`, which carries the AUTHORED span, so it never
  retimes the animation it exposes.
- **What an EDITOR shows for an anchored edge is the PARENT's edge**, since nothing re-snaps the
  stored one when the parent is later edited - `FrameSpanFitMath.ResolveAnchors`, resolved on read
  like everything else here and shared by the two surfaces that answer it: the inspector's span block
  and the Local timeline's own length (a private copy of that answer drew 120 frames of ruler for an
  object stopping at 90). An UNANCHORED edge outside its parent keeps showing what the author typed.

## A level's length and a cut

Split out of `Assets/Code/Core/Utils/CLAUDE.md`, which keeps the summary and links here.

- **`FrameDurationMath`** answers "how long is this level, really". Everything it offers is derived
  from ONE scan for the last occupied frame (`GetLastContentFrame`, which answers `FrameRules.NoFrame`
  for a level holding nothing) - the length through `FrameRules.CountOf`, the exclusive end by adding
  one. That shape is deliberate: three functions each doing their own ±1 is what made this the easiest
  place in the project to put an off-by-one. Per-object keyframes are deliberately not scanned: their
  `Frame` is LOCAL to the owning object, so the object's own span already bounds them.
- **`ObjectSplitMath`** - where an object sits relative to a cut frame (`SplitSide`), for the editor's
  blade.
