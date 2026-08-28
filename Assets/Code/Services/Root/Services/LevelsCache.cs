using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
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
        private readonly List<LevelMetaInfo> _list = new();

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

        /// <summary> The id of the ILevelSource a level was found through, or null. </summary>
        public string SourceOf(LevelMetaInfo info)
            => info.LevelDirectory != null && _sources.TryGetValue(info.LevelDirectory.FullName, out var id)
                ? id
                : null;

        public async UniTask<LevelMetaInfo> RegisterLoad(DirectoryInfo levelDirectory,
            string sourceId = null, CancellationToken token = new())
        {
            var key = levelDirectory.FullName;
            if (sourceId != null) _sources[key] = sourceId;
            if (_cached.TryGetValue(key, out var info))
            {
                if (!info.IsValid())
                {
                    _cached.Remove(key);
                    return info;
                }
            }
            else
            {
                info = await _levelLoader.LoadMetaInfo(levelDirectory, token);

                if (!info.IsValid()) return info;
                _cached.Add(key, info);
            }
            _list.Add(info);
            _entriesUpdated.OnNext(Unit.Default);
            
            return info;
        }

        public void Clear(LevelMetaInfo metaInfo)
        {
            if (metaInfo.IsNotValid())
            {
                Clear();
                return;
            }
            
            var key = metaInfo.LevelDirectory.FullName;
            foreach (var listInfo in _list)
            {
                if (!listInfo.Equals(metaInfo)) 
                    _levelLoader.UnloadMetaInfo(listInfo);
            }
            
            _cached.Clear();
            _cached.Add(key, metaInfo);
            _list.Clear();
            _entriesUpdated.OnNext(Unit.Default);
        }
        public void Clear()
        {
            foreach (var listInfo in _list)
                _levelLoader.UnloadMetaInfo(listInfo);
            _cached.Clear();
            _sources.Clear();
            _list.Clear();
            _entriesUpdated.OnNext(Unit.Default);
        }
    }
}