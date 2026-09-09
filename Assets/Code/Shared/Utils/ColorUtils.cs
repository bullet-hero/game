using Unity.Mathematics;

namespace BH.Shared.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class ColorUtils
    {
        public static float4 InverseRGBA(this float4 color) => new(1f - color.x, 1f - color.y, 1f - color.z, 1f - color.w);
        public static float4 InverseRGB(this float4 color) => new(1f - color.x, 1f - color.y, 1f - color.z, color.w);
        public static float4 InverseA(this float4 color) => new(color.x, color.y, color.z, 1f - color.w);
        
        public static float4x4 InverseRGBA(this float4x4 colors)
            => new(colors.c0.InverseRGBA(), colors.c1.InverseRGBA(), colors.c2.InverseRGBA(), colors.c3.InverseRGBA());
        public static float4x4 InverseRGB(this float4x4 colors)
            => new(colors.c0.InverseRGB(), colors.c1.InverseRGB(), colors.c2.InverseRGB(), colors.c3.InverseRGB());
        public static float4x4 InverseA(this float4x4 colors)
            => new(colors.c0.InverseA(), colors.c1.InverseA(), colors.c2.InverseA(), colors.c3.InverseA());
    }
}