using System.Collections.Generic;
using BH.SDK.Models.Interfaces;
using BH.Services.GameEditor.Models;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Utils
{
    // Asked once per row per frame change by the Resolved foldout. A LINEAR SCAN on purpose: binary search
    // assumes a sorted track and the SDK enforces uniqueness, not order (imports, hand edits). One pass
    // answers existence and both neighbours, which asking separately would walk three times.

    /// <summary> Keyframe presence around one frame of one track. </summary>
    public static class KeyPresenceMath
    {
        /// <summary> What a single pass over one track found around the queried frame. </summary>
        public readonly struct KeyScan
        {
            /// <summary> A keyframe sits on the queried frame exactly. </summary>
            public readonly bool Exists;

            public readonly bool HasPrev;
            public readonly int PrevFrame;

            public readonly bool HasNext;
            public readonly int NextFrame;

            /// <summary> Keys in the track - zero means the field is unanimated, not missing. </summary>
            public readonly int Count;

            public KeyScan(bool exists, bool hasPrev, int prevFrame, bool hasNext, int nextFrame, int count)
            {
                Exists = exists;
                HasPrev = hasPrev;
                PrevFrame = prevFrame;
                HasNext = hasNext;
                NextFrame = nextFrame;
                Count = count;
            }
        }

        /// <summary>
        /// One pass, three answers. <paramref name="list"/> may be in any order; a null or empty
        /// track reports nothing, which is the valid "uses the default" state rather than an error.
        /// </summary>
        public static KeyScan Scan<TKey>(List<TKey> list, int frame) where TKey : IFrame
        {
            if (list == null || list.Count == 0) return default;

            var exists = false;
            var hasPrev = false;
            var prevFrame = FrameRules.NoFrame;
            var hasNext = false;
            var nextFrame = FrameRules.NoFrame;

            for (var i = 0; i < list.Count; i++)
            {
                var current = list[i].Frame;

                if (current == frame)
                {
                    exists = true;
                    continue; // a key ON the frame is neither its own previous nor its own next
                }

                if (current < frame)
                {
                    if (!hasPrev || current > prevFrame)
                    {
                        hasPrev = true;
                        prevFrame = current;
                    }
                    continue;
                }

                if (!hasNext || current < nextFrame)
                {
                    hasNext = true;
                    nextFrame = current;
                }
            }

            return new KeyScan(exists, hasPrev, prevFrame, hasNext, nextFrame, list.Count);
        }

        /// <summary> The four states of one object's row. An empty track is <see
        /// cref="ResolvedRowState.Default"/>, a frame outside its keys <see cref="ResolvedRowState.Hold"/>:
        /// both carry no keyframe, hence not a bool. </summary>
        public static ResolvedRowState StateOf(in KeyScan scan)
        {
            if (scan.Count == 0) return ResolvedRowState.Default;
            if (scan.Exists) return ResolvedRowState.Key;
            return scan.HasPrev && scan.HasNext ? ResolvedRowState.Tween : ResolvedRowState.Hold;
        }

        /// <summary> Folds one row's state across the selection; any disagreement is <see
        /// cref="ResolvedRowState.Mixed"/> (showing one of two states would be a guess). </summary>
        public static ResolvedRowState Aggregate(ResolvedRowState accumulated, ResolvedRowState next)
        {
            if (accumulated == next) return accumulated;
            return ResolvedRowState.Mixed;
        }
    }
}
