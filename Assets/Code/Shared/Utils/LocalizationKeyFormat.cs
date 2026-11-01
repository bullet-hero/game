
namespace BH.Shared.Utils
{
    // The one place that knows the key grammar: `<scope>_<domain>_<key>`, kebab-case inside a segment
    // (Assets/Addressables/AGENTS.md). In Shared because the runtime hint service and the Editor
    // validator both use it. Header/Body live here to pin that a derived key is itself a valid key.

    /// <summary> Validates and derives localization keys. Pure - no table, no Unity types. </summary>
    public static class LocalizationKeyFormat
    {
        public const char SegmentSeparator = '_';
        public const int MinSegments = 3;

        public const string HeaderSuffix = "_header";
        public const string BodySuffix = "_body";

        /// <summary> The header entry of a window hint whose base key is <paramref name="key"/>. </summary>
        public static string Header(string key) => key + HeaderSuffix;

        /// <summary> The body entry of a window hint whose base key is <paramref name="key"/>. </summary>
        public static string Body(string key) => key + BodySuffix;

        /// <summary>
        /// True when <paramref name="key"/> matches the project's key grammar; otherwise
        /// <paramref name="reason"/> says which rule it broke.
        /// </summary>
        public static bool IsValid(string key, out string reason)
        {
            if (string.IsNullOrEmpty(key))
            {
                reason = "key is empty";
                return false;
            }

            var segments = key.Split(SegmentSeparator);
            if (segments.Length < MinSegments)
            {
                reason = $"needs at least {MinSegments} segments, has {segments.Length}";
                return false;
            }

            foreach (var segment in segments)
            {
                // An empty segment is what a leading, trailing or DOUBLE underscore produces, so
                // this one check covers all three - and the double underscore is the exact shape
                // the whole table was migrated away from.
                if (segment.Length == 0)
                {
                    reason = "empty segment (leading, trailing or doubled separator)";
                    return false;
                }
                if (!IsValidSegment(segment, out reason)) return false;
            }

            reason = null;
            return true;
        }

        private static bool IsValidSegment(string segment, out string reason)
        {
            if (segment[0] == '-' || segment[^1] == '-')
            {
                reason = $"segment '{segment}' starts or ends with a hyphen";
                return false;
            }

            foreach (var c in segment)
            {
                if (c is >= 'a' and <= 'z') continue;
                if (c is >= '0' and <= '9') continue;
                if (c == '-') continue;

                reason = char.IsUpper(c)
                    ? $"segment '{segment}' is not lower case"
                    : $"segment '{segment}' contains '{c}'";
                return false;
            }

            reason = null;
            return true;
        }

        /// <summary> The leading scope segment (`menu`, `editor`, `settings`, `hint`, ...). </summary>
        public static bool TryGetScope(string key, out string scope)
        {
            if (!IsValid(key, out _))
            {
                scope = null;
                return false;
            }

            var separator = key.IndexOf(SegmentSeparator);
            scope = key[..separator];
            return true;
        }
    }
}
