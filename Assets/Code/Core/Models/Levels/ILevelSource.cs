using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace BH.Core.Models.Levels
{
    // A source YIELDS ENTRIES; it is not a directory. Collection is async and cancellable. The id is a STABLE
    // STRING (the set depends on the build spec). Docs/Architecture/LEVEL_BROWSER.md, "Level sources"

    /// <summary> A place levels are read from. </summary>
    public interface ILevelSource
    {
        /// <summary> Stable id, used as the filter chip's identity and its localization key suffix. </summary>
        string Id { get; }

        /// <summary> Whether the game may write levels here. The player's own folder can be saved
        /// into, a workshop folder or a shipped catalogue cannot. </summary>
        bool IsWritable { get; }

        /// <summary> Appends every level this source currently offers. Implementations append rather
        /// than return, so one list serves every source and a partial scan is still usable. </summary>
        UniTask CollectAsync(List<LevelSourceEntry> output, CancellationToken token);
    }

    // A source the game may not write to can still let go of a level: a workshop folder is Steam's, deleting
    // it alone is undone by the next download. So removal is the SOURCE's step first (end the subscription).

    /// <summary> A read-only source whose levels can still be removed from this device. </summary>
    public interface IReleasableLevelSource : ILevelSource
    {
        /// <summary> Lets go of the level in <paramref name="directory"/> (for the workshop,
        /// unsubscribes), so deleting the folder afterwards sticks. False when it could not, and the
        /// folder must then be kept. </summary>
        UniTask<bool> ReleaseAsync(DirectoryInfo directory, CancellationToken token);
    }
}
