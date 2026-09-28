using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    public class LevelsCache : IDisposable
    {
        private readonly LevelLoaderService _levelLoader;
        
        private readonly Dictionary<string, LevelMetaInfo> _cached = new();

        // WHICH SOURCE EACH LEVEL CAME FROM, kept beside the cache rather than inside
        // LevelMetaInfo. That struct describes what a level IS - its metadata, its formats,
        // whether it is encrypted - and the source is a fact about the SCAN that found it. The
        // same folder reached through two configured sources is the same level; it is the browser
        // that has to say which chip it sits under.
        private readonly Dictionary<string, string> _sources = new();
        private readonly Dictionary<string, LevelSourceConfidence> _confidence = new();
        private readonly List<LevelMetaInfo> _list = new();

        // WHAT IS IN _list RIGHT NOW, by key. The dedup asks THIS rather than the cache, and the
        // difference is the whole bug it replaced: Clear(metaInfo) keeps one level cached while
        // emptying the list, so "already cached" and "already listed" stop meaning the same thing
        // the moment a level is opened. Deduping on the cache made the next scan skip exactly the
        // level whose preview had just been opened - it vanished from the browser, one per visit.
        private readonly HashSet<string> _listed = new();

        private readonly Subject<Unit> _entriesUpdated = new();
        public IObservable<Unit> EntriesUpdated => _entriesUpdated;
        public List<LevelMetaInfo> List => _list;
        
        public LevelsCache(LevelLoaderService levelLoader)
        {
            _levelLoader = levelLoader;
        }
        public void Dispose()
        {
            
        }

        // KEYED BY THE RESOLVED BASE, which is a folder's full path for a folder and a URI for a
        // level the game ships - the one identity both kinds have. It was LevelDirectory.FullName,
        // which a builtin level cannot answer at all.
        //
        // The key is also the DEDUP, and that half genuinely did not work before: one folder reached
        // through two configured sources was loaded once and then added to the list TWICE, because a
        // cache hit fell through to the same _list.Add as a miss. The early return below is the fix,
        // and it also settles which source wins - the FIRST that offered the level, matching the
        // order RootScope composes them in, rather than whichever scanned last.
        private static string KeyOf(LevelMetaInfo info) => info.BaseLocation;

        /// <summary> The id of the ILevelSource a level was found through, or null. </summary>
        public string SourceOf(LevelMetaInfo info)
            => KeyOf(info) is { } key && _sources.TryGetValue(key, out var id) ? id : null;

        // Recorded and answered exactly as the source id is, including "first wins": a level reached
        // through two sources is attributed to the one that offered it first, and its confidence has
        // to come from that same offer or the card would say one source's word about another's.

        /// <summary> How sure the source was about a level. `Confirmed` for everything a source with
        /// one way of looking produced, which is every source but the Steam workshop. </summary>
        public LevelSourceConfidence ConfidenceOf(LevelMetaInfo info)
            => KeyOf(info) is { } key && _confidence.TryGetValue(key, out var value)
                ? value
                : LevelSourceConfidence.Confirmed;

        public async UniTask<LevelMetaInfo> RegisterLoad(LevelLocation location,
            string sourceId = null, CancellationToken token = new(),
            LevelSourceConfidence confidence = LevelSourceConfidence.Confirmed)
        {
            if (location.IsNotValid()) return default;

            var key = location.BaseLocation;

            // RECORDED BEFORE THE CACHE IS CONSULTED, and "first wins" is expressed by not
            // overwriting rather than by only running on a miss. Those are the same thing on a first
            // scan and completely different on a later one: _sources is wiped by the parameterless
            // Clear(), which Clear(metaInfo) falls back to whenever no level is open, so a re-scan
            // that hits the cache used to leave every level unattributed - and an unattributed level
            // reads as writable, which sent a builtin one into the editor's own load path.
            if (sourceId != null && !_sources.ContainsKey(key))
            {
                _sources[key] = sourceId;
                _confidence[key] = confidence;
            }

            if (_cached.TryGetValue(key, out var info))
            {
                if (!info.IsValid())
                {
                    _cached.Remove(key);
                    return info;
                }

                Publish(key, info);
                return info;
            }

            // Without its cover: a scan is one metadata read per level plus one image decode per
            // level, and the second half is what makes a library of any size feel slow to open.
            // LoadLogos below fills them in afterwards, so the list draws its text first.
            info = await _levelLoader.LoadMetaInfo(location, token, loadLogo: false);
            if (!info.IsValid())
            {
                // A folder with no readable metadata is not a level. It used to vanish without a word;
                // a Workshop item still downloading, or one that turns out to be something else, is
                // worth one line when somebody is looking for it.
                BHLogger.Log<LevelsCache>($"Not a level (no readable metadata): {key}");
                return info;
            }

            _cached.Add(key, info);
            Publish(key, info);

            return info;
        }

        // The one place a level enters the list, so "listed once" is a property of this method
        // rather than of every caller. A second source offering the same folder is what it swallows.
        private void Publish(string key, in LevelMetaInfo info)
        {
            if (!_listed.Add(key)) return;

            _list.Add(info);
            _entriesUpdated.OnNext(Unit.Default);
        }

        // THE COVERS, SECOND PASS. It belongs here rather than in the browser for one reason:
        // whoever loads a logo owns its ResourceId, and this is what unloads them (UnloadMetaInfo,
        // through Clear). A view loading its own covers would leak one texture per level per scan,
        // since the cache would still be unloading the Null id it was handed.
        //
        // One EntriesUpdated per level rather than one at the end: a cover appearing is worth a
        // repaint on its own, and the list is already built by then.
        public async UniTask LoadLogos(CancellationToken token = new())
        {
            for (var i = 0; i < _list.Count; i++)
            {
                if (token.IsCancellationRequested) return;

                var info = _list[i];
                var withLogo = await _levelLoader.LoadLogo(info, token);
                if (withLogo.LogoResourceId == info.LogoResourceId) continue;

                _list[i] = withLogo;
                _cached[KeyOf(withLogo)] = withLogo;
                _entriesUpdated.OnNext(Unit.Default);
            }
        }

        public void Clear(LevelMetaInfo metaInfo)
        {
            if (metaInfo.IsNotValid())
            {
                Clear();
                return;
            }
            
            var key = KeyOf(metaInfo);
            foreach (var listInfo in _list)
            {
                if (!listInfo.Equals(metaInfo)) 
                    _levelLoader.UnloadMetaInfo(listInfo);
            }
            
            _cached.Clear();
            _cached.Add(key, metaInfo);
            _list.Clear();
            _listed.Clear();
            _entriesUpdated.OnNext(Unit.Default);
        }
        public void Clear()
        {
            foreach (var listInfo in _list)
                _levelLoader.UnloadMetaInfo(listInfo);
            _cached.Clear();
            _sources.Clear();
            _confidence.Clear();
            _list.Clear();
            _listed.Clear();
            _entriesUpdated.OnNext(Unit.Default);
        }
    }
}