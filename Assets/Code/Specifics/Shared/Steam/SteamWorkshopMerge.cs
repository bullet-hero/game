using System;
using System.Collections.Generic;

namespace BH.Specifics.Shared.Steam
{
    // TWO WAYS OF LOOKING AT THE SAME WORKSHOP, RECONCILED. Steam can be ASKED what the player is
    // subscribed to, and the disk can be READ for what is actually there; the two disagree in
    // ordinary ways, and this decides what that disagreement produces.
    //
    // THE QUERY WINS EVERY TIE, which is what makes it the primary route rather than half of an
    // average: a folder Steam listed is confirmed, and finding the same folder on disk adds nothing
    // to that. A folder only the disk knows is kept but marked, so the browser can say so.
    //
    // COMPARISON IS BY FULL PATH, CASE-INSENSITIVELY, and that is a deliberate narrowing rather than
    // an oversight. The right key would be the published file id, which the disk half does not
    // have - its folders are named by that id, but reading a name and calling it an identity is a
    // guess about Steam's layout, and this file exists to avoid exactly that kind of guess. Two
    // paths that differ only by separator or case are the same folder on every platform this ships
    // to; two that differ otherwise are treated as different, which at worst lists one level twice
    // rather than hiding one.
    //
    // IT IS PURE, taking and returning plain paths, so the reconciliation is testable with no Steam
    // client, no disk and no Unity - which matters more here than anywhere else in this feature,
    // since everything around it is untestable by nature.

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
