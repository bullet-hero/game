
namespace BH.Shared.Utils
{
    // The one place that knows what a localization key looks like in this project. It exists
    // because the format is a RULE rather than a habit: every key is `<scope>_<domain>_<key>`, at
    // least three segments, a single underscore between them and kebab-case inside one. The table
    // used to carry `menu__quit-window__title` (double underscores), one entry with an EMPTY key
    // and one duplicated key, and nothing in the project could have caught any of the three - which
    // is the whole argument for a grammar something can be checked against.
    //
    // It lives in Shared rather than beside either of its callers because it has two on opposite
    // sides of the project: the runtime hint service resolving a key, and the Editor tool validating
    // the authoring CSV before it is ever imported. Shared is what both can see, and it is where
    // this is testable besides.
    //
    // Header/Body are here rather than at the one call site that derives them because the invariant
    // worth pinning is that a DERIVED key is itself a valid key - one segment deeper, which the
    // "at least three" rule allows on purpose.

    /// <summary> Validates and derives localization keys. Pure - no table, no Unity types. </summary>
    public static class LocalizationKeyFormat
    {
        public const char SegmentSeparator = '_';
        public const int MinSegments = 3;

        public const string HeaderSuffix = "_header";
        public const string BodySuffix = "_body";
        public const string SummarySuffix = "_summary";

        /// <summary> The header entry of a window hint whose base key is <paramref name="key"/>. </summary>
        public static string Header(string key) => key + HeaderSuffix;

        /// <summary> The body entry of a window hint whose base key is <paramref name="key"/>. </summary>
        public static string Body(string key) => key + BodySuffix;

        // Summary is the guide's own third half, and it is here rather than in the guide catalog for
        // the same reason Header/Body are: what a derived key looks like is one rule, and a second
        // spelling of it somewhere else is how the two drift apart. Nothing but the guide derives it
        // today - a window hint is opened from the panel it explains and needs no list caption.

        /// <summary> The one-line summary entry of a guide article whose base key is
        /// <paramref name="key"/>. Shown on the article's own button, never in the window. </summary>
        public static string Summary(string key) => key + SummarySuffix;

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
