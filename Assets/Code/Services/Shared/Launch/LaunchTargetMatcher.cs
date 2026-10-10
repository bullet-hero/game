using System;

namespace BH.Services.Shared.Launch
{
    // One string, two kinds of answer, no guessing between them: a target that parses as a Guid is an id and
    // NOTHING else (a folder named like an id would answer for another level). Titles are rejected:
    // localized, duplicated, edited.

    /// <summary> Whether a level is the one `--level &lt;target&gt;` named. </summary>
    public static class LaunchTargetMatcher
    {
        /// <summary> Matches a level's id, or the location it was found at. </summary>
        public static bool Matches(Guid levelId, string baseLocation, string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return false;

            target = target.Trim();

            if (Guid.TryParse(target, out var id))
                return id != Guid.Empty && id == levelId;

            if (string.IsNullOrEmpty(baseLocation)) return false;

            // Ordinal-ignore-case on every platform: it compares typed text against what a scan found, and
            // case-sensitive would refuse a path pasted from a file manager.
            return string.Equals(Normalize(baseLocation), Normalize(target),
                StringComparison.OrdinalIgnoreCase);
        }

        // A trailing separator is what completing a folder name in a shell leaves behind, and the
        // two separators are the same folder on Windows.
        private static string Normalize(string location)
            => location.Replace('\\', '/').TrimEnd('/');
    }
}
