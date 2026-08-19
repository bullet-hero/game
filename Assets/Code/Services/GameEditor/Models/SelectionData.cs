using System;
using BH.GamePlayer.Models;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// The click-again-to-go-deeper state of the object picker: which entry of the stack under the
    /// cursor the next click resolves to.
    ///
    /// Two conditions have to hold before a click counts as "the same click again", and both are
    /// necessary. The POSITION must be unchanged - a click somewhere else is a new question, even
    /// when the same objects happen to lie under both points, and without this check walking a stack
    /// and then clicking a neighbouring object would hand back whatever depth the walk had reached.
    /// The STACK must be unchanged too - the level goes on playing under a still cursor, so the
    /// objects there are not the ones that were there a second ago, and an index into a list that
    /// has been replaced means nothing.
    ///
    /// The index is otherwise only ever bounded by the CURRENT result count, never by the one it was
    /// built against: it wraps to the front rather than running off the end, so a stack that shrank
    /// between two clicks cannot read past the results the collision pass actually produced.
    /// </summary>
    public struct SelectionData : IDisposable
    {
        // Exact equality would be defensible - a pointer resting on one pixel converts to the same
        // world point twice over - but only while the camera is bit-for-bit where it was, and a
        // camera that moved and came back is not. This is far below anything an author can aim at
        // and far above the noise of re-deriving the same point through a matrix.
        private const float SamePositionEpsilon = 1e-4f;

        private NativeArray<PickResult> _results;
        private int _resultCount;

        private float2 _position;
        private bool _hasPosition;

        private int _index;

        public SelectionData(int capacity)
        {
            _results = new NativeArray<PickResult>(capacity, Allocator.Persistent);
            _resultCount = 0;

            _position = float2.zero;
            _hasPosition = false;

            _index = 0;
        }
        public void Dispose()
        {
            _results.Dispose();
        }

        /// <summary> Which entry this click resolves to. False when the click found nothing, which
        /// also forgets the walk - the next click starts from the front. </summary>
        public bool TryResolve(float2 worldPosition, NativeArray<PickResult> results, int resultCount,
            out PickResult result)
        {
            if (resultCount <= 0)
            {
                Forget();
                result = default;
                return false;
            }

            // The frame's own instance count can outgrow the capacity this was built against - the
            // editor creates objects live, and LevelPlayer.RoutineCapacityGrowth lets the frame
            // buffers follow. Remembering more of the stack than there is room for would throw on
            // the copy; the walk simply cannot reach past what is remembered.
            var count = math.min(resultCount, _results.Length);

            _index = IsSameClick(worldPosition, results, count) ? _index + 1 : 0;
            if (_index >= count) _index = 0;

            NativeArray<PickResult>.Copy(results, _results, count);
            _resultCount = count;
            _position = worldPosition;
            _hasPosition = true;

            result = _results[_index];
            return true;
        }

        /// <summary> Drops the walk without touching what is selected - for whoever changes the
        /// scene under the cursor rather than the cursor. </summary>
        public void Forget()
        {
            _resultCount = 0;
            _hasPosition = false;
            _index = 0;
        }

        private bool IsSameClick(float2 worldPosition, NativeArray<PickResult> results, int resultCount)
        {
            if (!_hasPosition) return false;
            if (math.abs(worldPosition.x - _position.x) > SamePositionEpsilon) return false;
            if (math.abs(worldPosition.y - _position.y) > SamePositionEpsilon) return false;

            // By object alone: the layers themselves animate, and a stack whose draw order is drifting
            // is still the same stack under the same cursor.
            return UnsafeUtils.Equals<PickResult,
                PickResult.ObjectIdComparer>(results, resultCount, _results, _resultCount);
        }
    }
}
