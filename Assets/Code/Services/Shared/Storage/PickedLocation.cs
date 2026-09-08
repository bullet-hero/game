namespace BH.Services.Shared.Storage
{
    // "IS THIS A PATH OR A URI", asked in one place because the answer decides which of two entirely
    // different IO stacks the caller is about to use. A file picker on Windows hands back
    // `D:\Levels\volcano` and one on Android hands back `content://com.android.externalstorage
    // .documents/tree/primary%3ALevels`, and both arrive through the same `string`.
    //
    // A STRING RATHER THAN A TYPE, deliberately. The project already carries this convention twice -
    // `LevelLocation.BaseLocation` is a folder path or a uri, `ResourceKey.UriType` says which kind a
    // resource key is - so a third spelling of it would be a third thing to keep in step. It also has
    // to survive a `TextField`: `BaseLevelResourceView` lets the author type a location by hand, and
    // a struct cannot be typed. The cost is that the string can lie about being a path; that is paid
    // for by `PickedLocationStores` being the only thing allowed to open one.
    //
    // A DRIVE LETTER IS THE WHOLE REASON THIS IS NOT `Contains(":")`. `C:\Levels` and `C:/Levels`
    // both carry a colon where a scheme's would be, so the test is a REAL scheme: a letter, then
    // letters/digits/`+`/`-`/`.`, AT LEAST TWO CHARACTERS, then a colon. Two is what excludes every
    // drive letter there can be, and it is the only thing that does.
    //
    // THE `//` IS NOT PART OF THE TEST, and that is not pedantry about RFC 3986: `jar:file:///...`
    // is what `StreamingAssetsLevelSource` reads an APK through, and its scheme is `jar`. Looking
    // for `://` finds the SECOND colon there and then rejects the whole thing for having a colon in
    // its scheme - a uri classified as a path, which is the failure this type exists to prevent.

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
