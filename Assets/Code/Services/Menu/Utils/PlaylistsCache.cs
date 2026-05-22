using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.SDK.Models;
using BH.SDK.Models.Enum.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Serialization;
using Core.Models;
using Core.Services;
using Core.Utils;
using Cysharp.Threading.Tasks;

namespace BH.Services.Menu.Utils
{
    public class PlaylistsCache
    {
        private readonly LevelLoaderService _levelLoader;
        
        private readonly Dictionary<string, LevelMetaInfo> _cached = new();
        private readonly List<LevelMetaInfo> _list = new();

        public event Action EntriesUpdated;
        public List<LevelMetaInfo> List => _list;
        
        public PlaylistsCache(LevelLoaderService levelLoader)
        {
            _levelLoader = levelLoader;
        }

        public async UniTask<LevelMetaInfo> RegisterLoad(DirectoryInfo levelDirectory, CancellationToken token)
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
            EntriesUpdated?.Invoke();
            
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
            EntriesUpdated?.Invoke();
        }
        public void Clear()
        {
            foreach (var listInfo in _list)
                _levelLoader.UnloadMetaInfo(listInfo);
            _cached.Clear();
            _list.Clear();
            EntriesUpdated?.Invoke();
        }
    }
}