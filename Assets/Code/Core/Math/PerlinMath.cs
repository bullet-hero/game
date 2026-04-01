using System.Runtime.CompilerServices;
using BH.Shared;

namespace Core.Math
{
    public static class PerlinMath
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlinXPlus(this ref FastNoise noise, float frame, float a, float b)
            => noise.GetPerlin(frame, a, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlinYPlus(this ref FastNoise noise, float frame, float a, float b)
            => noise.GetPerlin(a, frame, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlinZPlus(this ref FastNoise noise, float frame, float a, float b)
            => noise.GetPerlin(a, b, frame);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlinXMinus(this ref FastNoise noise, float frame, float a, float b)
            => noise.GetPerlin(-frame, a, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlinYMinus(this ref FastNoise noise, float frame, float a, float b)
            => noise.GetPerlin(a, -frame, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlinZMinus(this ref FastNoise noise, float frame, float a, float b)
            => noise.GetPerlin(a, b, -frame);
    }
}