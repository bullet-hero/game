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

        public async UniTask<LevelMetaInfo> RegisterLoad(DirectoryInfo levelDirectory, CancellationToken token = new())
        {
            var key = levelDirectory.FullName;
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
            _list.Clear();
            _entriesUpdated.OnNext(Unit.Default);
        }
    }
}