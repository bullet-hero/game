using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Resources;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Interfaces.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared.Logging;
using BH.Services.Shared.Storage;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Add/remove/reimport a custom resource on the open level, keeping Level.Resources and RegistryManager
    /// in sync. Add loads BEFORE its operation is recorded (Docs/Editor/LEVEL_RESOURCES.md).
    /// </summary>
    public class LevelResourcesService
    {
        private readonly GameData _gameData;
        private readonly RegistryManager _registryManager;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly LevelPlayer _levelPlayer;
        private readonly UserLogger _userLogger;

        public LevelResourcesService(GameData gameData, RegistryManager registryManager,
            LevelEditor levelEditor, OperationPool operationPool, LevelPlayer levelPlayer,
            UserLogger userLogger)
        {
            _gameData = gameData;
            _registryManager = registryManager;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _levelPlayer = levelPlayer;
            _userLogger = userLogger;
        }

        public async UniTask<bool> AddTexture(ResourceUriType uriType, string uri, CancellationToken token = default)
        {
            uri = ResolveUri(uriType, uri);
            if (uri == null) return false;

            var resources = _gameData.Level.Resources;
            var textureResourceId = NextUserResourceId(resources.Textures.Keys);
            var resource = new TextureResource(textureResourceId, new List<ResourceKey> { new(uriType, uri) });

            if (!await _registryManager.AddUserTexture(resource, _gameData.ResourceContext, token))
                return false;

            var hash = await ComputeContentHash(uriType, uri, token);
            var operation = _operationPool.Get<OpLevelAddTextureResource>();
            operation.Init(resource, _registryManager, hash);
            _levelEditor.Execute(operation, _gameData);
            return true;
        }

        public void RemoveTexture(TextureResourceId textureResourceId)
        {
            var operation = _operationPool.Get<OpLevelRemoveTextureResource>();
            operation.Init(textureResourceId, _registryManager);
            _levelEditor.Execute(operation, _gameData);
        }

        public async UniTask<bool> ReimportTexture(TextureResourceId textureResourceId,
            CancellationToken token = default)
        {
            if (!_gameData.Level.Resources.Textures.TryGetValue(textureResourceId, out var resource)) return false;

            // The load runs FIRST and nothing is dropped until it succeeds
            // (RegistryManager.ReloadUserTexture). A refusal is reported: the operation already wrote the
            // model, so field and image disagree and no other surface says so.
            if (!await _registryManager.ReloadUserTexture(resource, _gameData.ResourceContext, token))
            {
                BHLogger.LogWarning<LevelResourcesService>(
                    $"Reimport of texture {textureResourceId} failed - it keeps the image it had");
                return false;
            }

            _gameData.LevelState.ShapeInstances.RemoveTexture(textureResourceId);

            // ReloadUserTexture re-registers under a fresh BatchMaterialID: re-sync it or BuildInstancesJob
            // reads a dead id.
            _gameData.LevelState.ShapeInstances.AddTexture(textureResourceId, _registryManager.Textures);
            // AddTexture restores the opacity entry, an input of every Auto verdict: objects resolved while
            // it was missing keep the wrong path until a reload.
            ShapeVerdictResync.ResyncAll(_gameData.Level.Game, ref _gameData.LevelState);
            return true;
        }

        // The kind is an input to LOADING: the image in memory was decoded under the previous one, so a
        // reimport applies it, after the operation (loading is async, an operation is not).
        public async UniTask<bool> SetTextureKind(TextureResourceId textureResourceId, TextureKind kind,
            CancellationToken token = default)
        {
            if (!_gameData.Level.Resources.Textures.TryGetValue(textureResourceId, out var resource)) return false;
            if (resource.Kind == kind) return true;

            var operation = _operationPool.Get<OpLevelTextureResourceKind>();
            operation.Init(textureResourceId, kind);
            _levelEditor.Execute(operation, _gameData);

            return await ReimportTexture(textureResourceId, token);
        }

        // The four siblings reimport for the same reason. Sampling and Wrap look skippable, but
        // TextureDecoder is their only writer: poking the live texture would make a second one that the next
        // reload silently reverts.

        /// <summary> Sets what the author claims about this image's transparency, and reloads it.
        /// </summary>
        public async UniTask<bool> SetTextureAlpha(TextureResourceId textureResourceId,
            TextureAlpha alpha, CancellationToken token = default)
        {
            if (!_gameData.Level.Resources.Textures.TryGetValue(textureResourceId, out var resource)) return false;
            if (resource.Alpha == alpha) return true;

            var operation = _operationPool.Get<OpLevelTextureResourceAlpha>();
            operation.Init(textureResourceId, alpha);
            _levelEditor.Execute(operation, _gameData);

            return await ReimportTexture(textureResourceId, token);
        }

        /// <summary> Sets whether this image is drawn crisp or blurred, and reloads it. </summary>
        public async UniTask<bool> SetTextureSampling(TextureResourceId textureResourceId,
            TextureSampling sampling, CancellationToken token = default)
        {
            if (!_gameData.Level.Resources.Textures.TryGetValue(textureResourceId, out var resource)) return false;
            if (resource.Sampling == sampling) return true;

            var operation = _operationPool.Get<OpLevelTextureResourceSampling>();
            operation.Init(textureResourceId, sampling);
            _levelEditor.Execute(operation, _gameData);

            return await ReimportTexture(textureResourceId, token);
        }

        /// <summary> Sets whether a device may compress this image, and reloads it. </summary>
        public async UniTask<bool> SetTextureCompression(TextureResourceId textureResourceId,
            TextureCompressionKind compression, CancellationToken token = default)
        {
            if (!_gameData.Level.Resources.Textures.TryGetValue(textureResourceId, out var resource)) return false;
            if (resource.Compression == compression) return true;

            var operation = _operationPool.Get<OpLevelTextureResourceCompression>();
            operation.Init(textureResourceId, compression);
            _levelEditor.Execute(operation, _gameData);

            return await ReimportTexture(textureResourceId, token);
        }

        // BOTH AXES are taken at once (one history entry); comparing both stops a re-emitting dropdown
        // costing a reload.

        /// <summary> Sets what this image does past its edges, per axis, and reloads it. </summary>
        public async UniTask<bool> SetTextureWrap(TextureResourceId textureResourceId,
            TextureWrapKind wrapU, TextureWrapKind wrapV, CancellationToken token = default)
        {
            if (!_gameData.Level.Resources.Textures.TryGetValue(textureResourceId, out var resource)) return false;
            if (resource.WrapU == wrapU && resource.WrapV == wrapV) return true;

            var operation = _operationPool.Get<OpLevelTextureResourceWrap>();
            operation.Init(textureResourceId, wrapU, wrapV);
            _levelEditor.Execute(operation, _gameData);

            return await ReimportTexture(textureResourceId, token);
        }

        // This one does NOT reimport: a UV rect is no input to loading, the registry is its only writer
        // (OpLevelTextureResourceUV). Synchronous, and a bool only for symmetry with the setters above.

        /// <summary> Sets the image's own tiling and offset - what every object using it samples
        /// while it has no UV keyframes of its own. </summary>
        public bool SetTextureUV(TextureResourceId textureResourceId, Vector4Value uv)
        {
            if (uv == null) return false;
            if (!_gameData.Level.Resources.Textures.TryGetValue(textureResourceId, out var resource)) return false;
            if (resource.TextureResourceUV.Equals(uv)) return true;

            var operation = _operationPool.Get<OpLevelTextureResourceUV>();
            operation.Init(textureResourceId, uv, _registryManager);
            _levelEditor.Execute(operation, _gameData);
            return true;
        }

        public async UniTask<bool> AddFont(ResourceUriType uriType, string uri, CancellationToken token = default)
        {
            uri = ResolveUri(uriType, uri);
            if (uri == null) return false;

            var resources = _gameData.Level.Resources;
            var fontResourceId = NextUserResourceId(resources.Fonts.Keys);
            var resource = new FontResource(fontResourceId, new List<ResourceKey> { new(uriType, uri) });

            if (!await _registryManager.AddUserFont(resource, _gameData.ResourceContext, token))
                return false;

            var hash = await ComputeContentHash(uriType, uri, token);
            var operation = _operationPool.Get<OpLevelAddFontResource>();
            operation.Init(resource, _registryManager, hash);
            _levelEditor.Execute(operation, _gameData);
            return true;
        }

        public void RemoveFont(FontResourceId fontResourceId)
        {
            var operation = _operationPool.Get<OpLevelRemoveFontResource>();
            operation.Init(fontResourceId, _registryManager);
            _levelEditor.Execute(operation, _gameData);
        }

        public async UniTask<bool> ReimportFont(FontResourceId fontResourceId, CancellationToken token = default)
        {
            if (!_gameData.Level.Resources.Fonts.TryGetValue(fontResourceId, out var resource)) return false;

            _registryManager.RemoveUserFont(fontResourceId);
            if (!await _registryManager.AddUserFont(resource, _gameData.ResourceContext, token)) return false;

            // Same FontResourceId now points at a freshly loaded UniTextFont instance - any text
            // instance still holding the old (destroyed) one needs to be pointed at the new one.
            _levelPlayer.RefreshFont(fontResourceId);
            return true;
        }

        // The refusal is said HERE: every surface adding audio (button, typed path, typed URL) comes through
        // this method, and the loader's own warning lands in a console the author never reads. A DirectUrl is
        // left to the loader's MIME check.
        public async UniTask<bool> AddAudio(ResourceUriType uriType, string uri, CancellationToken token = default)
        {
            if (!IsAudioFormatSupported(uriType, uri)) return false;

            uri = ResolveUri(uriType, uri);
            if (uri == null) return false;

            var resources = _gameData.Level.Resources;
            var audioResourceId = NextUserResourceId(resources.Audios.Keys);
            var resource = new AudioResource(audioResourceId, new List<ResourceKey> { new(uriType, uri) });

            if (!await _registryManager.AddUserAudio(resource, _gameData.ResourceContext, token))
                return false;

            var hash = await ComputeContentHash(uriType, uri, token);
            var operation = _operationPool.Get<OpLevelAddAudioResource>();
            operation.Init(resource, _registryManager, hash);
            _levelEditor.Execute(operation, _gameData);
            return true;
        }

        // Asked BEFORE ResolveUri, which COPIES a LevelPath source: refusing afterwards would leave the
        // rejected file there. A document uri has no extension a path API reads, so the display name answers
        // on Android.
        private bool IsAudioFormatSupported(ResourceUriType uriType, string uri)
        {
            if (uriType == ResourceUriType.DirectUrl) return true;
            if (string.IsNullOrWhiteSpace(uri)) return true;

            var sourceName = PickedLocation.IsPath(uri) ? uri : PickedLocationStores.DisplayName(uri);
            var extension = Path.GetExtension(sourceName);
            if (ResourceUtils.IsSupportedAudioExtension(extension)) return true;

            _userLogger.ErrorKey("editor_resources_audio-unsupported", extension);
            return false;
        }

        public void RemoveAudio(AudioResourceId audioResourceId)
        {
            var operation = _operationPool.Get<OpLevelRemoveAudioResource>();
            operation.Init(audioResourceId, _registryManager);
            _levelEditor.Execute(operation, _gameData);
        }

        public async UniTask<bool> ReimportAudio(AudioResourceId audioResourceId, CancellationToken token = default)
        {
            if (!_gameData.Level.Resources.Audios.TryGetValue(audioResourceId, out var resource)) return false;

            _registryManager.RemoveUserAudio(audioResourceId);
            if (!await _registryManager.AddUserAudio(resource, _gameData.ResourceContext, token)) return false;

            // Same AudioResourceId now points at a freshly loaded AudioClip instance - any track
            // still holding the old (destroyed) one needs to be pointed at the new one.
            _levelPlayer.RefreshAudioClip(audioResourceId);
            return true;
        }

        // User resource ids are negative (TypedResourceId.MaxUserDefinedValue = -1): take the next free one
        // below the used.
        private static TId NextUserResourceId<TId>(IEnumerable<TId> existingIds) where TId : struct, IPrimitiveInt
        {
            var min = TypedResourceId.MaxUserDefinedValue + 1; // one above -1, i.e. 0
            foreach (var id in existingIds)
                if (id.Value < min)
                    min = id.Value;
            return (TId)Activator.CreateInstance(typeof(TId), min - 1);
        }

        // Import is the only moment the bytes are in hand, so the only place a content hash can be taken (it
        // answers a takedown: digest -> every level carrying that work). Local files only, off the main
        // thread. Why: LEVEL_RESOURCES.md

        /// <summary> Digest of the file behind a just-imported resource, or null when there is no
        /// local file to read. </summary>
        private async UniTask<string> ComputeContentHash(ResourceUriType uriType, string uri,
            CancellationToken token)
        {
            var path = ResolveLocalPath(uriType, uri);
            if (path == null) return null;

            try
            {
                return await UniTask.RunOnThreadPool(() =>
                {
                    using var stream = File.OpenRead(path);
                    return ContentHashUtils.Sha256(stream);
                }, cancellationToken: token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                // A resource that loaded but cannot be re-read (locked, removed between the two
                // steps) still imports - it just arrives without a digest, same as a remote one.
                BHLogger.LogWarning($"Failed to hash imported resource at '{path}': {exception.Message}");
                return null;
            }
        }

        private string ResolveLocalPath(ResourceUriType uriType, string uri)
        {
            switch (uriType)
            {
                case ResourceUriType.AbsolutePath:
                    return File.Exists(uri) ? uri : null;

                case ResourceUriType.LevelPath:
                    var levelDirectory = _gameData.ResourceContext.LevelBase;
                    if (string.IsNullOrEmpty(levelDirectory)) return null;
                    var path = Path.Combine(levelDirectory, uri);
                    return File.Exists(path) ? path : null;

                default:
                    return null;
            }
        }

        // LevelPath is relative to the level folder: inside it, the uri is relative; otherwise the file is
        // copied in under a fresh name. AbsolutePath/DirectUrl pass through. Only the SOURCE may be a
        // content:// uri (PickedLocationStores).
        private string ResolveUri(ResourceUriType uriType, string uri)
        {
            if (uriType != ResourceUriType.LevelPath) return uri;

            // A plain path, not CombineUri: this service only runs on an open EDITABLE level, which has a
            // real folder.
            var levelDirectory = Path.GetFullPath(_gameData.ResourceContext.LevelBase);
            var isPath = PickedLocation.IsPath(uri);

            string fileName;
            if (isPath)
            {
                var sourcePath = Path.GetFullPath(uri);
                if (sourcePath.StartsWith(levelDirectory, StringComparison.OrdinalIgnoreCase))
                    return Path.GetRelativePath(levelDirectory, sourcePath);

                if (!File.Exists(sourcePath)) return null;
                fileName = Path.GetFileName(sourcePath);
            }
            else
            {
                // A document uri carries no file name a path API can read, so the display name is
                // asked of whoever owns the location. Without one there is nothing to call the copy.
                fileName = PickedLocationStores.DisplayName(uri);
                if (string.IsNullOrEmpty(fileName)) return null;
            }

            Directory.CreateDirectory(levelDirectory);
            var destPath = Path.Combine(levelDirectory, fileName);
            if (File.Exists(destPath))
            {
                var name = Path.GetFileNameWithoutExtension(fileName);
                var extension = Path.GetExtension(fileName);
                var i = 1;
                do
                {
                    destPath = Path.Combine(levelDirectory, $"{name}_{i}{extension}");
                    i++;
                } while (File.Exists(destPath));
            }

            if (!PickedLocationStores.CopyToFile(uri, destPath)) return null;

            return Path.GetFileName(destPath);
        }
    }
}