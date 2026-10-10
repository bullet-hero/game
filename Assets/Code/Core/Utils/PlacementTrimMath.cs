using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    // Where a placement plays its template from. The invariant is Span.StartFrame - PlacementOffset: trim
    // and cut move both by one delta, so no frame already on screen moves. ClampOffset bounds the offset
    // (O <= S - MinFrame; below it FrameSpan clamps silently). Docs/Issues/PREFAB_ROOT_HISTORY.md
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

        // A placement's instance origin is NOT its span start: its seven tracks are the template root's and
        // are local to the template's timeline. Lockstep: PrefabMaterializer.ApplyPlacementFrameOffset.

        /// <summary> The frame range an object's keyframes are resolved against. </summary>
        public static FrameSpan InstanceSpan(RectObject obj) => InstanceSpan(obj, obj.Span);

        // The span is a PARAMETER: an operation mirroring an edit into LevelState asks about the span it is
        // WRITING, which the model may not carry yet. Reading obj.Span there made the answer order-dependent.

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