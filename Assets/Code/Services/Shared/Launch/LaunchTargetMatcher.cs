using System;

namespace BH.Services.Shared.Launch
{
    // ONE STRING, TWO KINDS OF ANSWER, AND NO GUESSING BETWEEN THEM. A LevelId is what the format
    // calls a level and is the only name that survives renaming and moving the folder; a folder is
    // what a person can actually see and type. A target that parses as a Guid is therefore an id
    // and NOTHING else - falling back to the location for it would let a level whose folder happens
    // to be named like an id answer for a completely different level.
    //
    // Matching a level's TITLE was rejected: titles are localized, duplicated and edited, so the
    // "first one found" rule every list here uses would silently open the wrong level.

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

            // ORDINAL-IGNORE-CASE ON EVERY PLATFORM, including the ones with case-sensitive file
            // systems. This compares what the player TYPED against what a scan already found, so
            // the worst a Linux mismatch can do is match a folder that is on the list anyway -
            // while a case-sensitive comparison would refuse a path pasted out of a file manager
            // that spells a drive or a folder differently.
            return string.Equals(Normalize(baseLocation), Normalize(target),
                StringComparison.OrdinalIgnoreCase);
        }

        // A trailing separator is what completing a folder name in a shell leaves behind, and the
        // two separators are the same folder on Windows.
        private static string Normalize(string location)
            => location.Replace('\\', '/').TrimEnd('/');
    }
}
