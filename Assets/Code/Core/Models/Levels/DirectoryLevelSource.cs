using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Core.Models.Levels
{
    // A folder of level folders. Whether it may create itself is a constructor argument (the player's folder
    // yes, a workshop folder never). A missing folder is a non-event: `continue`, never `return`.

    /// <summary> Levels read out of a directory, one subfolder per level. </summary>
    public class DirectoryLevelSource : ILevelSource
    {
        private readonly DirectoryInfo _root;
        private readonly bool _createIfMissing;

        public DirectoryLevelSource(string id, DirectoryInfo root, bool isWritable, bool createIfMissing)
        {
            Id = id;
            _root = root;
            IsWritable = isWritable;
            _createIfMissing = createIfMissing;
        }

        public string Id { get; }
        public bool IsWritable { get; }

        /// <summary> The folder this reads, for whoever has to save into it. </summary>
        public DirectoryInfo Root => _root;

        public UniTask CollectAsync(List<LevelSourceEntry> output, CancellationToken token)
        {
            if (_root == null) return UniTask.CompletedTask;

            if (!_root.Exists)
            {
                if (!_createIfMissing) return UniTask.CompletedTask;

                BHLogger.Log<DirectoryLevelSource>($"Create levels directory: {_root.FullName}");
                _root.Create();
                return UniTask.CompletedTask;
            }

            foreach (var directory in _root.EnumerateDirectories())
            {
                if (token.IsCancellationRequested) break;
                output.Add(LevelSourceEntry.OfDirectory(Id, directory));
            }

            return UniTask.CompletedTask;
        }
    }
}
