using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BHSDK.Models;
using BHSDK.Models.Enum.Resources;
using BHSDK.Models.Resources;
using BHSDK.Serialization;
using Core.Models;
using Core.Services;
using Core.Utils;
using Cysharp.Threading.Tasks;
using Services.Utils;

namespace Services.Menu.Utils
{
    public class PlaylistsCache
    {
        private readonly HashSet<string> _keys = new();
        private readonly List<LevelInfo> _infos = new();
        private readonly SerializationService _serializationService;
        private readonly ResourceManager _resourceManager;

        public event Action EntriesUpdated;
        public List<LevelInfo> Infos => _infos;
        
        public PlaylistsCache(SerializationService serializationService, ResourceManager resourceManager)
        {
            _serializationService = serializationService;
            _resourceManager = resourceManager;
        }

        public async UniTask<LevelInfo> RegisterLoad(DirectoryInfo levelDirectory, CancellationToken token)
        {
            var key = levelDirectory.FullName;
            if (!_keys.Add(key)) return default;
            
            var entry = await Load(levelDirectory, token);
            if (entry.IsValid())
            {
                _infos.Add(entry);
                EntriesUpdated?.Invoke();
            }
            else _keys.Remove(key);
            return entry;
        }

        public void Clear()
        {
            _keys.Clear();
            _infos.Clear();
            EntriesUpdated?.Invoke();
        }

        public async UniTask<LevelInfo> Load(DirectoryInfo levelDirectory, CancellationToken token)
        {
            foreach (var levelFiles in levelDirectory.EnumerateFiles())
            {
                await UniTask.Yield(token);
                
                if (levelFiles.Name == FileNames.MetadataFileName)
                {
                    var json = await File.ReadAllTextAsync(levelFiles.FullName, token);
                    var meta = _serializationService.DeserializeData<LevelMeta>(json);
                    
                    var resourceId = await _resourceManager.Load(meta.LevelLogo.Uri,
                        meta.LevelLogo.UriType, ResourceType.Texture, ResourceUtils.CreateContext(levelDirectory), token);
                    var logo = resourceId == Resource.UninitializedId ? null : _resourceManager.GetTexture(resourceId);
                    var info = new LevelInfo(levelDirectory, meta, logo);
                    return info;
                }
            }
            return new LevelInfo();
        }
    }
}