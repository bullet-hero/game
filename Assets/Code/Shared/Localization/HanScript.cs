using System;

namespace BH.Shared.Localization
{
    /// <summary> Which Han script a BCP 47 language code is read in: the one answer the font fallback,
    /// UniText's CJK stack and the site's language folder share. </summary>
    public static class HanScript
    {
        /// <summary> The tag UniText's CJK stack is keyed by for a reader of <paramref name="code"/>:
        /// <c>zh-Hant</c> for Traditional, <c>zh-Hans</c> for any other Chinese, <c>ja</c> for Japanese,
        /// null for a reader who writes no Han. </summary>
        public static string Tag(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            if (IsTraditional(code)) return "zh-Hant";

            var primary = code.Split('-', '_')[0];
            if (string.Equals(primary, "zh", StringComparison.OrdinalIgnoreCase)) return "zh-Hans";
            return string.Equals(primary, "ja", StringComparison.OrdinalIgnoreCase) ? "ja" : null;
        }

        /// <summary> Whether a reader of <paramref name="code"/> reads a CJK script: any <see cref="Tag"/>,
        /// or Korean, which writes no Han and is therefore null there. </summary>
        public static bool ReadsCjk(string code)
        {
            if (Tag(code) != null) return true;
            if (string.IsNullOrEmpty(code)) return false;
            return string.Equals(code.Split('-', '_')[0], "ko", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary> Whether a code names Chinese written in Traditional characters: an explicit
        /// <c>Hant</c> script, or no script and a region that writes Traditional (TW, HK, MO). An
        /// explicit <c>Hans</c> wins over any region; a bare <c>zh</c> is Simplified. </summary>
        public static bool IsTraditional(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;

            var parts = code.Split('-', '_');
            if (!string.Equals(parts[0], "zh", StringComparison.OrdinalIgnoreCase)) return false;

            var traditionalRegion = false;
            for (var i = 1; i < parts.Length; i++)
            {
                var part = parts[i];
                if (string.Equals(part, "Hant", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(part, "Hans", StringComparison.OrdinalIgnoreCase)) return false;
                if (string.Equals(part, "TW", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(part, "HK", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(part, "MO", StringComparison.OrdinalIgnoreCase))
                    traditionalRegion = true;
            }

            return traditionalRegion;
        }
    }
}