using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BHSDK.Models;
using BHSDK.Models.Enum.Resources;
using BHSDK.Models.Resources;
using BHSDK.Serialization;
using Core.Services;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Services.Menu.Utils
{
    public class PlaylistsCache
    {
        public struct Entry
        {
            public DirectoryInfo LevelDirectory;
            public LevelMeta Meta;
            public Texture Logo;
            
            // TODO add Steam folder support
            // TODO add readonly resources support (Addressables, Resources)

            public bool IsValid() => LevelDirectory != null;
            
            public Entry(DirectoryInfo levelDirectory, LevelMeta meta, Texture logo = null)
            {
                LevelDirectory = levelDirectory;
                Meta = meta;
                Logo = logo;
            }
        }
        
        private readonly Dictionary<string, Entry> _entries = new();
        private readonly SerializationService _serializationService;
        private readonly ResourceManager _resourceManager;

        public PlaylistsCache(SerializationService serializationService, ResourceManager resourceManager)
        {
            _serializationService = serializationService;
            _resourceManager = resourceManager;
        }

        public async UniTask<Entry> GetOrLoad(DirectoryInfo levelDirectory, CancellationToken token)
        {
            var key = levelDirectory.FullName;
            if (_entries.TryGetValue(key, out var entry))
                return entry;
            
            entry = await Load(levelDirectory, token);
            if (entry.IsValid()) _entries[key] = entry;
            return entry;
        }

        public void Clear()
        {
            _entries.Clear();
        }

        public async UniTask<Entry> Load(DirectoryInfo levelDirectory, CancellationToken token)
        {
            await UniTask.Yield(token);
            
            foreach (var levelFiles in levelDirectory.EnumerateFiles())
            {
                if (levelFiles.Name == FileNames.MetadataFileName)
                {
                    var json = await File.ReadAllTextAsync(levelFiles.FullName, token);
                    var meta = _serializationService.DeserializeData<LevelMeta>(json);

                    var resourceId = await _resourceManager.Load(meta.LevelLogo.Uri, meta.LevelLogo.UriType, ResourceType.Texture, token);
                    var logo = resourceId == Resource.UninitializedId ? null : _resourceManager.GetTexture(resourceId);
                    var entry = new Entry(levelDirectory, meta, logo);
                    return entry;
                }
            }
            return new Entry();
        }
    }
}