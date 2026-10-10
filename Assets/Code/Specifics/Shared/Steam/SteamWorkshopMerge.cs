using System;
using System.Collections.Generic;

namespace BH.Specifics.Shared.Steam
{
    // The QUERY WINS EVERY TIE; a folder only the disk knows is kept but marked. Compared by full path,
    // case-insensitively: the file id is not on the disk half, and two different paths at worst list one
    // level twice, never hide one. Pure, since everything around it is untestable.

    /// <summary> Reconciles the workshop as Steam lists it with the workshop as it sits on disk. </summary>
    public static class SteamWorkshopMerge
    {
        /// <summary> One reconciled folder and whether Steam vouched for it. </summary>
        public readonly struct Folder
        {
            /// <summary> The item's folder. </summary>
            public readonly string Path;

            /// <summary> True when only the disk knew about it. </summary>
            public readonly bool Unconfirmed;

            public Folder(string path, bool unconfirmed)
            {
                Path = path;
                Unconfirmed = unconfirmed;
            }
        }

        /// <summary> Every subscribed folder, then every folder only the disk knew about. Nulls and
        /// blanks in either list are dropped; duplicates within a list are dropped too. </summary>
        public static List<Folder> Combine(IReadOnlyList<string> subscribed, IReadOnlyList<string> onDisk)
        {
            var found = new List<Folder>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            Append(found, seen, subscribed, unconfirmed: false);
            Append(found, seen, onDisk, unconfirmed: true);

            return found;
        }

        private static void Append(List<Folder> found, HashSet<string> seen,
            IReadOnlyList<string> paths, bool unconfirmed)
        {
            if (paths == null) return;

            foreach (var path in paths)
            {
                if (string.IsNullOrWhiteSpace(path)) continue;

                var key = Normalize(path);
                if (!seen.Add(key)) continue;

                found.Add(new Folder(path, unconfirmed));
            }
        }

        // Separators and a trailing one are the only differences worth collapsing: everything else a
        // path can differ by - a junction, a substituted drive, `..` - would need the filesystem to
        // resolve, and this type deliberately never touches it.
        private static string Normalize(string path)
            => path.Replace('\\', '/').TrimEnd('/');
    }
}
