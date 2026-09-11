using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.Core.Utils
{
    /// <summary> Where an object sits relative to a cut frame. </summary>
    public enum SplitSide : byte
    {
        /// <summary> The cut misses it entirely (it plays on no frame at all). </summary>
        None = 0,
        /// <summary> Wholly before the cut - stays as it is. </summary>
        LeftOnly = 1,
        /// <summary> Wholly at or after the cut - moves to the right half whole. </summary>
        RightOnly = 2,
        /// <summary> The cut falls inside it - it becomes two objects. </summary>
        Both = 3,
    }

    // A frame is a cell and time is a boundary (see the root CLAUDE.md's "Frames, spans and the
    // timeline"), so a cut names the first frame of the RIGHT half, never the last of the left one.
    // Everything here follows from that single rule, including the one case worth stating out loud:
    // a keyframe sitting exactly ON the cut goes right, as the right half's FIRST local frame.
    // FrameSpan is half-open, so that frame is not inside the left half's range at all.
    //
    // Nothing is synthesized. Splitting a track whose two keyframes straddle the cut leaves each
    // half with one, not with an interpolated copy of the value the other half would have shown -
    // evaluating that needs the per-track blending GamePlayer owns, and an empty or single-key
    // track is valid data here rather than a hole to be filled.

    /// <summary>
    /// Pure geometry of cutting an object in two at a frame: which side it lands on, how its span
    /// divides, and where each keyframe ends up. Free of Level/LevelState so the whole decision is
    /// testable without either (see Tests/ObjectSplitMathTests).
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class ObjectSplitMath
    {
        /// <summary> Which side of <paramref name="cutFrame"/> a span falls on. Judge this on the
        /// RESOLVED span (what the object actually plays as) - an object clipped away by a parent
        /// must not be cut on numbers nothing ever renders. </summary>
        public static SplitSide Classify(in FrameSpan resolved, int cutFrame)
        {
            if (cutFrame <= resolved.StartFrame) return SplitSide.RightOnly;
            if (cutFrame >= resolved.EndFrame) return SplitSide.LeftOnly;
            return SplitSide.Both;
        }

        /// <summary>
        /// Splits an authored span into [Start, cut) and [cut, End). Anchors divide with the edges
        /// they belong to: the left half keeps a Start anchor and drops its End one (that end is an
        /// authored cut now, not "follow the parent"), the right half the other way round.
        /// </summary>
        public static void SplitSpan(in FrameSpan authored, int cutFrame,
            out FrameSpan left, out FrameSpan right)
        {
            var leftAnchors = authored.IsAnchoredStart ? FrameAnchor.Start : FrameAnchor.None;
            var rightAnchors = authored.IsAnchoredEnd ? FrameAnchor.End : FrameAnchor.None;

            left = FrameSpan.FromBounds(authored.StartFrame, cutFrame, leftAnchors);
            right = FrameSpan.FromBounds(cutFrame, authored.EndFrame, rightAnchors);
        }

        /// <summary>
        /// Where one keyframe goes. <paramref name="localFrame"/> is local to
        /// <paramref name="authored"/>, as every keyframe frame in the format is. Returns false when
        /// the key stays in the left half - which needs no renumbering at all, since the left half
        /// keeps the original StartFrame.
        /// </summary>
        public static bool MapKeyframe(in FrameSpan authored, int cutFrame, int localFrame,
            out int rightLocalFrame)
        {
            var cutLocal = authored.ToLocalFrame(cutFrame);
            if (localFrame < cutLocal)
            {
                rightLocalFrame = localFrame;
                return false;
            }

            // Rebased onto the right half, whose own start IS the cut - so a key on the cut comes
            // out as FrameRules.MinFrame rather than as a difference of zero.
            rightLocalFrame = localFrame - cutLocal + FrameRules.MinFrame;
            return true;
        }
    }
}
