using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Utils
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
        public static void RotateVector(ref float x, ref float y, float radians)
        {
            var sin = math.sin(radians);
            var cos = math.cos(radians);

            var resX = x * cos - y * sin;
            var resY = x * sin + y * cos;
            x = resX; y = resY;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 RotateVector(float x, float y, float radians)
        {
            var sin = math.sin(radians);
            var cos = math.cos(radians);
            return new Vector2(
                x * cos - y * sin,
                x * sin + y * cos
            );
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Repeat(float t, float length)
        {
            return math.clamp(t - math.floor(t / length) * length, 0.0f, length);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float PingPong(float t, float length)
        {
            t = Repeat(t, length * 2f);
            return length - math.abs(t - length);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float PingPong01(float t)
        {
            t = Repeat(t, 2f);
            return 1f - math.abs(t - 1f);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Approximately(float a, float b)
        {
            return math.abs(b - a) < math.max(1E-06f * math.max(math.abs(a), math.abs(b)), math.EPSILON * 8f);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Approximately(float2 a, float2 b)
        {
            return Approximately(a.x, b.x) && Approximately(a.y, b.y);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Approximately(float3 a, float3 b)
        {
            return Approximately(a.x, b.x) && Approximately(a.y, b.y) && Approximately(a.z, b.z);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool Approximately(float4 a, float4 b)
        {
            return Approximately(a.x, b.x) && Approximately(a.y, b.y) && Approximately(a.z, b.z) && Approximately(a.w, b.w);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool EqualsEpsilon(float a, float b, float epsilon)
        {
            return math.abs(b - a) < epsilon;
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
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 PointInCircle(float x, float y, float distance, float angleRadians)
        {
            x = distance * math.cos(angleRadians) + x;
            y = distance * math.sin(angleRadians) + y;
            return new float2(x, y);
        }
        
        /// <param name="value">Distribution (-1, 1)</param>
        /// <returns>Distribution (0, 1)</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Redistribute01(float value) => value / 2f + 0.5f;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetAngleZ(quaternion q)
        {
            return math.atan2(2f * (q.value.w * q.value.z + q.value.x * q.value.y), 
                1f - 2f * (q.value.y * q.value.y + q.value.z * q.value.z));
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetAngleZ(Quaternion q)
        {
            return math.atan2(2f * (q.w * q.z + q.x * q.y), 1f - 2f * (q.y * q.y + q.z * q.z));
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetAngleZ(float x, float y, float z, float w)
        {
            return math.atan2(2f * (w * z + x * y), 1f - 2f * (y * y + z * z));
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Quaternion RotateX(float angle)
        {
            math.sincos(0.5f * angle, out var sinA, out var cosA);
            return new Quaternion(sinA, 0.0f, 0.0f, cosA);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Quaternion RotateY(float angle)
        {
            math.sincos(0.5f * angle, out var sinA, out var cosA);
            return new Quaternion(0.0f, sinA, 0.0f, cosA);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Quaternion RotateZ(float angle)
        {
            math.sincos(0.5f * angle, out var sinA, out var cosA);
            return new Quaternion(0.0f, 0.0f, sinA, cosA);
        }
    }
}