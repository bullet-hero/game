using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Utils
{
    public static class UtilsMath
    {
        public const float MaxDegrees = 360f;
        public const float HalfDegrees = 180f;
        public const float HalfPI = math.PI / 2f;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 RotateVector(this float2 vector, float radians)
        {
            math.sincos(radians, out var sin, out var cos);
            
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
            math.sincos(radians, out var sin, out var cos);

            var resX = x * cos - y * sin;
            var resY = x * sin + y * cos;
            x = resX; y = resY;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 RotateVector(float x, float y, float radians)
        {
            math.sincos(radians, out var sin, out var cos);
            return new Vector2(
                x * cos - y * sin,
                x * sin + y * cos
            );
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 GetVector(float radians)
        {
            math.sincos(radians, out var sin, out var cos);
            return new float2(cos, sin);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 GetVectorFast(float sin, float cos)
        {
            return new float2(cos, sin);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Repeat(float t, float length)
        {
            return math.clamp(t - math.floor(t / length) * length, 0.0f, length);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp01(float value) => math.clamp(value, 0f, 1f);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 Clamp01(float2 value) => math.clamp(value, 0f, 1f);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 Clamp01(float3 value) => math.clamp(value, 0f, 1f);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 Clamp01(float4 value) => math.clamp(value, 0f, 1f);
        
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

        /// <summary>Distribution (src.x, src.y) => (dst.x, dst.y)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Redistribute(float value, float2 src, float2 dst)
        {
            var mult = (dst.y - dst.x) / (src.y - src.x);
            return (value - src.x) * mult + dst.x;
        }
        /// <summary>Distribution (-1, 1) => (0, 1)</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Redistribute_m11_01(float value) => value * 0.5f + 0.5f;
        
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
        
        public static float MoveTowards(float current, float target, float maxDistanceDelta)
        {
            var delta = target - current;
            var lengthSq = math.lengthsq(delta);
            var maxDistSq = maxDistanceDelta * maxDistanceDelta;
            
            var t = math.select(maxDistanceDelta / math.sqrt(lengthSq), 1f,
                lengthSq <= maxDistSq || maxDistanceDelta <= 0);
            return current + delta * math.min(t, 1f);
        }
        public static float2 MoveTowards(float2 current, float2 target, float maxDistanceDelta)
        {
            var delta = target - current;
            var lengthSq = math.lengthsq(delta);
            var maxDistSq = maxDistanceDelta * maxDistanceDelta;
            
            var t = math.select(maxDistanceDelta / math.sqrt(lengthSq), 1f,
                lengthSq <= maxDistSq || maxDistanceDelta <= 0);
            return current + delta * math.min(t, 1f);
        }
        public static float3 MoveTowards(float3 current, float3 target, float maxDistanceDelta)
        {
            var delta = target - current;
            var lengthSq = math.lengthsq(delta);
            var maxDistSq = maxDistanceDelta * maxDistanceDelta;
            
            var t = math.select(maxDistanceDelta / math.sqrt(lengthSq), 1f,
                lengthSq <= maxDistSq || maxDistanceDelta <= 0);
            return current + delta * math.min(t, 1f);
        }
        public static float4 MoveTowards(float4 current, float4 target, float maxDistanceDelta)
        {
            var delta = target - current;
            var lengthSq = math.lengthsq(delta);
            var maxDistSq = maxDistanceDelta * maxDistanceDelta;
            
            var t = math.select(maxDistanceDelta / math.sqrt(lengthSq), 1f,
                lengthSq <= maxDistSq || maxDistanceDelta <= 0);
            return current + delta * math.min(t, 1f);
        }
        
        public static float LerpRadians(float a, float b, float t)
        {
            var num = Repeat(b - a, math.PI2);
            if (num > math.PI) num -= math.PI2;
            return a + num * Clamp01(t);
        }
        public static float LerpDegrees(float a, float b, float t)
        {
            var num = Repeat(b - a, MaxDegrees);
            if (num > HalfDegrees) num -= MaxDegrees;
            return a + num * Clamp01(t);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Lerp01(float start, float end, float t) => math.lerp(start, end, Clamp01(t));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 Lerp01(float2 start, float2 end, float t) => math.lerp(start, end, Clamp01(t));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float3 Lerp01(float3 start, float3 end, float t) => math.lerp(start, end, Clamp01(t));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 Lerp01(float4 start, float4 end, float t) => math.lerp(start, end, Clamp01(t));
        
        public static float MoveTowardsRadians(float current, float target, float maxDelta)
        {
            var num = DeltaAngleRadians(current, target);
            if (-maxDelta < num && num < maxDelta) return target;
            target = current + num;
            return MoveTowards(current, target, maxDelta);
        }
        public static float MoveTowardsDegrees(float current, float target, float maxDelta)
        {
            var num = DeltaAngleDegrees(current, target);
            if (-maxDelta < num && num < maxDelta) return target;
            target = current + num;
            return MoveTowards(current, target, maxDelta);
        }
        
        public static float DeltaAngleRadians(float current, float target)
        {
            var num = Repeat(target - current, math.PI2);
            return num > math.PI ? num - math.PI2 : num;
        }
        public static float DeltaAngleDegrees(float current, float target)
        {
            var num = Repeat(target - current, MaxDegrees);
            return num > HalfDegrees ? num - MaxDegrees : num;
        }
    }
}