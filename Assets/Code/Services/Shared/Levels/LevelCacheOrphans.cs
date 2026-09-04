using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Levels
{
    // WHICH KEPT FILES BELONG TO A LEVEL THAT NO LONGER EXISTS. Statistics and backups both live
    // outside the level folder on purpose - progress has to survive a level being zipped, shared and
    // deleted - and the price of that is exactly this: they outlive the level too, and nothing ever
    // swept them up.
    //
    // IT REFUSES ON AN EMPTY KNOWN SET, and that is the whole reason this is a type rather than one
    // LINQ line at a call site. The known set comes from a SCAN of every configured source, and a
    // scan can come back empty for reasons that have nothing to do with the player owning no levels:
    // a folder not yet created, a permission failure, a cancelled walk, a source that threw. Treating
    // that as "every file on disk is an orphan" deletes the entire history of the device, silently,
    // from a button whose label promises a cleanup. So an empty known set is reported as a refusal
    // and never as a result.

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
