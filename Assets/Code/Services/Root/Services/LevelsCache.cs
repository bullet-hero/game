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

        // The source is a fact about the SCAN, not about what a level IS, so it sits beside LevelMetaInfo.
        private readonly Dictionary<string, string> _sources = new();
        private readonly Dictionary<string, LevelSourceConfidence> _confidence = new();
        private readonly List<LevelMetaInfo> _list = new();

        // What is in _list now. Dedup asks THIS, not the cache: Clear(metaInfo) keeps a level cached while
        // emptying the list, and deduping on the cache hid the level whose preview had just been opened.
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

        // Keyed by the resolved base (folder path or URI). The key is also the dedup: a cache hit returns
        // early instead of adding again, and the FIRST source that offered a level wins (RootScope order).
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

            // Recorded before the cache is consulted, first wins by not overwriting: Clear() wipes _sources,
            // and an unattributed level reads as writable (a builtin one reached the editor's load path).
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

            // An overlapping fetch registered the same folder during the await: keep the first. This copy
            // was read without its cover, so it holds nothing to unload.
            if (_cached.TryGetValue(key, out var first))
            {
                Publish(key, first);
                return first;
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

        // Belongs here: whoever loads a logo owns its ResourceId, and this unloads them (UnloadMetaInfo).
        // One EntriesUpdated per level, so a cover appearing repaints on its own.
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