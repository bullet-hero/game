using System.Runtime.CompilerServices;
using BH.SDK.Models.Enums;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.Core.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class Easings
    {
        private const float HalfPI = math.PI * 0.5f;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetLinear(float x) => x;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetConstant(float x) => math.floor(x);
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInSine(float x) => 1f - math.cos(x * HalfPI);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutSine(float x) => math.sin(x * HalfPI);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutSine(float x) => (math.cos(math.PI * x) - 1f) * -0.5f;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInQuad(float x) => Pow2(x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutQuad(float x) => 1f - Pow2(1f - x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutQuad(float x) => x < 0.5f ? 2f * Pow2(x) : 1f - Pow2(2f - 2f * x) * 0.5f;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInCubic(float x) => Pow3(x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutCubic(float x) => 1f - Pow3(1f - x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutCubic(float x) => x < 0.5f ? 4f * Pow3(x) : 1f - Pow3(2f - 2f * x) * 0.5f;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInQuart(float x) => Pow4(x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutQuart(float x) => 1f - Pow4(1f - x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutQuart(float x) => x < 0.5f ? 8f * Pow4(x) : 1f - Pow4(2f - 2f * x) * 0.5f;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInQuint(float x) => Pow5(x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutQuint(float x) => 1f - Pow5(1f - x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutQuint(float x) => x < 0.5f ? 16f * Pow5(x) : 1f - Pow5(2f - 2f * x) * 0.5f;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInExpo(float x) => x == 0f ? 0f : math.pow(2f, 10f * x - 10f);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutExpo(float x) => BHMath.Approximately(x, 1f) ? 1f : 1f - math.pow(2f, -10f * x);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutExpo(float x) => x == 0f ? 0f :
            BHMath.Approximately(x, 1f) ? 1f :
            x < 0.5f ? math.pow(2f, 20f * x - 10f) * 0.5f : (2f - math.pow(2f, 10f - 20f * x)) * 0.5f;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInCirc(float x) => 1f - math.sqrt(1f - Pow2(x));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutCirc(float x) => math.sqrt(1f - Pow2(x - 1f));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutCirc(float x) => x < 0.5f
            ? (1f - math.sqrt(1f - Pow2(2f * x))) * 0.5f
            : (math.sqrt(1f - Pow2(2f - 2f * x)) + 1) * 0.5f;
        
        
        private const float C1 = 1.70158f;
        private const float C2 = C1 * 1.525f;
        private const float C3 = C1 + 1f;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInBack(float x) => C3 * Pow3(x) - C1 * Pow2(x);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutBack(float x) => 1f + C3 * Pow3(x - 1f) + C1 * Pow2(x - 1f);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutBack(float x) => x < 0.5f
            ? Pow2(2f * x) * ((C2 + 1f) * 2f * x - C2) * 0.5f
            : (Pow2(2f * x - 2f) * ((C2 + 1f) * (x * 2f - 2f) + C2) + 2f) * 0.5f;
        
        
        private const float C4 = math.PI2 / 3f;
        private const float C5 = math.PI2 / 4.5f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInElastic(float x) => x == 0f ? 0f :
            BHMath.Approximately(x, 1f) ? 1f : -math.pow(2f, 10f * x - 10f) * math.sin((x * 10f - 10.75f) * C4);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetOutElastic(float x) => x == 0f ? 0f :
            BHMath.Approximately(x, 1f) ? 1f : math.pow(2f, -10f * x) * math.sin((x * 10f - 0.75f) * C4) + 1f;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetInOutElastic(float x) => x == 0f ? 0f :
            BHMath.Approximately(x, 1f) ? 1f :
            x < 0.5f ? -(math.pow(2f, 20f * x - 10f) * math.sin((20f * x - 11.125f) * C5)) * 0.5f :
            math.pow(2f, -20f * x + 10f) * math.sin((20f * x - 11.125f) * C5) * 0.5f + 1f;
        
        
        public static float Get(float x, EaseType easing)
        {
            return easing switch
            {
                EaseType.Linear => GetLinear(x),
                EaseType.Constant => GetConstant(x),
                
                EaseType.InSine => GetInSine(x),
                EaseType.OutSine => GetOutSine(x),
                EaseType.InOutSine => GetInOutSine(x),
                
                EaseType.InQuad => GetInQuad(x),
                EaseType.OutQuad => GetOutQuad(x),
                EaseType.InOutQuad => GetInOutQuad(x),
                
                EaseType.InCubic => GetInCubic(x),
                EaseType.OutCubic => GetOutCubic(x),
                EaseType.InOutCubic => GetInOutCubic(x),
                
                EaseType.InQuart => GetInQuart(x),
                EaseType.OutQuart => GetOutQuart(x),
                EaseType.InOutQuart => GetInOutQuart(x),
                
                EaseType.InQuint => GetInQuint(x),
                EaseType.OutQuint => GetOutQuint(x),
                EaseType.InOutQuint => GetInOutQuint(x),
                
                EaseType.InExpo => GetInExpo(x),
                EaseType.OutExpo => GetOutExpo(x),
                EaseType.InOutExpo => GetInOutExpo(x),
                
                EaseType.InCirc => GetInCirc(x),
                EaseType.OutCirc => GetOutCirc(x),
                EaseType.InOutCirc => GetInOutCirc(x),
                
                EaseType.InBack => GetInBack(x),
                EaseType.OutBack => GetOutBack(x),
                EaseType.InOutBack => GetInOutBack(x),
                
                EaseType.InElastic => GetInElastic(x),
                EaseType.OutElastic => GetOutElastic(x),
                EaseType.InOutElastic => GetInOutElastic(x),
                
                _ => 0f
            };
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Pow2(float x) => x * x;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Pow3(float x) => x * x * x;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Pow4(float x) => x * x * x * x;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Pow5(float x) => x * x * x * x * x;
    }
}