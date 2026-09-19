using System.Collections.Generic;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // THE VIEWPORT'S CLICK-AGAIN-TO-GO-DEEPER WALK, ON A TIMELINE. Objects overlap in the world and
    // an author reaches the one underneath by clicking the same point twice (Models/SelectionData
    // over GamePlayer's pick stack); clips and keyframes overlap on a timeline for exactly the same
    // reasons - two objects sharing an effective layer share a row, and zoomed out several keyframe
    // markers cover one another - and there was no way to reach the second one at all. "Nearest
    // centre wins" answered with one item and the author could only move the cursor and hope.
    //
    // Two conditions have to hold before a click counts as "the same click again", and both are
    // necessary, exactly as they are for the viewport's walk. The POSITION must be unchanged - a
    // click somewhere else is a new question even when the same items lie under both points, or
    // walking a stack and then clicking a neighbour would hand back whatever depth the walk reached.
    // The CANDIDATES must be unchanged too - the level plays on under a still cursor and a rebuild
    // can renumber everything, so an index into a list that has been replaced means nothing.
    //
    // The index is bounded by the CURRENT count rather than by the one it was built against: it
    // wraps to the front, so a stack that shrank between two clicks cannot read past what the query
    // actually produced.
    //
    // Managed, where SelectionData is a native struct, because a timeline's candidates are plain int
    // item ids resolved on the UI thread - there is no job here and nothing to keep unmanaged.

    /// <summary> Which entry of the items under one point the next click resolves to. </summary>
    public sealed class TimelinePickCycle
    {
        // CONTENT PIXELS, not frames: what decides whether this is the same click is where the
        // POINTER is, and the pointer lands on a pixel. Half of one is far below anything an author
        // can aim at and far above the noise of re-deriving the same position through the scroll
        // offset twice.
        private const float SamePositionEpsilon = 0.5f;

        private readonly List<int> _candidates = new(8);

        private float2 _position;
        private bool _hasPosition;
        private int _index;

        /// <summary> Which candidate this click resolves to. False when the click found nothing,
        /// which also forgets the walk - the next click starts from the front. </summary>
        public bool TryResolve(float2 position, IReadOnlyList<int> candidates, out int id)
        {
            if (candidates == null || candidates.Count == 0)
            {
                Forget();
                id = 0;
                return false;
            }

            _index = IsSameClick(position, candidates) ? _index + 1 : 0;
            if (_index >= candidates.Count) _index = 0;

            Remember(position, candidates);

            id = _candidates[_index];
            return true;
        }

        /// <summary> Drops the walk without touching what is selected - for whoever changes what is
        /// under the cursor rather than the cursor. </summary>
        public void Forget()
        {
            _candidates.Clear();
            _hasPosition = false;
            _index = 0;
        }

        private bool IsSameClick(float2 position, IReadOnlyList<int> candidates)
        {
            if (!_hasPosition) return false;
            if (math.abs(position.x - _position.x) > SamePositionEpsilon) return false;
            if (math.abs(position.y - _position.y) > SamePositionEpsilon) return false;
            if (candidates.Count != _candidates.Count) return false;

            // By VALUE and in ORDER, which the caller is required to make deterministic - the walk
            // is an index into that order, so a set that came out shuffled would step onto a
            // different item while reading as the same stack.
            for (var i = 0; i < candidates.Count; i++)
                if (candidates[i] != _candidates[i])
                    return false;

            return true;
        }

        private void Remember(float2 position, IReadOnlyList<int> candidates)
        {
            _candidates.Clear();
            for (var i = 0; i < candidates.Count; i++) _candidates.Add(candidates[i]);

            _position = position;
            _hasPosition = true;
        }
    }
}
