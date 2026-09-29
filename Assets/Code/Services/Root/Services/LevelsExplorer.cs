using System.Collections.Generic;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Utils;
using BH.Services.Shared.Levels;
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
    // own folder without this file knowing which store, and what makes a source that is not a folder
    // at all possible - the game's own StreamingAssets catalogue is one.
    //
    // THE SEAM THIS FILE USED TO NAME IS CLOSED. An entry that had no DirectoryInfo was skipped here,
    // because everything below took a directory; it now carries a LevelLocation, which a folder and a
    // URI both answer, and the skip is gone. Nothing here knows which kind it just registered.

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

        // THE SOURCES THIS ACTUALLY SCANS, published because asking the container for them a second
        // time does not give the same answer. VContainer resolves IReadOnlyList<T> both as a
        // registered instance AND as "every T registered in this scope"; a CHILD scope taking the
        // second reading finds no ILevelSource of its own and gets an empty list. This service is
        // built in the root scope, so its own list is the real one - and a browser filtering by
        // source has to filter by what was walked, not by what a second resolve happened to return.

        /// <summary> The sources walked by <see cref="Fetch"/>, in composition order. </summary>
        public IReadOnlyList<ILevelSource> Sources => _sources;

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

        // Answered HERE because this is the one type that holds both halves of it - the source list
        // and, through the cache, which source each level was attributed to. The rule itself is
        // Services.Shared's LevelWritability, so the browser's two hosts and this service cannot
        // disagree about which levels may be edited and which may be deleted.

        /// <summary> Whether this level may be written to - edited in place, or deleted. </summary>
        public bool IsWritable(LevelMetaInfo info)
            => LevelWritability.Resolve(info.LevelDirectory != null, _levelsCache.SourceOf(info), _sources);

        /// <summary> The read-only source that can still let go of this level (the workshop), or null
        /// when the level is writable, shipped, or unattributed. </summary>
        public IReleasableLevelSource ReleasableSourceOf(LevelMetaInfo info)
        {
            if (info.LevelDirectory == null || IsWritable(info)) return null;

            var id = _levelsCache.SourceOf(info);
            foreach (var source in _sources)
                if (source.Id == id) return source as IReleasableLevelSource;

            return null;
        }

        /// <summary> Whether this level may be deleted from this device: a writable one, or one whose
        /// read-only source can release it first. </summary>
        public bool IsRemovable(LevelMetaInfo info) => IsWritable(info) || ReleasableSourceOf(info) != null;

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

                await _levelsCache.RegisterLoad(entry.Location, entry.SourceId, token, entry.Confidence);
            }

            // Covers last, so the browser draws every title, author and badge before the first image
            // is decoded rather than after the last one.
            await _levelsCache.LoadLogos(token);
        }

        /// <summary> The source every build has: the player's own folder, created on first run. </summary>
        public static ILevelSource CreateLocalSource() => new DirectoryLevelSource(
            LevelSourceIds.Local, PathUtils.GetLevelDirectoryInfo(),
            isWritable: true, createIfMissing: true);
    }
}