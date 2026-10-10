using System.Collections.Generic;
using BH.Core.Models.Levels;

namespace BH.Services.Shared.Levels
{
    // CAN THE GAME WRITE TO THIS LEVEL: decides opening for editing and deleting from the browser. The folder
    // is checked FIRST (it cannot be absent); ILevelSource.IsWritable then covers a workshop folder. A folder
    // with no resolvable source is writable: a scan not yet attributing it must not refuse.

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
            // THE STRUCTURAL HALF FIRST: no folder, no write whatever a source says, and it cannot go missing
            // like the attribution does.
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
