using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    // WHERE A PLACEMENT PLAYS ITS TEMPLATE FROM, as arithmetic with no level, no scope and no
    // editor around it. Every gesture that reshapes a placement is one of these four lines, and
    // they are here rather than inside the operations because the claim they make is testable only
    // in isolation: the content does not move.
    //
    // THE INVARIANT IS `Span.StartFrame - PlacementOffset`. A template-local frame k plays at
    // S + (k - 1) - O, for a materialized copy (PrefabMaterializer subtracts the offset from every
    // copy's span) and for the placement's own root-copied tracks alike (InstanceSpan below moves
    // the origin the same way). Trimming the start and cutting both move S and O by the same delta,
    // which is exactly why neither disturbs a single frame of what was already on screen.
    //
    // THE OFFSET IS BOUNDED BY THE SPAN'S OWN START, and that bound cannot be a property rule -
    // ClampOffset is where it lives. At O > S - MinFrame a copy's span start falls below the first
    // frame, where FrameSpan's constructor clamps SILENTLY and the animation's phase is lost.
    public static class PlacementTrimMath
    {
        /// <summary> The furthest into its template a placement standing here may start. </summary>
        public static int MaxOffsetFor(in FrameSpan span)
        {
            var room = span.StartFrame - FrameRules.MinFrame;
            return room < FrameRules.MaxPlacementOffset ? room : FrameRules.MaxPlacementOffset;
        }

        /// <summary> An in-point held to what this span can carry. </summary>
        public static int ClampOffset(int offset, in FrameSpan span)
        {
            var max = MaxOffsetFor(span);
            if (offset > max) return max;
            return offset < FrameRules.MinPlacementOffset ? FrameRules.MinPlacementOffset : offset;
        }

        // A placement is the one object whose instance origin is NOT its span start. Its seven
        // tracks are copies of the template root's and are local to the template's timeline, so
        // they have to be read from the same point its children are - see PrefabMaterializer
        // .ApplyPlacementFrameOffset, the other half of this one statement.

        /// <summary> The frame range an object's keyframes are resolved against. </summary>
        public static FrameSpan InstanceSpan(RectObject obj) => InstanceSpan(obj, obj.Span);

        // THE SPAN IS A PARAMETER because the two callers ask at different moments. RectInstance's
        // constructor asks about an object already holding its new span; an operation mirroring a
        // span edit into LevelState asks about the span it is WRITING, which the model may or may
        // not be carrying yet depending on the order that operation applies its two halves in.
        // Reading obj.Span there made the answer depend on that order, and every path through it
        // that skipped this method outright dropped the in-point: a placement whose instance origin
        // is re-derived as a plain S plays its own seven tracks PlacementOffset frames away from the
        // children it places, which is the one thing the offset exists to keep together.

        /// <summary> <see cref="InstanceSpan(RectObject)"/> for a span that is being written rather
        /// than read off the object. </summary>
        public static FrameSpan InstanceSpan(RectObject obj, in FrameSpan authoredSpan)
        {
            if (obj is not PrefabObject placement || placement.PlacementOffset == 0) return authoredSpan;

            var start = authoredSpan.StartFrame - placement.PlacementOffset;
            return authoredSpan.WithStart(start < FrameRules.MinFrame ? FrameRules.MinFrame : start);
        }

        /// <summary> The in-point that keeps the content still while the start edge moves. </summary>
        public static int OffsetAfterStartTrim(int offset, in FrameSpan before, in FrameSpan after)
            => ClampOffset(offset + (after.StartFrame - before.StartFrame), after);

        /// <summary> The in-point after the body was dragged by <paramref name="deltaFrame"/> -
        /// content follows the gesture, so the in-point walks the other way. </summary>
        public static int OffsetAfterSlip(int offset, int deltaFrame, in FrameSpan span)
            => ClampOffset(offset - deltaFrame, span);

        // Both halves keep S - O, each with its own S: the left keeps the original start and the
        // right pays for its later one with a deeper in-point. That is the whole cut.

        /// <summary> The two halves of a cut placement, spans and the right half's in-point. </summary>
        public static void SplitPlacement(in FrameSpan span, int offset, int cutFrame,
            out FrameSpan left, out FrameSpan right, out int rightOffset)
        {
            ObjectSplitMath.SplitSpan(span, cutFrame, out left, out right);
            rightOffset = ClampOffset(offset + (cutFrame - span.StartFrame), right);
        }
    }
}