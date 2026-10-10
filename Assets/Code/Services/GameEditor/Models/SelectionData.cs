using System;
using BH.GamePlayer.Models;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// The click-again-to-go-deeper state of the object picker. A click counts as "the same" only when the
    /// POSITION and the STACK are both unchanged; the index wraps to the CURRENT result count.
    /// </summary>
    public struct SelectionData : IDisposable
    {
        // Exact equality would hold only while the camera is bit-for-bit where it was. This sits far below
        // anything an author can aim at and far above the noise of re-deriving a point through a matrix.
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

            // The frame's instance count can outgrow the capacity this was built against (live creation,
            // LevelPlayer.RoutineCapacityGrowth): remembering more than fits would throw on the copy.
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
