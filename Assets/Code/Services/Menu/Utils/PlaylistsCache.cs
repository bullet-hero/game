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
        
        private readonly HashSet<string> _keys = new();
        private readonly List<LevelInfo> _infos = new();

        public event Action EntriesUpdated;
        public List<LevelInfo> Infos => _infos;
        
        public PlaylistsCache(LevelLoaderService levelLoader)
        {
            _levelLoader = levelLoader;
        }

        public async UniTask<LevelInfo> RegisterLoad(DirectoryInfo levelDirectory, CancellationToken token)
        {
            var key = levelDirectory.FullName;
            if (!_keys.Add(key)) return default;
            
            var info = await _levelLoader.LoadMetaInfo(levelDirectory, token);
            if (info.IsValid())
            {
                _infos.Add(info);
                EntriesUpdated?.Invoke();
            }
            else _keys.Remove(key);
            return info;
        }
        public void Clear()
        {
            _keys.Clear();
            _infos.Clear();
            EntriesUpdated?.Invoke();
        }
    }
}