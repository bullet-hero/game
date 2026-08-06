using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    // Splits a line into dashes of `stepLength`, shifted by a continuous [0, stepLength) offset so
    // the pattern can slide smoothly. Only the first and last dash are ever a different (narrower)
    // length than stepLength - clipped by the offset and/or the line's own endpoints; everything in
    // between stays a full stepLength dash.
    //
    // Count deliberately depends on the line's own length ONLY, never on the offset, even though the
    // exact number of dashes an offset needs is one lower half the time. An offset-derived count
    // crosses an integer boundary once per crawled cell - i.e. every 1/MarchingLineSpeed seconds,
    // simultaneously for every line on screen, since they all share one offset - and each crossing
    // sent MarchingLinesPool.Resize through AddInframeTexture/RemoveInframeTexture for every line at
    // once. With a large selection that is thousands of LevelState add/removes landing in a single
    // frame, on a strict beat. Holding the count at the offset-independent maximum costs one
    // degenerate (zero-length, invisible) dash per line and removes the churn entirely.
    //
    // Lives in Models/ rather than nested inside MarchingLinesPool because MarchingDashesJob
    // rebuilds the same layout per line on a worker thread.
    public readonly struct DashLayout
    {
        private readonly float2 _pointA;
        private readonly float2 _direction;
        private readonly float _length;
        private readonly float _stepLength;
        private readonly float _firstLength;
        public readonly int Count;

        public DashLayout(float2 pointA, float2 pointB, float stepLength, float offset)
        {
            _pointA = pointA;
            var delta = pointB - pointA;
            _length = math.length(delta);
            _direction = _length > 1e-6f ? delta / _length : float2.zero;
            _stepLength = math.max(stepLength, 0.0001f);

            _firstLength = math.min(_stepLength - offset, _length);

            // The worst case over every offset: the first dash shrinks to nothing and a whole extra
            // cell is needed at the far end, i.e. one more than ceil(length / step).
            Count = math.max(1, 1 + (int)math.ceil(_length / _stepLength));
        }

        // `start` is clamped as well as `end`, so the dashes the current offset doesn't need
        // collapse to zero length at the line's end instead of running past it.
        public (float2 pointA, float2 pointB) GetSpan(int index)
        {
            var start = index == 0 ? 0f : _firstLength + (index - 1) * _stepLength;
            var length = index == 0 ? _firstLength : _stepLength;

            start = math.min(start, _length);
            var end = math.min(start + length, _length);

            return (_pointA + _direction * start, _pointA + _direction * end);
        }
    }
}
