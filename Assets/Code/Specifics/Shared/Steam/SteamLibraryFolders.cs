using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BH.Specifics.Shared.Steam
{
    // WHICH DRIVES STEAM KEEPS APPS ON. A client installed in one place routinely stores its games in
    // several others, and workshop content lives beside the game it belongs to - so knowing where the
    // CLIENT is (`SteamInstallLocations`) is only half of knowing where CONTENT is.
    //
    // IT READS ONE FILE AND READS IT LOOSELY. `libraryfolders.vdf` is Valve's own key-value format,
    // and its shape has changed twice across Steam versions - libraries were once a flat
    // `"1" "D:\\Games"`, then objects with a `"path"` inside. Parsing only the `"path"` values
    // survives both and every future rearrangement of the fields around them, which a real parser
    // written against today's nesting would not. What it cannot do is tell a library apart from any
    // other key that happens to be called `path`; there is no such key in this file, and a folder
    // that is not a library simply fails the `steamapps` check downstream.
    //
    // THE CLIENT'S OWN ROOT IS ALWAYS A LIBRARY, listed in this file or not - so the caller adds it
    // rather than trusting the listing to be complete.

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
