using System.Globalization;
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Extensions
{
    public static class ColorExtensions
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToColor(this float4 value) => new(value.x, value.y, value.z, value.w);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float4 ToFloat4(this Color color) => new(color.r, color.g, color.b, color.a);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string ToHex(this float4 value)
        {
            const byte multiplierToByte = 255;
            var r = (byte)math.round(value.x * multiplierToByte);
            var g = (byte)math.round(value.y * multiplierToByte);
            var b = (byte)math.round(value.z * multiplierToByte);
            var a = (byte)math.round(value.w * multiplierToByte);

            return a == multiplierToByte
                ? string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", r, g, b)
                : string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}{3:X2}", r, g, b, a);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string ToHex(this Color color)
        {
            const byte multiplierToByte = 255;
            var r = (byte)math.round(color.r * multiplierToByte);
            var g = (byte)math.round(color.g * multiplierToByte);
            var b = (byte)math.round(color.b * multiplierToByte);
            var a = (byte)math.round(color.a * multiplierToByte);

            return a == multiplierToByte
                ? string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", r, g, b)
                : string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}{3:X2}", r, g, b, a);
        }
    }
}