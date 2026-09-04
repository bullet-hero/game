using System.Collections.Generic;
using BH.Core.Models.Levels;

namespace BH.Services.Shared.Levels
{
    // CAN THE GAME WRITE TO THIS LEVEL - the one question that decides whether a level can be opened
    // for editing, and now also whether it can be deleted from the browser. It used to be a private
    // method on the editor's own level browser host, which was fine while the editor was the only
    // thing that asked; the menu's browser asks the same question now, and two copies of a rule that
    // decides whether files are deleted is not a copy anybody should make.
    //
    // TWO QUESTIONS, AND THE ORDER MATTERS. `ILevelSource.IsWritable` is the general answer - asking
    // it rather than testing for "is this builtin" is what makes a workshop folder behave correctly
    // on the day one appears, with no second branch - but it depends on the level being ATTRIBUTED to
    // a source, which is scan state and can be absent. The folder is the fact that cannot be absent,
    // so it is checked first.
    //
    // A level that has a folder and no resolvable source is treated as writable, which is what a
    // local level is. That is deliberately the permissive branch: the only thing downstream does with
    // a "no" is refuse, and refusing to open the player's own level because a scan had not attributed
    // it yet is worse than the alternative - while the destructive caller (delete) additionally
    // requires a folder, which this has already proven.

    /// <summary> Whether a level may be written to, i.e. edited in place or deleted. </summary>
    public static class LevelWritability
    {
        /// <summary>
        /// Resolves writability from the two facts that answer it: whether the level has a folder on
        /// disk at all, and what the source it was found in says.
        /// </summary>
        /// <param name="hasDirectory">Whether the level resolved to a real folder.</param>
        /// <param name="sourceId">The source the level was attributed to, or null when unattributed.</param>
        /// <param name="sources">Every configured source, in composition order.</param>
        public static bool Resolve(bool hasDirectory, string sourceId, IReadOnlyList<ILevelSource> sources)
        {
            // THE STRUCTURAL HALF FIRST. A level with no folder cannot be written to whatever any
            // source says, and unlike the attribution below it cannot go missing - everything under
            // EditorService reaches for LevelDirectory. The source lookup is what additionally covers
            // a workshop level, which does have a folder and still may not be edited.
            if (!hasDirectory) return false;
            if (string.IsNullOrEmpty(sourceId) || sources == null) return true;

            for (var i = 0; i < sources.Count; i++)
            {
                var source = sources[i];
                if (source != null && source.Id == sourceId) return source.IsWritable;
            }

            return true;
        }
    }
}
