using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace BH.Core.Models.Levels
{
    // WHERE LEVELS COME FROM, as a plug rather than as a path. There was one source and it was a
    // hard-coded folder: LevelsExplorer built a one-element list in its constructor and walked it.
    // That is not enough for two reasons that arrived together - a Steam build has to read the
    // workshop folder as well as the player's own, and levels the game itself ships come out of
    // StreamingAssets, which on Android is not a folder at all but a set of zip entries.
    //
    // SO THE ABSTRACTION IS "A SOURCE YIELDS ENTRIES", NOT "A SOURCE IS A DIRECTORY". A directory is
    // one implementation of that and StreamingAssetsLevelSource is the other, but the browser above
    // never learns which kind it is listing - it gets LevelSourceEntry values and a source id to
    // filter and label by. Making the interface directory-shaped would have meant rewriting every
    // consumer the day the second kind landed, which is exactly the day it must not be rewritten.
    //
    // COLLECTION IS ASYNC AND CANCELLABLE because it already needs to be: the folder walk awaits a
    // metadata load per level, and a browser closed mid-scan must stop scanning. It also means an
    // implementation that has to reach the network fits with no change here.
    //
    // The id is a STABLE STRING, not an enum: which sources exist depends on the build spec, so a
    // closed set would have to name every store this game ever ships to. It doubles as the
    // localization key suffix for the source's chip in the browser's filter bar.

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

    // A SOURCE THE GAME MAY NOT WRITE TO CAN STILL LET GO OF A LEVEL. A workshop folder is Steam's:
    // saving into it is overwritten by the next update, and deleting it alone is undone by the next
    // download, since the subscription is what puts it there. So removal is the SOURCE's step first
    // (end the subscription) and only then the ordinary folder delete. A source with no such step -
    // a shipped catalogue - simply does not implement this, and its levels stay undeletable.

    /// <summary> A read-only source whose levels can still be removed from this device. </summary>
    public interface IReleasableLevelSource : ILevelSource
    {
        /// <summary> Lets go of the level in <paramref name="directory"/> (for the workshop,
        /// unsubscribes), so deleting the folder afterwards sticks. False when it could not, and the
        /// folder must then be kept. </summary>
        UniTask<bool> ReleaseAsync(DirectoryInfo directory, CancellationToken token);
    }
}
