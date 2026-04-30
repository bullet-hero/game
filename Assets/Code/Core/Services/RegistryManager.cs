using System;
using System.Collections.Generic;
using System.Threading;
using BH.Shared.Logging;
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
        
        private readonly SemaphoreSlim _loadSemaphore;
        
        public RegistryManager(ResourceManager resourceManager, LevelStateSettings settings)
        {
            _resourceManager = resourceManager;
            _resourceContext = new ResourceContext(Application.streamingAssetsPath);

            Textures = new TextureRegistry(settings.TextureMaterial, settings.TexturePresets.Count);
            Fonts = new FontRegistry(settings.FontPresets.Count);
            Audios = new AudioRegistry(settings.AudioPresets.Count);
            _id2TypedId = new Dictionary<int, int>(settings.DefaultUserResourcesCapacity);
            
            _loadSemaphore = new SemaphoreSlim(settings.ResourceLoadingLimitCount, settings.ResourceLoadingLimitCount);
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
            var textureTask = LoadTexturesAsync(level.Resources.Textures);
            var fontTask = LoadFontsAsync(level.Resources.Fonts);
            var audioTask = LoadAudiosAsync(level.Resources.Audios);
            await UniTask.WhenAll(textureTask, fontTask, audioTask);
        }

        public void Clear()
        {
            Textures.Clear();
            Fonts.Clear();
            Audios.Clear();
            _id2TypedId.Clear();
        }

        private async UniTask LoadTexturesAsync(List<TextureResource> textureResources)
        {
            var tasks = textureResources.Select(LoadResourceAsync);
            var resourceIds = await UniTask.WhenAll(tasks);

            for (var i = 0; i < textureResources.Count; i++)
            {
                var resourceId = resourceIds[i];
                if (resourceId == ResourceStatic.UndefinedResourceId) continue;

                var textureResource = textureResources[i];
                _id2TypedId.Add(resourceId, textureResource.TextureResourceId);
                Textures.Register(textureResource.TextureResourceId, _resourceManager.GetTexture(resourceId));
            }
        }

        private async UniTask LoadFontsAsync(List<FontResource> fontResources)
        {
            var tasks = fontResources.Select(LoadResourceAsync);
            var resourceIds = await UniTask.WhenAll(tasks);

            for (var i = 0; i < fontResources.Count; i++)
            {
                var resourceId = resourceIds[i];
                if (resourceId == ResourceStatic.UndefinedResourceId) continue;

                var fontResource = fontResources[i];
                _id2TypedId.Add(resourceId, fontResource.FontResourceId);
                Fonts.Register(fontResource.FontResourceId, _resourceManager.GetFont(resourceId));
            }
        }

        private async UniTask LoadAudiosAsync(List<AudioResource> audioResources)
        {
            var tasks = audioResources.Select(LoadResourceAsync);
            var resourceIds = await UniTask.WhenAll(tasks);

            for (var i = 0; i < audioResources.Count; i++)
            {
                var resourceId = resourceIds[i];
                if (resourceId == ResourceStatic.UndefinedResourceId) continue;

                var audioResource = audioResources[i];
                _id2TypedId.Add(resourceId, audioResource.AudioResourceId);
                Audios.Register(audioResource.AudioResourceId, _resourceManager.GetAudio(resourceId));
            }
        }
        
        private async UniTask<int> LoadResourceAsync(Resource resource)
        {
            var tasks = resource.Sources.Select(async key =>
            {
                await _loadSemaphore.WaitAsync().AsUniTask();
                try
                {
                    return await _resourceManager.Load(key.Uri, key.UriType, resource.Type, _resourceContext);
                }
                catch (Exception e)
                {
                    BHLogger.LogException<RegistryManager>(e);
                    return ResourceStatic.UndefinedResourceId;
                }
                finally
                {
                    _loadSemaphore.Release();
                }
            });
            await foreach (var result in UniTask.WhenEach(tasks))
            {
                if (result.IsFaulted) continue;
                if (result.Result != ResourceStatic.UndefinedResourceId)
                    return result.Result; // resourceId
            }
            return ResourceStatic.UndefinedResourceId;
        }
    }
}