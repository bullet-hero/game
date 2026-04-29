using System;
using System.Text;
using Unity.Mathematics;

namespace Core.Utils
{
    public static class StringMath
    {
        public static string Lerp(string a, string b, float t)
        {
            if (string.IsNullOrEmpty(a)) return b;
            if (string.IsNullOrEmpty(b)) return a;
            t = math.clamp(t, 0f, 1f);
            
            var targetLength = (int)math.round(math.lerp(a.Length, b.Length, t));
            var result = new StringBuilder(targetLength);
        
            for (var i = 0; i < targetLength; i++)
            {
                var charA = i < a.Length ? a[i] : a[^1];
                var charB = i < b.Length ? b[i] : b[^1];
            
                // Unicode interpolation
                var lerpChar = (char)math.round(math.lerp(charA, charB, t));
                result.Append(lerpChar);
            }
            return result.ToString();
        }
        public static string LerpDistance(string s, int start1, int start2, int length1, int length2, float t)
        {
            if (string.IsNullOrEmpty(s)) return s;
            t = math.clamp(t, 0f, 1f);

            var targetStart = (int)math.round(math.lerp(start1, start2, t));
            var targetLength = (int)math.round(math.lerp(length1, length2, t));
            return s.Substring(targetStart, targetLength);
        }
    }
}