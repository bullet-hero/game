using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Core.Models.Levels
{
    // A FOLDER OF LEVEL FOLDERS - the only implementation there is today, and the shape both the
    // player's own directory and a store's workshop directory take.
    //
    // WHETHER IT MAY CREATE ITSELF IS A CONSTRUCTOR ARGUMENT, and that distinction is the bug this
    // type was written to make impossible. The player's own levels folder SHOULD be created on first
    // run - that is where their work goes. A workshop folder must NOT: it belongs to the store, its
    // absence means "this player has subscribed to nothing" or "the store is not installed", and
    // creating it invents a directory in somebody else's tree that the store will never look at.
    //
    // A missing folder is otherwise a NON-EVENT: it appends nothing and returns. The version of this
    // walk that lived in LevelsExplorer used `return` where it meant `continue`, which was harmless
    // while there was exactly one source and would have silently truncated the whole scan at the
    // first absent one the moment there were two.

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
