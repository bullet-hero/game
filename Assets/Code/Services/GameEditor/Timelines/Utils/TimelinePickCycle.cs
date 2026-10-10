using System.Collections.Generic;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // The viewport's click-again-to-go-deeper walk on a timeline (Timelines/CLAUDE.md). The same click needs
    // the POSITION and the CANDIDATES (in order) unchanged, since a rebuild can renumber; the index wraps by
    // the CURRENT count. Managed, as the candidates are plain int ids on the UI thread.

    /// <summary> Which entry of the items under one point the next click resolves to. </summary>
    public sealed class TimelinePickCycle
    {
        // CONTENT PIXELS: the pointer lands on a pixel; half of one is below what an author can aim at and
        // above the noise of re-deriving the position through the scroll offset.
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
