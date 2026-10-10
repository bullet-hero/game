namespace BH.Services.Shared.Storage
{
    // Asked in one place: the answer picks one of two IO stacks. A STRING, not a type: it must survive a
    // TextField. The test is a REAL scheme - at least TWO characters before the colon, so no drive letter
    // matches - and `//` is NOT part of it (`jar:file:///` has the scheme `jar`). Why: ANDROID_STORAGE.md

    /// <summary> What kind of location a file picker's answer is. </summary>
    public static class PickedLocation
    {
        /// <summary> The scheme Android's Storage Access Framework addresses documents by. </summary>
        public const string ContentScheme = "content";

        private const char SchemeSeparator = ':';

        /// <summary> Whether this location is a uri rather than a file-system path. </summary>
        public static bool IsUri(string location) => TryGetScheme(location, out _);

        /// <summary> Whether this location is a Storage Access Framework document or tree uri. </summary>
        public static bool IsContentUri(string location)
            => TryGetScheme(location, out var scheme) && scheme == ContentScheme;

        /// <summary> Whether this location is a file-system path the <c>System.IO</c> APIs can open.
        /// Everything that is not a uri is one - including nonsense, which fails at the open rather
        /// than here, exactly as it does today. </summary>
        public static bool IsPath(string location)
            => !string.IsNullOrWhiteSpace(location) && !IsUri(location);

        /// <summary> The scheme of a uri, lowercased; false when this is not one. </summary>
        public static bool TryGetScheme(string location, out string scheme)
        {
            scheme = null;
            if (string.IsNullOrEmpty(location)) return false;

            var separator = location.IndexOf(SchemeSeparator);
            if (separator < 2) return false;

            // A scheme starts with a letter - so "12://" is not one, and neither is "://".
            var first = location[0];
            if (!IsLetter(first)) return false;

            for (var i = 1; i < separator; i++)
            {
                var c = location[i];
                if (!IsLetter(c) && !(c >= '0' && c <= '9') && c != '+' && c != '-' && c != '.')
                    return false;
            }

            scheme = location.Substring(0, separator).ToLowerInvariant();
            return true;
        }

        private static bool IsLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    }
}
