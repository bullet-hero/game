using System;
using System.Collections.Generic;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.Core.Models.Scriptables;
using BH.Core.Services.Registries;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Primitives;
using BH.SDK.Models.Primitives.Resources;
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
        private readonly Dictionary<ResourceId, TypedResourceId> _id2TypedId; // resourceId 2 typedResourceId
        private readonly Dictionary<TextureResourceId, ResourceId> _textureId2Id; // textureResourceId 2 resourceId
        private readonly Dictionary<FontResourceId, ResourceId> _fontId2Id; // fontResourceId 2 resourceId
        private readonly Dictionary<AudioResourceId, ResourceId> _audioId2Id; // audioResourceId 2 resourceId
        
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
            _id2TypedId = new Dictionary<ResourceId, TypedResourceId>(resourceSettings.DefaultUserResourcesCapacity);
            _textureId2Id = new Dictionary<TextureResourceId, ResourceId>(resourceSettings.DefaultUserResourcesCapacity);
            _fontId2Id = new Dictionary<FontResourceId, ResourceId>(resourceSettings.DefaultUserResourcesCapacity);
            _audioId2Id = new Dictionary<AudioResourceId, ResourceId>(resourceSettings.DefaultUserResourcesCapacity);
            
            _loadSemaphore = new SemaphoreSlim(resourceSettings.ResourceLoadingLimitCount, resourceSettings.ResourceLoadingLimitCount);
        }

        public TypedResourceId GetTypedResourceId(ResourceId resourceId) => _id2TypedId[resourceId];
        public ResourceId GetResourceId_Texture(TextureResourceId textureResourceId) => _textureId2Id[textureResourceId];
        public ResourceId GetResourceId_Font(FontResourceId fontResourceId) => _fontId2Id[fontResourceId];
        public ResourceId GetResourceId_Audio(AudioResourceId audioResourceId) => _audioId2Id[audioResourceId];

        // Game defined resources loads with default Unity loader, there's no need Addressables
        // Why? Because LevelPlayer exists and play all game time, for player required this game resources,
        // therefore best way to load them - with default Unity method
        
        public void RegisterGameDefined()
        {
            for (var textureResourceIndex = 0; textureResourceIndex < _gameResources.TexturePresetsCount; textureResourceIndex++)
            {
                var uv = _gameResources.CalculateAtlasUV(textureResourceIndex);
                var textureResourceId = GameResources.GetTextureResourceId(textureResourceIndex);
                Textures.Register(textureResourceId, _gameResources.TexturePresetsAtlas, uv);
            }
            foreach (var fontResource in _gameResources.FontPresets)
            {
                Fonts.Register(fontResource.FontResourceId, fontResource.Font);
            }
            foreach (var audioResource in _gameResources.AudioPresets)
            {
                Audios.Register(audioResource.AudioResourceId, audioResource.Clip);
            }
        }
        public void UnregisterGameDefined()
        {
            for (var textureResourceIndex = 0; textureResourceIndex < _gameResources.TexturePresetsCount; textureResourceIndex++)
            {
                var textureResourceId = GameResources.GetTextureResourceId(textureResourceIndex);
                Textures.Unregister(textureResourceId);
            }
            foreach (var fontResource in _gameResources.FontPresets)
            {
                Fonts.Unregister(fontResource.FontResourceId);
            }
            foreach (var audioResource in _gameResources.AudioPresets)
            {
                Audios.Unregister(audioResource.AudioResourceId);
            }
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
            if (resourceId == ResourceId.Null) return false;

            var texture = _resourceManager.GetTexture(resourceId);
            Track(resourceId, resource.TextureResourceId, _textureId2Id);
            Textures.Register(resource.TextureResourceId, texture, resource.TextureResourceUV.ToFloat4());
            return true;
        }
        public void RemoveUserTexture(TextureResourceId textureResourceId)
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
            if (resourceId == ResourceId.Null) return false;

            Track(resourceId, resource.FontResourceId, _fontId2Id);
            Fonts.Register(resource.FontResourceId, _resourceManager.GetFont(resourceId));
            return true;
        }
        public void RemoveUserFont(FontResourceId fontResourceId)
        {
            if (_fontId2Id.Remove(fontResourceId, out var resourceId))
                RemoveUnloadImpl(resourceId);
            Fonts.Unregister(fontResourceId);
        }

        public async UniTask<bool> AddUserAudio(AudioResource resource, ResourceContext context, CancellationToken token = default)
        {
            var resourceId = await LoadResourceAsync(resource, context, token);
            if (resourceId == ResourceId.Null) return false;

            Track(resourceId, resource.AudioResourceId, _audioId2Id);
            Audios.Register(resource.AudioResourceId, _resourceManager.GetAudio(resourceId));
            return true;
        }
        public void RemoveUserAudio(AudioResourceId audioResourceId)
        {
            if (_audioId2Id.Remove(audioResourceId, out var resourceId))
                RemoveUnloadImpl(resourceId);
            Audios.Unregister(audioResourceId);
        }

        private void RemoveUnloadImpl(ResourceId resourceId)
        {
            _id2TypedId.Remove(resourceId);
            _resourceManager.Unload(resourceId);
        }

        // Records a freshly loaded user resource under both lookup directions: the generic
        // resourceId -> TypedResourceId map (shared by all resource kinds) and the kind-specific
        // concreteId -> resourceId map the caller owns (_textureId2Id/_fontId2Id/_audioId2Id).
        private void Track<TId>(ResourceId resourceId, TId concreteId, Dictionary<TId, ResourceId> map)
            where TId : struct, IPrimitiveInt
        {
            _id2TypedId.Add(resourceId, new TypedResourceId(concreteId.Value));
            map.Add(concreteId, resourceId);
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
                if (resourceId == ResourceId.Null) continue;

                var textureResource = textureResources[i];
                var textureResourceUV = textureResource.TextureResourceUV.ToFloat4();
                var texture = _resourceManager.GetTexture(resourceId);

                Track(resourceId, textureResource.TextureResourceId, _textureId2Id);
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
                if (resourceId == ResourceId.Null) continue;

                var fontResource = fontResources[i];

                Track(resourceId, fontResource.FontResourceId, _fontId2Id);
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
                if (resourceId == ResourceId.Null) continue;

                var audioResource = audioResources[i];

                Track(resourceId, audioResource.AudioResourceId, _audioId2Id);
                Audios.Register(audioResource.AudioResourceId, _resourceManager.GetAudio(resourceId));
            }
        }
        
        private async UniTask<ResourceId> LoadResourceAsync(Resource resource, ResourceContext context, CancellationToken token = new())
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
                    return ResourceId.Null;
                }
                finally
                {
                    _loadSemaphore.Release();
                }
            });
            await foreach (var result in UniTask.WhenEach(tasks))
            {
                if (result.IsFaulted) continue;
                if (result.Result != ResourceId.Null)
                    return result.Result; // resourceId
            }
            return ResourceId.Null;
        }

        public void Dispose()
        {
            Clear();
            _loadSemaphore.Dispose();
        }
    }
}