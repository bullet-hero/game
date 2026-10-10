using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BH.Specifics.Shared.Steam
{
    // Reads `libraryfolders.vdf` LOOSELY: only the `"path"` values, which survives both historical shapes and
    // later rearrangements. The client's own root is always a library, so the caller adds it. A non-library
    // folder fails the `steamapps` check downstream.

    /// <summary> The Steam libraries named by a `libraryfolders.vdf`. </summary>
    public static class SteamLibraryFolders
    {
        /// <summary> Name of the file, inside a client root's `steamapps` folder. </summary>
        public const string FileName = "libraryfolders.vdf";

        private static readonly Regex PathEntry = new("\"path\"\\s*\"([^\"]+)\"", RegexOptions.Compiled);

        /// <summary> Every library path the file's text names, in the order it names them. Never
        /// throws and never returns null - an unreadable or unrecognised file is simply no
        /// libraries, which the caller already has to handle. </summary>
        public static List<string> Parse(string vdf)
        {
            var found = new List<string>();
            if (string.IsNullOrEmpty(vdf)) return found;

            foreach (Match match in PathEntry.Matches(vdf))
            {
                // The file escapes separators the way a C string does. Left alone, every path comes
                // back with doubled backslashes and matches nothing on disk.
                var path = match.Groups[1].Value.Replace("\\\\", "\\");
                if (path.Length > 0 && !found.Contains(path)) found.Add(path);
            }

            return found;
        }

        /// <summary> The full path of the libraries file inside a client root. </summary>
        public static string FileIn(string steamRoot)
            => Path.Combine(steamRoot, SteamInstallLocations.SteamAppsFolder, FileName);
    }
}
