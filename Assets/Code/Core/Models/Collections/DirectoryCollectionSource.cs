using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.SDK.Models;
using BH.SDK.Serialization.Serializers;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Core.Models.Collections
{
    // A FOLDER OF COLLECTION FOLDERS, the collection twin of DirectoryLevelSource, with the same rule
    // about creating itself: the player's own folder is created on first use, anybody else's never.
    //
    // A SUBFOLDER WITHOUT A MANIFEST IS NOT OFFERED. Unlike a level folder, which the level cache probes
    // and drops on its own, a collection is classified HERE, because the same folder of Workshop items
    // holds levels and collections side by side and each consumer must see only its own kind.

    /// <summary> Collections read out of a directory, one subfolder per collection. </summary>
    public sealed class DirectoryCollectionSource : ICollectionSource
    {
        private readonly DirectoryInfo _root;
        private readonly bool _createIfMissing;

        public DirectoryCollectionSource(string id, DirectoryInfo root, bool isWritable, bool createIfMissing)
        {
            Id = id;
            _root = root;
            IsWritable = isWritable;
            _createIfMissing = createIfMissing;
        }

        public string Id { get; }
        public bool IsWritable { get; }

        /// <summary> The folder this reads, for whoever creates a collection in it. </summary>
        public DirectoryInfo Root => _root;

        public UniTask CollectAsync(List<CollectionSourceEntry> output, CancellationToken token)
        {
            if (_root == null) return UniTask.CompletedTask;

            if (!_root.Exists)
            {
                if (!_createIfMissing) return UniTask.CompletedTask;

                BHLogger.Log<DirectoryCollectionSource>($"Create collections directory: {_root.FullName}");
                _root.Create();
                return UniTask.CompletedTask;
            }

            foreach (var directory in _root.EnumerateDirectories())
            {
                if (token.IsCancellationRequested) break;
                if (HasManifest(directory)) output.Add(new CollectionSourceEntry(Id, directory));
            }

            return UniTask.CompletedTask;
        }

        /// <summary> Whether a folder holds a collection manifest in any format. </summary>
        public static bool HasManifest(DirectoryInfo directory)
        {
            foreach (var format in SerializationTypeExtensions.ProbeOrder)
                if (File.Exists(Path.Combine(directory.FullName, FileNames.CollectionFileBaseName + format.ToFileExtension())))
                    return true;
            return false;
        }
    }
}
