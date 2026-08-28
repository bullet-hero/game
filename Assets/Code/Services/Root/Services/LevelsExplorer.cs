using System.Collections.Generic;
using System.Threading;
using BH.Core.Models.Levels;
using BH.Core.Utils;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services
{
    // ONE SOURCE USED TO BE HARD-CODED HERE - a single-element List<DirectoryInfo> built in the
    // constructor - and the walk over it had a bug that only a second source could expose: a missing
    // directory did `Create()` and then `return`, where it meant `continue`. With one source that is
    // the same thing. With two it silently ends the whole scan at the first absent one, so a Steam
    // build whose workshop folder happens to sort first would have listed no levels at all.
    //
    // Sources are injected now (Core's ILevelSource), which is what lets a build spec add its store's
    // own folder without this file knowing which store, and what leaves room for a source that is not
    // a folder at all - see LevelSourceIds' Addressables note.
    //
    // WHAT THIS STILL ASSUMES is that an entry has a DirectoryInfo, because LevelsCache below it
    // does: the metadata loaders take a directory. That is the seam an Addressables source has to
    // widen, and it is deliberately left as a skip rather than a throw so a source that produces
    // addresses can be registered before the loaders can read them.

    /// <summary>
    /// Walks every registered <see cref="ILevelSource"/> and registers what it finds with the cache.
    /// </summary>
    public class LevelsExplorer
    {
        private readonly LevelsCache _levelsCache;
        private readonly IReadOnlyList<ILevelSource> _sources;

        private readonly List<LevelSourceEntry> _entries = new();

        public LevelsExplorer(LevelsCache levelsCache, IReadOnlyList<ILevelSource> sources)
        {
            _levelsCache = levelsCache;
            _sources = sources;
        }

        /// <summary> The writable source, i.e. where a new level is created. Null when a build ships
        /// with none, which no build does today. </summary>
        public ILevelSource Writable
        {
            get
            {
                foreach (var source in _sources)
                {
                    if (source.IsWritable) return source;
                }

                return null;
            }
        }

        public async UniTask Fetch(CancellationToken token = new())
        {
            _entries.Clear();

            foreach (var source in _sources)
            {
                if (token.IsCancellationRequested) return;
                await source.CollectAsync(_entries, token);
            }

            foreach (var entry in _entries)
            {
                if (token.IsCancellationRequested) return;
                if (!entry.IsDirectory) continue;

                await _levelsCache.RegisterLoad(entry.Directory, entry.SourceId, token);
            }
        }

        /// <summary> The source every build has: the player's own folder, created on first run. </summary>
        public static ILevelSource CreateLocalSource() => new DirectoryLevelSource(
            LevelSourceIds.Local, PathUtils.GetLevelDirectoryInfo(),
            isWritable: true, createIfMissing: true);
    }
}