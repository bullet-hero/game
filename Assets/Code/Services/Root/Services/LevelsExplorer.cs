using System.Collections.Generic;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Utils;
using BH.Services.Shared.Levels;
using Cysharp.Threading.Tasks;

namespace BH.Services.Root.Services
{
    // Sources are injected (ILevelSource) so a build spec adds its store's folder and a source need not be
    // a folder. The walk must continue past a missing directory: a return there ends the whole scan.

    /// <summary>
    /// Walks every registered <see cref="ILevelSource"/> and registers what it finds with the cache.
    /// </summary>
    public class LevelsExplorer
    {
        private readonly LevelsCache _levelsCache;
        private readonly IReadOnlyList<ILevelSource> _sources;


        public LevelsExplorer(LevelsCache levelsCache, IReadOnlyList<ILevelSource> sources)
        {
            _levelsCache = levelsCache;
            _sources = sources;
        }

        // The sources actually scanned, published because a second container resolve of the list gives a
        // child scope an empty one; a browser must filter by what was walked.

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

        // Answered here because only this type holds the source list and the cache's attribution; the rule
        // is Services.Shared's LevelWritability, so both browser hosts agree.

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

        // Two fetches may overlap (a browser opening while MCP lists levels), so each collects into a
        // list of its own.
        public async UniTask Fetch(CancellationToken token = new())
        {
            var entries = new List<LevelSourceEntry>();

            foreach (var source in _sources)
            {
                if (token.IsCancellationRequested) return;
                await source.CollectAsync(entries, token);
            }

            foreach (var entry in entries)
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