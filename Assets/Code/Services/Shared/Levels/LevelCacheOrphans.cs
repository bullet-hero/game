using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Levels
{
    // Which kept files (statistics, backups: outside the level folder to survive zip, share, delete) belong
    // to a level that no longer exists. IT REFUSES ON AN EMPTY KNOWN SET: a scan comes back empty for reasons
    // that are not "no levels", and "all orphans" would delete the history.

    /// <summary> Which stored files belong to levels no source lists any more. </summary>
    public static class LevelCacheOrphans
    {
        /// <summary>
        /// Fills <paramref name="output"/> with every id in <paramref name="found"/> that
        /// <paramref name="known"/> does not contain. False when the known set is empty, which is a
        /// refusal rather than an answer - see this file's header.
        /// </summary>
        /// <param name="known">Levels a source currently lists.</param>
        /// <param name="found">Levels that have files kept for them.</param>
        /// <param name="output">The orphans, cleared first. Never null on a true result.</param>
        public static bool TryResolve(IReadOnlyCollection<LevelId> known, IReadOnlyList<LevelId> found,
            List<LevelId> output)
        {
            if (output == null) return false;

            output.Clear();
            if (known == null || known.Count == 0) return false;
            if (found == null) return true;

            // A set rather than a scan per id: both sides are proportional to the number of levels on
            // the device, and the nested walk is the one shape that turns a cleanup into a freeze on
            // a library somebody has actually filled.
            var lookup = new HashSet<LevelId>(known);

            for (var i = 0; i < found.Count; i++)
            {
                var id = found[i];

                // Duplicates cannot happen from a directory listing, but they can from a caller that
                // concatenated two of them, and deleting the same path twice logs a second failure
                // that reads like a real one.
                if (lookup.Add(id)) output.Add(id);
            }

            return true;
        }
    }
}
