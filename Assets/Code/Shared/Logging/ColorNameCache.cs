using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace BH.Shared.Logging
{
    public static class ColorNameCache
    {
        private const int InitialCacheCapacity = 100;
        private const byte MinLightColor = 128;
        
        // LOCKED, because the one caller is BHLogger and it is reached from pool threads as well as
        // from the main one - two writers growing the same Dictionary is a corrupted table rather than
        // a wrong colour. Contention is nil in practice: the cache is warm after each type's first line.
        private static readonly Dictionary<int, Color32> ColorCache = new(InitialCacheCapacity);

        private static readonly object CacheGate = new();

        public static void ClearCache()
        {
            lock (CacheGate) ColorCache.Clear();
        }
        
        public static Color32 GetRandomColor(string typeName)
        {
            var hash = typeName.GetHashCode();
            lock (CacheGate)
            {
                if (ColorCache.TryGetValue(hash, out var cached)) return cached;
            }

            Color32 color;
            
            var rgbaBytes = BitConverter.GetBytes(hash);
            rgbaBytes[0] = (byte)(rgbaBytes[0] % MinLightColor + MinLightColor);
            rgbaBytes[1] = (byte)(rgbaBytes[1] % MinLightColor + MinLightColor);
            rgbaBytes[2] = (byte)(rgbaBytes[2] % MinLightColor + MinLightColor);
            color = new Color32(rgbaBytes[0], rgbaBytes[1], rgbaBytes[2], byte.MaxValue);
            
            lock (CacheGate) ColorCache[hash] = color;
            return color;
        }
        
        public static string GetRandomHexColor(string typeName)
        {
            var color = GetRandomColor(typeName);
            
            // var hexColor = ColorUtility.ToHtmlStringRGB(color);
            var hexColor = string.Format(CultureInfo.InvariantCulture.NumberFormat, "#{0:X2}{1:X2}{2:X2}", color.r, color.g, color.b);
            return hexColor;
        }
    }
}