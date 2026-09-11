using System.Collections.Generic;
using BH.SDK.Models.Interfaces;
using BH.Services.GameEditor.Models;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Utils
{
    // "Is there a key on this frame, and what are its neighbours" - asked once per row per frame
    // change by the inspector's Resolved foldout, so both properties below are requirements rather
    // than preferences.
    //
    // IT IS A LINEAR SCAN ON PURPOSE. KeyTrackMultiEdit.FindIndexByFrame is a binary search and
    // says in its own header that it assumes a sorted track; the SDK does not enforce one
    // (RuleCollectionUnique pins uniqueness, not order), and a level arriving from an import or a
    // hand edit may hold any order at all. A readout that quietly reports the wrong state on such a
    // level is worse than one that costs a hundred int compares.
    //
    // AND IT ANSWERS ALL THREE QUESTIONS IN ONE PASS. Existence has an early exit; the two
    // neighbours do not, so asking them separately would walk the same track three times.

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

        /// <summary>
        /// The four states one object's row can be in. An empty track is <see cref="ResolvedRowState.Default"/>
        /// and a frame outside the track's own keys is <see cref="ResolvedRowState.Hold"/> - both
        /// carry no keyframe, and telling them apart is the whole reason this is not a bool.
        /// </summary>
        public static ResolvedRowState StateOf(in KeyScan scan)
        {
            if (scan.Count == 0) return ResolvedRowState.Default;
            if (scan.Exists) return ResolvedRowState.Key;
            return scan.HasPrev && scan.HasNext ? ResolvedRowState.Tween : ResolvedRowState.Hold;
        }

        /// <summary>
        /// Folds one row's state across the selection. Any disagreement is
        /// <see cref="ResolvedRowState.Mixed"/> - which of two states to show would be a guess, and
        /// the honest answer is that the objects differ.
        /// </summary>
        public static ResolvedRowState Aggregate(ResolvedRowState accumulated, ResolvedRowState next)
        {
            if (accumulated == next) return accumulated;
            return ResolvedRowState.Mixed;
        }
    }
}
