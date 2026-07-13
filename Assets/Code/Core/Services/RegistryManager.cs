using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Extensions;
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
        
        // dictionaries for user defined resources, game defined is preloaded and uses predefined ids
        private readonly Dictionary<int, int> _id2TypedId; // resourceId 2 typedResourceId
        private readonly Dictionary<int, int> _textureId2Id; // textureResourceId 2 resourceId
        private readonly Dictionary<int, int> _fontId2Id; // fontResourceId 2 resourceId
        private readonly Dictionary<int, int> _audioId2Id; // audioResourceId 2 resourceId
        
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
            _textureId2Id = new Dictionary<int, int>(resourceSettings.DefaultUserResourcesCapacity);
            _fontId2Id = new Dictionary<int, int>(resourceSettings.DefaultUserResourcesCapacity);
            _audioId2Id = new Dictionary<int, int>(resourceSettings.DefaultUserResourcesCapacity);
            
            _loadSemaphore = new SemaphoreSlim(resourceSettings.ResourceLoadingLimitCount, resourceSettings.ResourceLoadingLimitCount);
        }

        public int GetTypedResourceId(int resourceId) => _id2TypedId[resourceId];
        public int GetResourceId_Texture(int textureResourceId) => _textureId2Id[textureResourceId];
        public int GetResourceId_Font(int fontResourceId) => _fontId2Id[fontResourceId];
        public int GetResourceId_Audio(int audioResourceId) => _audioId2Id[audioResourceId];

        // Game defined resources loads with default Unity loader, there's no need Addressables
        // Why? Because LevelPlayer exists and play all game time, for player required this game resources,
        // therefore best way to load them - with default Unity method
        
        public void RegisterGameDefined()
        {
            for (var textureResourceId = 0; textureResourceId < _gameResources.TexturePresetsCount; textureResourceId++)
            {
                var uv = _gameResources.CalculateAtlasUV(textureResourceId);
                Textures.Register(textureResourceId, _gameResources.TexturePresetsAtlas, uv);
            }
            for (var fontResourceId = 0; fontResourceId < _gameResources.FontPresets.Count; fontResourceId++)
                Fonts.Register(fontResourceId, _gameResources.FontPresets[fontResourceId]);
            for (var audioResourceId = 0; audioResourceId < _gameResources.AudioPresets.Count; audioResourceId++)
                Audios.Register(audioResourceId, _gameResources.AudioPresets[audioResourceId]);
        }
        public void UnregisterGameDefined()
        {
            for (var textureResourceId = 0; textureResourceId < _gameResources.TexturePresetsCount; textureResourceId++)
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
                RemoveUserTexture(textureResource.TextureResourceId);
            foreach (var fontResource in resources.Fonts)
                RemoveUserFont(fontResource.FontResourceId);
            foreach (var audioResource in resources.Audios)
                RemoveUserAudio(audioResource.AudioResourceId);
        }

        // Incremental add/remove of a SINGLE user resource, for editing an already-open level
        // (LoadUserDefined/UnloadUserDefined above only support loading/unloading everything at
        // once, on level open/close). Callers are responsible for keeping the level model's
        // LevelResources lists (the persisted source of truth, saved via LevelLoaderService) in
        // sync — these methods only manage the runtime registration/registries.

        public async UniTask<bool> AddUserTexture(TextureResource resource, ResourceContext context, CancellationToken token = default)
        {
            var resourceId = await LoadResourceAsync(resource, context, token);
            if (resourceId == IdRules.NullResourceId) return false;

            var texture = _resourceManager.GetTexture(resourceId);
            _id2TypedId.Add(resourceId, resource.TextureResourceId);
            _textureId2Id.Add(resource.TextureResourceId, resourceId);
            Textures.Register(resource.TextureResourceId, texture, resource.TextureResourceUV.ToFloat4());
            return true;
        }
        public void RemoveUserTexture(int textureResourceId)
        {
            // Unregister unconditionally (registry state), unload only if it was actually loaded —
            // a resource that failed to load never made it into _textureId2Id (see LoadTexturesAsync),
            // so unconditionally unloading here would just log a spurious "resource not found" warning.
            if (_textureId2Id.Remove(textureResourceId, out var resourceId))
                RemoveUnloadImpl(resourceId);
            Textures.Unregister(textureResourceId);
        }

        public async UniTask<bool> AddUserFont(FontResource resource, ResourceContext context, CancellationToken token = default)
        {
            var resourceId = await LoadResourceAsync(resource, context, token);
            if (resourceId == IdRules.NullResourceId) return false;

            _id2TypedId.Add(resourceId, resource.FontResourceId);
            _fontId2Id.Add(resource.FontResourceId, resourceId);
            Fonts.Register(resource.FontResourceId, _resourceManager.GetFont(resourceId));
            return true;
        }
        public void RemoveUserFont(int fontResourceId)
        {
            if (_fontId2Id.Remove(fontResourceId, out var resourceId))
                RemoveUnloadImpl(resourceId);
            Fonts.Unregister(fontResourceId);
        }

        public async UniTask<bool> AddUserAudio(AudioResource resource, ResourceContext context, CancellationToken token = default)
        {
            var resourceId = await LoadResourceAsync(resource, context, token);
            if (resourceId == IdRules.NullResourceId) return false;

            _id2TypedId.Add(resourceId, resource.AudioResourceId);
            _audioId2Id.Add(resource.AudioResourceId, resourceId);
            Audios.Register(resource.AudioResourceId, _resourceManager.GetAudio(resourceId));
            return true;
        }
        public void RemoveUserAudio(int audioResourceId)
        {
            if (_audioId2Id.Remove(audioResourceId, out var resourceId))
                RemoveUnloadImpl(resourceId);
            Audios.Unregister(audioResourceId);
        }

        private void RemoveUnloadImpl(int resourceId)
        {
            _id2TypedId.Remove(resourceId);
            _resourceManager.Unload(resourceId);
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
                var textureResourceUV = textureResource.TextureResourceUV.ToFloat4();
                var texture = _resourceManager.GetTexture(resourceId);
                _id2TypedId.Add(resourceId, textureResource.TextureResourceId);
                _textureId2Id.Add(textureResource.TextureResourceId, resourceId);
                Textures.Register(textureResource.TextureResourceId, texture, textureResourceUV);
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
                _fontId2Id.Add(fontResource.FontResourceId, resourceId);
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
                _audioId2Id.Add(audioResource.AudioResourceId, resourceId);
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