using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.Core.Models.Scriptables;
using BH.Core.Services.Registries;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Data;
using BH.SDK.Models.Interfaces.Primitives;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Rules;
using BH.Shared.Logging;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    public class RegistryManager : IDisposable
    {
        private readonly ResourceManager _resourceManager;
        private readonly GameResources _gameResources;
        private readonly ResourceSettings _resourceSettings;

        public readonly TextureRegistry Textures;
        public readonly ShapeMeshRegistry ShapeMeshes;
        public readonly FontRegistry Fonts;
        public readonly AudioRegistry Audios;

        // dictionaries for user defined resources, game defined is preloaded and uses predefined ids
        private readonly Dictionary<ResourceId, TypedResourceId> _id2TypedId; // resourceId 2 typedResourceId
        private readonly Dictionary<TextureResourceId, ResourceId> _textureId2Id; // textureResourceId 2 resourceId
        private readonly Dictionary<FontResourceId, ResourceId> _fontId2Id; // fontResourceId 2 resourceId
        private readonly Dictionary<AudioResourceId, ResourceId> _audioId2Id; // audioResourceId 2 resourceId

        // How many resources load at once is the PLAYER's (UserSettings.General
        // .ResourceParallelLoadCount) - a fast machine on a fast connection wants more of them in
        // flight, a phone does not. It used to come off ResourceSettings, a project asset, while the
        // settings screen wrote the player's copy and nothing read it at all
        // (docs/issues/EDITOR_SETTINGS_HISTORY.md).
        //
        // A SemaphoreSlim cannot be resized, so the live value is honoured by REPLACING it - and only
        // at the one moment when that is provably safe: nothing holding a permit (_inFlight) and
        // nothing waiting for one (CurrentCount back at capacity). Anything in flight keeps the
        // instance it acquired from, since the acquire and its release both go through one local.
        // The replaced semaphore is dropped rather than disposed: nothing here ever touches
        // AvailableWaitHandle, which is the only thing SemaphoreSlim.Dispose actually frees, and
        // disposing one a waiter is still parked on is how this turns into an exception nobody can
        // reproduce.

        private readonly GeneralSettings _generalSettings;
        private readonly ILoadingProgress _progress;
        private SemaphoreSlim _loadSemaphore;
        private int _loadSemaphoreCapacity;
        private int _inFlight;

        public RegistryManager(ResourceManager resourceManager,
            GameResources gameResources, ResourceSettings resourceSettings,
            GeneralSettings generalSettings, ILoadingProgress progress)
        {
            _resourceManager = resourceManager;
            _gameResources = gameResources;
            _resourceSettings = resourceSettings;
            _generalSettings = generalSettings;
            _progress = progress;

            // A missing opaque material is survivable, so it degrades to the transparent one and
            // says so once, rather than throwing at composition time and taking the whole app with
            // it over an asset reference that is trivial to fill in.
            var opaqueTemplate = gameResources.ShapeMaterialOpaque;
            if (opaqueTemplate == null)
            {
                opaqueTemplate = gameResources.ShapeMaterialTransparent;
                BHLogger.LogWarning($"{nameof(GameResources)}.{nameof(GameResources.ShapeMaterialOpaque)} " +
                                    "is not assigned - every shape falls back to the transparent path.");
            }

            Textures = new TextureRegistry(opaqueTemplate, gameResources.ShapeMaterialTransparent,
                resourceSettings.InitialDefinedTextures);
            ShapeMeshes = new ShapeMeshRegistry(resourceSettings.InitialDefinedTextures);
            Fonts = new FontRegistry(resourceSettings.InitialDefinedFonts);
            Audios = new AudioRegistry(resourceSettings.InitialDefinedAudios);
            _id2TypedId = new Dictionary<ResourceId, TypedResourceId>(resourceSettings.DefaultUserResourcesCapacity);
            _textureId2Id =
                new Dictionary<TextureResourceId, ResourceId>(resourceSettings.DefaultUserResourcesCapacity);
            _fontId2Id = new Dictionary<FontResourceId, ResourceId>(resourceSettings.DefaultUserResourcesCapacity);
            _audioId2Id = new Dictionary<AudioResourceId, ResourceId>(resourceSettings.DefaultUserResourcesCapacity);

            _loadSemaphoreCapacity = ResolveParallelLoadCount();
            _loadSemaphore = new SemaphoreSlim(_loadSemaphoreCapacity, _loadSemaphoreCapacity);
        }

        private int ResolveParallelLoadCount() => Math.Max(1, _generalSettings.ResourceParallelLoadCount);

        /// <summary> The gate to acquire from, rebuilt first if the player moved the count and no
        /// load is holding or awaiting a permit. </summary>
        private SemaphoreSlim ResolveLoadSemaphore()
        {
            var desired = ResolveParallelLoadCount();
            if (desired == _loadSemaphoreCapacity) return _loadSemaphore;
            if (_inFlight != 0 || _loadSemaphore.CurrentCount != _loadSemaphoreCapacity) return _loadSemaphore;

            _loadSemaphoreCapacity = desired;
            _loadSemaphore = new SemaphoreSlim(desired, desired);
            return _loadSemaphore;
        }

        public TypedResourceId GetTypedResourceId(ResourceId resourceId) => _id2TypedId[resourceId];

        public ResourceId GetResourceId_Texture(TextureResourceId textureResourceId) =>
            _textureId2Id[textureResourceId];

        public ResourceId GetResourceId_Font(FontResourceId fontResourceId) => _fontId2Id[fontResourceId];
        public ResourceId GetResourceId_Audio(AudioResourceId audioResourceId) => _audioId2Id[audioResourceId];

        // A resource declared by the level model is not necessarily a resource that loaded: the
        // three Load*Async passes below skip whatever failed and keep the level open, so an id read
        // out of LevelResources may have no entry in these maps at all. Anything walking the level's
        // own resource dictionaries takes these instead of the three indexers above.

        public bool TryGetResourceId_Texture(TextureResourceId textureResourceId, out ResourceId resourceId)
            => _textureId2Id.TryGetValue(textureResourceId, out resourceId);

        public bool TryGetResourceId_Font(FontResourceId fontResourceId, out ResourceId resourceId)
            => _fontId2Id.TryGetValue(fontResourceId, out resourceId);

        public bool TryGetResourceId_Audio(AudioResourceId audioResourceId, out ResourceId resourceId)
            => _audioId2Id.TryGetValue(audioResourceId, out resourceId);

        // Game defined resources loads with default Unity loader, there's no need Addressables
        // Why? Because LevelPlayer exists and play all game time, for player required this game resources,
        // therefore best way to load them - with default Unity method

        public void RegisterGameDefined()
        {
            // The game ships no texture of its own any more - the 80 atlas cells this used to
            // register were the built-in shapes, and those are geometry now (ShapeMeshes below). So
            // "no texture" is the only entry the game contributes, and every other texture in the
            // registry comes from a level.
            //
            // The "no texture" material pair: every editor overlay and most of the avatar draw a
            // bare tinted shape, and without an entry here they would resolve no material at all.
            Textures.RegisterNull();
            ShapeMeshes.RegisterGameDefined(_gameResources.ShapePresets);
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
            ShapeMeshes.Clear();
            Textures.Unregister(TextureResourceId.Null);
            foreach (var fontResource in _gameResources.FontPresets)
            {
                Fonts.Unregister(fontResource.FontResourceId);
            }

            foreach (var audioResource in _gameResources.AudioPresets)
            {
                Audios.Unregister(audioResource.AudioResourceId);
            }
        }

        public async UniTask LoadUserDefined(LevelResources resources, ResourceContext context,
            CancellationToken token = new())
        {
            // Shapes are pure authored data - no file, no URI, nothing to await - so they register
            // synchronously alongside the three async families rather than joining the WhenAll.
            foreach (var shape in resources.CompositeShapes.Values)
                ShapeMeshes.RegisterUserDefined(shape);

            // A FRACTION THAT IS HONEST BECAUSE THE DENOMINATOR IS KNOWN. Resources is the one
            // stage besides the bake whose total is in hand before it starts - a level names every
            // image, font and track it needs - so it can offer a number instead of a spinner. The
            // three families are counted TOGETHER: they load in parallel and the player is waiting
            // for all of them, so three separate bars would each finish early and mean nothing.
            //
            // Counted per RESOURCE rather than per byte. A 9 MB song and a 4 KB icon are one step
            // each and the bar moves unevenly, which is the trade every loader of mixed content
            // makes; weighting by size would need every length known before the first read.
            //
            // Reported only when there IS something to load - a level with no resources of its own
            // must leave the screen exactly as it was rather than flashing 0% and vanishing.
            var total = resources.Textures.Count + resources.Fonts.Count + resources.Audios.Count;
            var done = 0;

            Action step = null;
            if (total > 0 && _progress != null)
            {
                // Continuations here resume on the player loop, so this needs no interlock.
                step = () =>
                {
                    done++;
                    _progress.ReportProgress((float)done / total);
                };
            }

            var textureTask = LoadTexturesAsync(resources.Textures, context, step, token);
            var fontTask = LoadFontsAsync(resources.Fonts, context, step, token);
            var audioTask = LoadAudiosAsync(resources.Audios, context, step, token);
            await UniTask.WhenAll(textureTask, fontTask, audioTask);
        }

        public void UnloadUserDefined(LevelResources resources)
        {
            foreach (var textureResource in resources.Textures.Values)
                RemoveUserTexture(textureResource.TextureResourceId);
            foreach (var fontResource in resources.Fonts.Values)
                RemoveUserFont(fontResource.FontResourceId);
            foreach (var audioResource in resources.Audios.Values)
                RemoveUserAudio(audioResource.AudioResourceId);
            foreach (var shape in resources.CompositeShapes.Values)
                ShapeMeshes.UnregisterUserDefined(shape.ShapeId);
        }

        // Incremental add/remove of a SINGLE user resource, for editing an already-open level
        // (LoadUserDefined/UnloadUserDefined above only support loading/unloading everything at
        // once, on level open/close). Callers are responsible for keeping the level model's
        // LevelResources lists (the persisted source of truth, saved via LevelLoaderService) in
        // sync - these methods only manage the runtime registration/registries.

        public async UniTask<bool> AddUserTexture(TextureResource resource, ResourceContext context,
            CancellationToken token = default)
        {
            var resourceId = await LoadResourceAsync(resource, context, token);
            if (resourceId == ResourceId.Null) return false;

            var texture = _resourceManager.GetTexture(resourceId);
            Track(resourceId, resource.TextureResourceId, _textureId2Id);
            Textures.Register(resource.TextureResourceId, texture, resource.TextureResourceUV.ToFloat4());
            return true;
        }

        // RELOADING IS NOT REMOVE-THEN-ADD, and the difference is what a FAILED load leaves behind.
        // Removing first drops the registration, and a load that then fails - a file deleted or
        // renamed under the editor, a decode that returns nothing, a level whose base location is
        // not resolved - leaves the id registered nowhere at all. Nothing throws and nothing is
        // logged from the render path: BuildInstancesJob.GetMaterialId simply falls back to the Null
        // texture's material, so every object carrying that image draws untextured - WHITE - and
        // stays that way, because each further attempt repeats the same failed load. The old texture
        // is already destroyed by then, so there is nothing left to fall back to.
        //
        // So the new file is decoded FIRST and the old registration is dropped only once the
        // replacement is in hand. The cost is both images being in memory for the length of one
        // swap, which is a bounded moment against a level that silently loses an image.

        /// <summary> Reloads one already-registered user image in place, keeping the old one
        /// registered if the new one cannot be loaded. False means nothing changed. </summary>
        public async UniTask<bool> ReloadUserTexture(TextureResource resource, ResourceContext context,
            CancellationToken token = default)
        {
            var resourceId = await LoadResourceAsync(resource, context, token);
            if (resourceId == ResourceId.Null) return false;

            RemoveUserTexture(resource.TextureResourceId);

            var texture = _resourceManager.GetTexture(resourceId);
            Track(resourceId, resource.TextureResourceId, _textureId2Id);
            Textures.Register(resource.TextureResourceId, texture, resource.TextureResourceUV.ToFloat4());
            return true;
        }

        public void RemoveUserTexture(TextureResourceId textureResourceId)
        {
            // Unregister unconditionally (registry state), unload only if it was actually loaded -
            // a resource that failed to load never made it into _textureId2Id (see LoadTexturesAsync),
            // so unconditionally unloading here would just log a spurious "resource not found" warning.
            if (_textureId2Id.Remove(textureResourceId, out var resourceId))
                RemoveUnloadImpl(resourceId);
            Textures.Unregister(textureResourceId);
        }

        // A shape has no file behind it, so unlike the three families above these are not async and
        // have nothing to unload - only a mesh to build, rebuild or destroy.

        public void AddUserShape(CompositeShape shape) => ShapeMeshes.RegisterUserDefined(shape);
        public void UpdateUserShape(CompositeShape shape) => ShapeMeshes.UpdateUserDefined(shape);
        public void RemoveUserShape(ShapeId shapeId) => ShapeMeshes.UnregisterUserDefined(shapeId);

        public async UniTask<bool> AddUserFont(FontResource resource, ResourceContext context,
            CancellationToken token = default)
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

        public async UniTask<bool> AddUserAudio(AudioResource resource, ResourceContext context,
            CancellationToken token = default)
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

        private async UniTask LoadTexturesAsync(Dictionary<TextureResourceId, TextureResource> textureResources,
            ResourceContext context, Action onLoaded, CancellationToken token = new())
        {
            var tasks = textureResources.Values.Select(async resource =>
            {
                var resourceId = await LoadResourceAsync(resource, context, token);
                onLoaded?.Invoke();
                return (resource, resourceId);
            });
            var results = await UniTask.WhenAll(tasks);

            foreach (var (textureResource, resourceId) in results)
            {
                if (resourceId == ResourceId.Null) continue;

                var textureResourceUV = textureResource.TextureResourceUV.ToFloat4();
                var texture = _resourceManager.GetTexture(resourceId);

                Track(resourceId, textureResource.TextureResourceId, _textureId2Id);
                Textures.Register(textureResource.TextureResourceId, texture, textureResourceUV);
            }
        }

        private async UniTask LoadFontsAsync(Dictionary<FontResourceId, FontResource> fontResources,
            ResourceContext context, Action onLoaded, CancellationToken token = new())
        {
            var tasks = fontResources.Values.Select(async resource =>
            {
                var resourceId = await LoadResourceAsync(resource, context, token);
                onLoaded?.Invoke();
                return (resource, resourceId);
            });
            var results = await UniTask.WhenAll(tasks);

            foreach (var (fontResource, resourceId) in results)
            {
                if (resourceId == ResourceId.Null) continue;

                Track(resourceId, fontResource.FontResourceId, _fontId2Id);
                Fonts.Register(fontResource.FontResourceId, _resourceManager.GetFont(resourceId));
            }
        }

        private async UniTask LoadAudiosAsync(Dictionary<AudioResourceId, AudioResource> audioResources,
            ResourceContext context, Action onLoaded, CancellationToken token = new())
        {
            var tasks = audioResources.Values.Select(async resource =>
            {
                var resourceId = await LoadResourceAsync(resource, context, token);
                onLoaded?.Invoke();
                return (resource, resourceId);
            });
            var results = await UniTask.WhenAll(tasks);

            foreach (var (audioResource, resourceId) in results)
            {
                if (resourceId == ResourceId.Null) continue;

                Track(resourceId, audioResource.AudioResourceId, _audioId2Id);
                Audios.Register(audioResource.AudioResourceId, _resourceManager.GetAudio(resourceId));
            }
        }

        private async UniTask<ResourceId> LoadResourceAsync(Resource resource, ResourceContext context,
            CancellationToken token = new())
        {
            // The author's half of how an image is loaded travels with the RESOURCE, so it is
            // spliced into the level-wide context here - the one point where both halves are in
            // hand at once. Everything else in the context is the same for every resource in the
            // level, which is why it is not carried per resource everywhere else.
            var loadContext = resource is TextureResource textureResource
                ? context.WithTexture(TextureAuthoring.Of(textureResource))
                : context;

            var tasks = resource.Sources.Select(async key =>
            {
                var semaphore = ResolveLoadSemaphore();
                await semaphore.WaitAsync().AsUniTask();
                _inFlight++;
                try
                {
                    return await _resourceManager.Load(key.Uri, key.UriType, resource.Type, loadContext, token);
                }
                catch (Exception e)
                {
                    // LogError, not LogException - this is caught and handled (falls back to
                    // ResourceId.Null below), not a crash; LogType.Exception is reserved for
                    // ErrorReportService's crash screen (Services.Root.Services) to react to.
                    BHLogger.LogError<RegistryManager>($"Failed to load resource '{key.Uri}': {e}");
                    return ResourceId.Null;
                }
                finally
                {
                    _inFlight--;
                    semaphore.Release();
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