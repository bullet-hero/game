using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services.Registries;
using BH.SDK.Models;
using BH.SDK.Models.Resources;
using BH.SDK.Rules;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    public class RegistryManager : IDisposable
    {
        private readonly ResourceManager _resourceManager;
        private readonly GameResources _gameResources;
        private readonly ResourceSettings _resourceSettings;

        public readonly TextureRegistry Textures;
        public readonly FontRegistry Fonts;
        public readonly AudioRegistry Audios;
        private readonly Dictionary<int, int> _id2TypedId; // resourceId 2 typedResourceId
        
        private readonly SemaphoreSlim _loadSemaphore;
        
        public RegistryManager(ResourceManager resourceManager,
            GameResources gameResources, ResourceSettings resourceSettings)
        {
            _resourceManager = resourceManager;
            _gameResources = gameResources;
            _resourceSettings = resourceSettings;

            Textures = new TextureRegistry(gameResources.TextureMaterial, resourceSettings.MaxDefinedTexture);
            Fonts = new FontRegistry(resourceSettings.MaxDefinedFont);
            Audios = new AudioRegistry(resourceSettings.MaxDefinedAudio);
            _id2TypedId = new Dictionary<int, int>(resourceSettings.DefaultUserResourcesCapacity);
            
            _loadSemaphore = new SemaphoreSlim(resourceSettings.ResourceLoadingLimitCount, resourceSettings.ResourceLoadingLimitCount);
        }

        public int GetTypedResourceId(int resourceId) => _id2TypedId[resourceId];

        public UniTask LoadGameDefined(CancellationToken token = new()) // TODO make async (via Addressables)
        {
            for (var textureResourceId = 0; textureResourceId < _gameResources.TexturePresets.Count; textureResourceId++)
                Textures.Register(textureResourceId, _gameResources.TexturePresets[textureResourceId]);
            for (var fontResourceId = 0; fontResourceId < _gameResources.FontPresets.Count; fontResourceId++)
                Fonts.Register(fontResourceId, _gameResources.FontPresets[fontResourceId]);
            for (var audioResourceId = 0; audioResourceId < _gameResources.AudioPresets.Count; audioResourceId++)
                Audios.Register(audioResourceId, _gameResources.AudioPresets[audioResourceId]);
            return UniTask.CompletedTask;
        }
        public void UnloadGameDefined()
        {
            for (var textureResourceId = 0; textureResourceId < _gameResources.TexturePresets.Count; textureResourceId++)
                Textures.Unregister(textureResourceId);
            for (var fontResourceId = 0; fontResourceId < _gameResources.FontPresets.Count; fontResourceId++)
                Fonts.Unregister(fontResourceId);
            for (var audioResourceId = 0; audioResourceId < _gameResources.AudioPresets.Count; audioResourceId++)
                Audios.Unregister(audioResourceId);
        }

        public async UniTask LoadUserDefined(LevelResources resources, ResourceContext context, CancellationToken token = new())
        {
            var textureTask = LoadTexturesAsync(resources.Textures, context, token);
            var fontTask = LoadFontsAsync(resources.Fonts, context, token);
            var audioTask = LoadAudiosAsync(resources.Audios, context, token);
            await UniTask.WhenAll(textureTask, fontTask, audioTask);
        }
        public void UnloadUserDefined(LevelResources resources)
        {
            foreach (var textureResource in resources.Textures)
                Textures.Unregister(textureResource.TextureResourceId);
            foreach (var fontResource in resources.Fonts)
                Fonts.Unregister(fontResource.FontResourceId);
            foreach (var audioResource in resources.Audios)
                Audios.Unregister(audioResource.AudioResourceId);
        }

        public void Clear()
        {
            foreach (var resourceId in _id2TypedId.Keys)
                _resourceManager.Unload(resourceId);
            
            Textures.Clear();
            Fonts.Clear();
            Audios.Clear();
            _id2TypedId.Clear();
        }

        private async UniTask LoadTexturesAsync(List<TextureResource> textureResources,
            ResourceContext context, CancellationToken token = new())
        {
            var tasks = textureResources
                .Select(resource => LoadResourceAsync(resource, context, token));
            var resourceIds = await UniTask.WhenAll(tasks);

            for (var i = 0; i < textureResources.Count; i++)
            {
                var resourceId = resourceIds[i];
                if (resourceId == IdRules.NullResourceId) continue;

                var textureResource = textureResources[i];
                _id2TypedId.Add(resourceId, textureResource.TextureResourceId);
                Textures.Register(textureResource.TextureResourceId, _resourceManager.GetTexture(resourceId));
            }
        }

        private async UniTask LoadFontsAsync(List<FontResource> fontResources,
            ResourceContext context, CancellationToken token = new())
        {
            var tasks = fontResources
                .Select(resource => LoadResourceAsync(resource, context, token));
            var resourceIds = await UniTask.WhenAll(tasks);

            for (var i = 0; i < fontResources.Count; i++)
            {
                var resourceId = resourceIds[i];
                if (resourceId == IdRules.NullResourceId) continue;

                var fontResource = fontResources[i];
                _id2TypedId.Add(resourceId, fontResource.FontResourceId);
                Fonts.Register(fontResource.FontResourceId, _resourceManager.GetFont(resourceId));
            }
        }

        private async UniTask LoadAudiosAsync(List<AudioResource> audioResources,
            ResourceContext context, CancellationToken token = new())
        {
            var tasks = audioResources
                .Select(resource => LoadResourceAsync(resource, context, token));
            var resourceIds = await UniTask.WhenAll(tasks);

            for (var i = 0; i < audioResources.Count; i++)
            {
                var resourceId = resourceIds[i];
                if (resourceId == IdRules.NullResourceId) continue;

                var audioResource = audioResources[i];
                _id2TypedId.Add(resourceId, audioResource.AudioResourceId);
                Audios.Register(audioResource.AudioResourceId, _resourceManager.GetAudio(resourceId));
            }
        }
        
        private async UniTask<int> LoadResourceAsync(Resource resource, ResourceContext context, CancellationToken token = new())
        {
            var tasks = resource.Sources.Select(async key =>
            {
                await _loadSemaphore.WaitAsync().AsUniTask();
                try
                {
                    return await _resourceManager.Load(key.Uri, key.UriType, resource.Type, context, token);
                }
                catch (Exception e)
                {
                    BHLogger.LogException<RegistryManager>(e);
                    return IdRules.NullResourceId;
                }
                finally
                {
                    _loadSemaphore.Release();
                }
            });
            await foreach (var result in UniTask.WhenEach(tasks))
            {
                if (result.IsFaulted) continue;
                if (result.Result != IdRules.NullResourceId)
                    return result.Result; // resourceId
            }
            return IdRules.NullResourceId;
        }

        public void Dispose()
        {
            Clear();
            _loadSemaphore.Dispose();
        }
    }
}