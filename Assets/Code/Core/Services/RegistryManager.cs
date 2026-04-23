using System.Collections.Generic;
using BHSDK.Models;
using BHSDK.Models.Resources;
using Core.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Core.Services
{
    public class RegistryManager
    {
        private readonly ResourceManager _resourceManager;
        private readonly ResourceContext _resourceContext;
        
        public readonly TextureRegistry Textures;
        public readonly FontRegistry Fonts;
        public readonly AudioRegistry Audios;
        private readonly Dictionary<int, int> _id2TypedId; // resourceId 2 typedResourceId

        public RegistryManager(ResourceManager resourceManager, LevelStateSettings settings)
        {
            _resourceManager = resourceManager;
            _resourceContext = new ResourceContext(Application.streamingAssetsPath);
            
            Textures = new TextureRegistry(settings.TextureMaterial, settings.TexturePresets.Count);
            Fonts = new FontRegistry(settings.FontPresets.Count);
            Audios = new AudioRegistry(settings.AudioPresets.Count);
            _id2TypedId = new Dictionary<int, int>(settings.DefaultUserResourcesCapacity);
        }
        
        public int GetTypedResourceId(int resourceId) => _id2TypedId[resourceId];

        public void BuildGameDefined(LevelStateSettings settings)
        {
            for (var textureResourceId = 0; textureResourceId < settings.TexturePresets.Count; textureResourceId++)
                Textures.Register(textureResourceId, settings.TexturePresets[textureResourceId]);
            for (var fontResourceId = 0; fontResourceId < settings.FontPresets.Count; fontResourceId++)
                Fonts.Register(fontResourceId, settings.FontPresets[fontResourceId]);
            for (var audioResourceId = 0; audioResourceId < settings.AudioPresets.Count; audioResourceId++)
                Audios.Register(audioResourceId, settings.AudioPresets[audioResourceId]);
        }
        public async UniTask LoadBuildUserDefined(Level level)
        {
            // TODO parallel all loading, too long to wait every resource
            
            foreach (var textureResource in level.Resources.Textures)
            {
                var resourceId = await LoadResourceAsync(textureResource);
                if (resourceId == ResourceStatic.UndefinedResourceId) continue;
                _id2TypedId.Add(resourceId, textureResource.TextureResourceId);
                Textures.Register(textureResource.TextureResourceId, _resourceManager.GetTexture(resourceId));
            }
            foreach (var fontResource in level.Resources.Fonts)
            {
                var resourceId = await LoadResourceAsync(fontResource);
                if (resourceId == ResourceStatic.UndefinedResourceId) continue;
                _id2TypedId.Add(resourceId, fontResource.FontResourceId);
                Fonts.Register(fontResource.FontResourceId, _resourceManager.GetFont(resourceId));
            }
            foreach (var audioResource in level.Resources.Audios)
            {
                var resourceId = await LoadResourceAsync(audioResource);
                if (resourceId == ResourceStatic.UndefinedResourceId) continue;
                _id2TypedId.Add(resourceId, audioResource.AudioResourceId);
                Audios.Register(audioResource.AudioResourceId, _resourceManager.GetAudio(resourceId));
            }
        }
        public void Clear()
        {
            Textures.Clear();
            Fonts.Clear();
            Audios.Clear();
            _id2TypedId.Clear();
        }
        
        private async UniTask<int> LoadResourceAsync(Resource resource)
        {
            foreach (var resourceKey in resource.Sources)
            {
                var resourceId = await _resourceManager.Load(resourceKey.Uri, 
                    resourceKey.UriType, resource.Type, _resourceContext);
                if (resourceId != ResourceStatic.UndefinedResourceId) return resourceId;
            }
            return ResourceStatic.UndefinedResourceId;
        }
    }
}