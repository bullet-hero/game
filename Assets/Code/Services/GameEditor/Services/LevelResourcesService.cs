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
    /// Add/remove/reimport a single custom (user) resource on the currently open level.
    /// RegistryManager only supports bulk load-everything/unload-everything (see
    /// PlayerService.InitLevel/DisposeLevel) - this fills the gap for editing an already-open
    /// level, keeping GameData.Level.Resources (the persisted model, saved via
    /// EditorService.Save) and RegistryManager's in-memory registries in sync, and routes the
    /// persisted-data half of Add/Remove through the undo/redo operation buffer.
    ///
    /// Add validates by actually loading the resource (RegistryManager.AddUserX) BEFORE creating
    /// the operation - if loading fails, nothing is recorded. Since operations must run
    /// synchronously but loading is inherently async, the async half only happens outside the
    /// operation: Undo of an Add / Redo of a Remove synchronously unload (safe, no I/O), but Redo
    /// of an Add after an Undo / Undo of a Remove do NOT reload into memory - use Reimport to
    /// recover from that specific sequence (see the operations themselves for details).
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

            // The load runs FIRST and this drops nothing until it has succeeded - see
            // RegistryManager.ReloadUserTexture for what a remove-then-add left behind when the
            // second half failed. A refusal is reported rather than dropped: the operation that
            // asked for it has already written the model, so the field and the image on screen
            // disagree until the next attempt, and no other surface says so.
            if (!await _registryManager.ReloadUserTexture(resource, _gameData.ResourceContext, token))
            {
                BHLogger.LogWarning<LevelResourcesService>(
                    $"Reimport of texture {textureResourceId} failed - it keeps the image it had");
                return false;
            }

            _gameData.LevelState.ShapeInstances.RemoveTexture(textureResourceId);

            // ReloadUserTexture re-registers the resource under a fresh BatchMaterialID (same
            // TextureResourceId, different underlying Material) - without re-syncing
            // ResourceId2MaterialId/ResourceId2DefaultUV here, BuildInstancesJob would keep reading
            // the now-unregistered material id every frame (see TextureRegistry.Register and
            // ShapeInstancesGroup's own doc comment).
            _gameData.LevelState.ShapeInstances.AddTexture(textureResourceId, _registryManager.Textures);
            // AddTexture restores this texture's opacity entry, which is an input of every Auto
            // verdict resolved against it. The objects themselves were last resolved while the entry
            // was missing (or against the previous image), so without this they keep whatever path
            // they were left on until the level is reloaded.
            ShapeVerdictResync.ResyncAll(_gameData.Level.Game, ref _gameData.LevelState);
            return true;
        }

        // The kind is an input to LOADING, so writing it changes nothing on its own - the image
        // already in memory was decoded under the previous one. Reimporting is what applies it, and
        // it runs after the operation rather than inside it for the reason every resource operation
        // here gives: loading is async, an operation is not.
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

        // The four siblings of SetTextureKind, and the reimport is what applies any of them for the
        // same reason: every authored image field is an input to LOADING.
        //
        // Alpha and Compression genuinely cannot skip it - both decide the FORMAT the pixels are
        // uploaded in. Sampling and Wrap are the two that look like they could, being one property
        // write each on a texture that is already in memory, and they deliberately do not:
        // TextureDecoder is the only place in this project that writes either, so poking the
        // registry's live texture here would make a second writer and the next reload would silently
        // revert whatever it did.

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

        // BOTH AXES ARE TAKEN AT ONCE and a caller changing one passes the other's current value -
        // the operation's own header says why one entry in history is the right shape. It is also
        // what makes "did anything actually change" answerable here, which is what keeps a dropdown
        // re-emitting its own value from costing a reload.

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

        // AND THIS ONE DOES NOT REIMPORT, which is the exception the block above sets up rather than
        // an oversight. A UV rect is not an input to loading: it is the default mapping the texture
        // registry hands out to an object whose own UVs track is empty, so the registry is its only
        // writer and the operation moves it directly (see OpLevelTextureResourceUV). Re-reading the
        // image off disk to change four floats would cost a file read per edit and gain nothing.
        //
        // Synchronous for the same reason - there is nothing to await - and it stays a bool for the
        // sake of the callers that treat every setter here alike.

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

        // THE REFUSAL IS SAID OUT LOUD, AND IT IS SAID HERE. Three audio formats are supported
        // (Core's ResourceUtils holds the list and the reasoning); a fourth one used to be refused
        // by the loader with a BHLogger warning into the game console, i.e. somewhere the author
        // adding the file would never look. Every surface that adds an audio resource comes through
        // this method - the tab's Add button, a typed path, a typed URL - so this is the one place
        // that can answer before anything is loaded.
        //
        // A DirectUrl is left alone: a url need not end in a file name at all, so the loader's own
        // MIME check is what answers there - closed to the same three formats.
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

        // Asked BEFORE ResolveUri, which is what COPIES a LevelPath source into the level folder:
        // refusing afterwards would leave the rejected file sitting there. A document uri carries no
        // extension a path API can read, so the display name is what answers on Android - the same
        // name ResolveUri would have called the copy.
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

        // User resource ids must be negative (TypedResourceId.MaxUserDefinedValue = -1 is the
        // least-negative legal value) - allocate the next free one below whatever's already used.
        // Generic over the concrete id type so callers never have to wrap/unwrap through
        // TypedResourceId just to compute the next free id.
        private static TId NextUserResourceId<TId>(IEnumerable<TId> existingIds) where TId : struct, IPrimitiveInt
        {
            var min = TypedResourceId.MaxUserDefinedValue + 1; // one above -1, i.e. 0
            foreach (var id in existingIds)
                if (id.Value < min)
                    min = id.Value;
            return (TId)Activator.CreateInstance(typeof(TId), min - 1);
        }

        // Import is the one moment the bytes are guaranteed to be in hand, so it is the only place a
        // content hash can be taken at all: the file can later move, be re-encoded, or sit behind a
        // URL that stopped answering, and none of those can be hashed after the fact. What the hash
        // buys is answering a takedown - given a digest, find every level carrying that same work,
        // which by title alone is guesswork.
        //
        // Only local files are hashed. A DirectUrl resource has no bytes on this machine to read,
        // and downloading it a second time purely to digest it would double the import's traffic for
        // a value the record can gain later; a StreamingAssets resource is the game's own content,
        // which needs no UGC paperwork. Both simply produce no hash, and a record without one is
        // refused only by a profile that requires hashes.
        //
        // Hashing runs off the main thread: it reads a whole audio file, and a multi-megabyte track
        // read synchronously is a visible hitch right after the file picker closes.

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

        // LevelPath is resolved relative to the level's own folder: if the given path already
        // sits inside it, the uri is just the relative path; otherwise the file is copied in
        // (always under a fresh, non-colliding name - no same-content detection, this is meant
        // to be basic) and the uri becomes the copied file's relative path. AbsolutePath/DirectUrl
        // pass through untouched - nothing is ever copied for those.
        //
        // WHAT ARRIVES MAY NOT BE A PATH AT ALL. On Android the Browse button fills the field with a
        // `content://` document uri, so the copy goes through `PickedLocationStores` rather than
        // `File.Copy`. Only the SOURCE can be one: the DESTINATION is the level's own folder under
        // `persistentDataPath`, which is an ordinary path on every platform - which is also why the
        // "already inside the level folder" shortcut is asked of a path and skipped for a uri.
        private string ResolveUri(ResourceUriType uriType, string uri)
        {
            if (uriType != ResourceUriType.LevelPath) return uri;

            // ResourceContext carries the level's resolved base now, so this no longer rebuilds
            // persistentData/levels/<folder name> for itself. It stays a plain path rather than
            // going through CombineUri because this service only ever runs on an open, EDITABLE
            // level - one the editor could not have opened without a real folder behind it.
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