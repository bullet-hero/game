using System.Runtime.CompilerServices;
using BH.Shared;

namespace BH.Core.Utils
{
    public static class NoiseUtils
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlin_XPlus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetPerlin(frame, a, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlin_YPlus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetPerlin(a, frame, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlin_ZPlus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetPerlin(a, b, frame);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlin_XMinus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetPerlin(-frame, a, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlin_YMinus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetPerlin(a, -frame, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetPerlin_ZMinus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetPerlin(a, b, -frame);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetWhiteNoise_XPlus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetWhiteNoise(frame, a, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetWhiteNoise_YPlus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetWhiteNoise(a, frame, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetWhiteNoise_ZPlus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetWhiteNoise(a, b, frame);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetWhiteNoise_XMinus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetWhiteNoise(-frame, a, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetWhiteNoise_YMinus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetWhiteNoise(a, -frame, b);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetWhiteNoise_ZMinus(this ref FastNoise noise, float frame, float a = 0f, float b = 0f)
            => noise.GetWhiteNoise(a, b, -frame);
    }
}