using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models.Levels;
using Cysharp.Threading.Tasks;

namespace BH.Core.Models.Collections
{
    // WHERE COLLECTIONS COME FROM, on the shape ILevelSource already proved: a source yields entries,
    // carries a stable id that doubles as the filter chip's localization suffix, and says whether the
    // game may write into it. Only the player's own resources/collections/ is writable; a Workshop
    // folder belongs to Steam and would be overwritten by the next update.
    //
    // AN ENTRY IS A FOLDER, never an address: every place a collection can live today is a directory
    // on this device. A collection shipped inside StreamingAssets would need the address form
    // LevelSourceEntry already has, and is out of scope until one ships.

    /// <summary> One collection folder offered by an <see cref="ICollectionSource"/>. </summary>
    public readonly struct CollectionSourceEntry
    {
        /// <summary> Id of the source this came from. </summary>
        public readonly string SourceId;

        /// <summary> The collection's folder. </summary>
        public readonly DirectoryInfo Directory;

        /// <summary> Whether the source vouches for it - see <see cref="LevelSourceConfidence"/>. </summary>
        public readonly LevelSourceConfidence Confidence;

        /// <summary> Built from its parts. </summary>
        public CollectionSourceEntry(string sourceId, DirectoryInfo directory,
            LevelSourceConfidence confidence = LevelSourceConfidence.Confirmed)
        {
            SourceId = sourceId;
            Directory = directory;
            Confidence = confidence;
        }
    }

    /// <summary> A place resource collections are read from. </summary>
    public interface ICollectionSource
    {
        /// <summary> Stable id, used as the filter chip's identity and its localization key suffix. </summary>
        string Id { get; }

        /// <summary> Whether the game may create, edit or delete collections here. </summary>
        bool IsWritable { get; }

        /// <summary> Appends every collection folder this source currently offers. </summary>
        UniTask CollectAsync(List<CollectionSourceEntry> output, CancellationToken token);
    }
}
