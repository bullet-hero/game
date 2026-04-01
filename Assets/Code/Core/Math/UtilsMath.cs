using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace Core.Math
{
    public static class UtilsMath
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 RotateVector(this float2 vector, float radians)
        {
            var sin = math.sin(radians);
            var cos = math.cos(radians);
            
            return new float2(
                vector.x * cos - vector.y * sin,
                vector.x * sin + vector.y * cos
            );
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 RotateVectorFast(this float2 vector, float sin, float cos)
        {
            return new float2(
                vector.x * cos - vector.y * sin,
                vector.x * sin + vector.y * cos
            );
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Approximately(float a, float b)
        {
            return math.abs(b - a) < math.max(1E-06f * math.max(math.abs(a), math.abs(b)), math.EPSILON * 8f);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Step(float value, float step)
        {
            return math.floor(value / step) * step;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ClampStep(float value, float min, float max, float step)
        {
            value = math.floor(value / step) * step;
            return math.clamp(value, min, max);
        }
        
        public static float2 PointInCircle(float x, float y, float distance, float angleRadians)
        {
            x = distance * math.cos(angleRadians) + x;
            y = distance * math.sin(angleRadians) + y;
            return new float2(x, y);
        }
    }
}