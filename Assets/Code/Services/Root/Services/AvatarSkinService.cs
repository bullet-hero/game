using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Utils;
using BH.SDK.Validations;
using BH.SDK.Versions;
using BH.Services.Shared.Avatars;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Storage;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer;

namespace BH.Services.Root.Services
{
    /// <summary> One skin file the library holds: its id, where it is, what to call it, and either the skin
    /// or why it cannot be worn. </summary>
    public sealed class AvatarSkinEntry
    {
        public AvatarSkinId Id;
        public string Path;
        public string DisplayName;
        public AvatarSkin Model;
        public string Error;
        public bool IsNewer;
    }

    // ONLY WHAT IS NEEDED IS READ: at launch the selection and the one worn file; the folder and the presets
    // only when the Avatar screen asks. A skin is found by the id inside it; <id>.json is only where the
    // game looks first. Docs/Architecture/AVATAR_RENDERING.md, "Skins".

    /// <summary> The worn avatar skin and the player's skin library under <c>skins/</c>. </summary>
    public sealed class AvatarSkinService : IDisposable
    {
        /// <summary> What the first edit of a built-in skin is called. </summary>
        public const string FirstSkinName = "My skin";

        private readonly SerializationService _serialization;
        private readonly FileLoaderService _fileLoader;
        private readonly BusyGateService _busy;
        private readonly IAvatarSkinMeshes _meshes;
        private readonly string _root;

        private readonly Subject<AvatarSkinState> _changed = new();
        private readonly List<ShapeId> _registered = new();
        private readonly Dictionary<AvatarSkinId, string> _paths = new();
        private List<AvatarSkin> _presets;

        /// <summary> The worn skin, resolved. </summary>
        public AvatarSkinState Current { get; private set; } = AvatarSkinState.Default;

        /// <summary> The worn skin's id: a file skin's or a built-in one. </summary>
        public AvatarSkinId CurrentId { get; private set; } = AvatarSkinId.Classic;

        /// <summary> The worn skin's model. Copy it before editing. </summary>
        public AvatarSkin CurrentModel { get; private set; } = AvatarSkinBuiltins.Classic;

        /// <summary> Fires on the main thread whenever the worn skin changes. </summary>
        public IObservable<AvatarSkinState> Changed => _changed;

        /// <summary> The folder the skins live in. </summary>
        public string Root => _root;

        [Inject]
        public AvatarSkinService(SerializationService serialization, FileLoaderService fileLoader,
            BusyGateService busy, RegistryManager registry)
            : this(serialization, fileLoader, busy, new RegistryAvatarSkinMeshes(registry),
                PathUtils.GetSkinsDirectoryInfo().FullName)
        {
        }

        public AvatarSkinService(SerializationService serialization, FileLoaderService fileLoader,
            BusyGateService busy, IAvatarSkinMeshes meshes, string root)
        {
            _serialization = serialization;
            _fileLoader = fileLoader;
            _busy = busy;
            _meshes = meshes;
            _root = root;
        }

        public void Dispose()
        {
            UnregisterShapes();
            _changed.Dispose();
        }

        /// <summary> Reads the selection and the one skin it names, and wears it. Anything wrong wears the
        /// classic skin and leaves the selection file alone. </summary>
        public async UniTask LoadActive(CancellationToken token = default)
        {
            var id = AvatarSkinId.Classic;
            try
            {
                var selection = await ReadAsync<AvatarSkinSelection>(SelectionPath, token);
                if (selection != null && selection.Skin.IsEnabled()) id = selection.Skin;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                BHLogger.LogWarning<AvatarSkinService>($"The skin selection could not be read: {e.Message}");
            }

            var model = await LoadModelAsync(id, token);
            if (model == null) id = AvatarSkinId.Classic;
            Wear(id, model ?? AvatarSkinBuiltins.Classic);
        }

        /// <summary> Re-reads what is worn - after a cloud pull or a profile import touched <c>skins/</c>.
        /// </summary>
        public UniTask Reload(CancellationToken token = default)
        {
            _paths.Clear();
            return LoadActive(token);
        }

        /// <summary> Every skin file in the folder, parsed and checked; broken ones carry their message.
        /// </summary>
        public async UniTask<IReadOnlyList<AvatarSkinEntry>> ScanLibrary(CancellationToken token = default)
        {
            var entries = new List<AvatarSkinEntry>();
            _paths.Clear();
            if (!Directory.Exists(_root)) return entries;

            var files = Directory.GetFiles(_root, "*.json")
                .Where(path => AvatarSkinFiles.IsSkinFile(Path.GetFileName(path)))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToList();

            foreach (var path in files)
            {
                token.ThrowIfCancellationRequested();
                var entry = new AvatarSkinEntry { Path = path, DisplayName = Path.GetFileNameWithoutExtension(path) };
                try
                {
                    var model = await ReadAsync<AvatarSkin>(path, token);
                    entry.Error = Problem(model);
                    if (entry.Error == null && _paths.ContainsKey(model.Id))
                        entry.Error = $"The same 'id' as {Path.GetFileName(_paths[model.Id])}.";

                    if (entry.Error == null)
                    {
                        entry.Id = model.Id;
                        entry.Model = model;
                        _paths[model.Id] = path;
                    }

                    if (!string.IsNullOrWhiteSpace(model?.Name)) entry.DisplayName = model.Name;
                }
                catch (NewerGenerationException)
                {
                    entry.IsNewer = true;
                    entry.Error = "Needs a newer version of the game.";
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    entry.Error = e.Message;
                }

                entries.Add(entry);
            }

            return entries;
        }

        /// <summary> The presets the build ships, read once. </summary>
        public async UniTask<IReadOnlyList<AvatarSkin>> LoadPresets(CancellationToken token = default)
        {
            if (_presets != null) return _presets;

            var pack = await _fileLoader.LoadEnvelopeUri<AvatarSkinPack>(
                PathUtils.GetPath(BasePathType.StreamingAssets, FileNames.SkinPresetsDirectory),
                FileNames.SkinPresetsBaseName, SerializationType.Blob, token);
            _presets = pack?.Skins?.Where(skin => AvatarSkinValidation.Validate(skin).Count == 0).ToList()
                       ?? new List<AvatarSkin> { AvatarSkinBuiltins.Classic };
            return _presets;
        }

        /// <summary> Wears skin <paramref name="id"/> and remembers the choice. False when it cannot be worn
        /// or a write is already running. </summary>
        public async UniTask<bool> Select(AvatarSkinId id, CancellationToken token = default)
        {
            var model = await LoadModelAsync(id, token);
            if (model == null) return false;

            if (!_busy.TryEnter(out var slot)) return false;
            using (slot)
            {
                Wear(id, model);
                await WriteAsync(SelectionPath, new AvatarSkinSelection(id), token);
            }

            return true;
        }

        /// <summary> Writes <paramref name="model"/> as the worn skin. While a built-in one is worn, it
        /// first becomes a new skin with a fresh id, written and selected. </summary>
        public async UniTask<bool> SaveActive(AvatarSkin model, CancellationToken token = default)
        {
            if (model == null) return false;
            model = model.Copy();

            var created = CurrentId.IsBuiltin();
            if (created)
            {
                model.Id = AvatarSkinId.NewId();
                model.Name = FirstSkinName;
            }
            else model.Id = CurrentId;

            if (AvatarSkinValidation.Validate(model).Count > 0) return false;
            if (!_busy.TryEnter(out var slot)) return false;

            using (slot)
            {
                Wear(model.Id, model.Copy());
                await WriteAsync(PathOf(model.Id), model, token);
                if (created) await WriteAsync(SelectionPath, new AvatarSkinSelection(model.Id), token);
            }

            return true;
        }

        /// <summary> Copies the worn skin into a new skin with a fresh id and returns it; null when nothing
        /// was written. </summary>
        public async UniTask<AvatarSkinId?> Duplicate(CancellationToken token = default)
        {
            if (!_busy.TryEnter(out var slot)) return null;
            using (slot)
            {
                var copy = CurrentModel.Copy();
                copy.Id = AvatarSkinId.NewId();
                if (CurrentId.IsBuiltin()) copy.Name = FirstSkinName;
                await WriteAsync(PathOf(copy.Id), copy, token);
                return _fileLoader.GameSavesSuppressed ? null : copy.Id;
            }
        }

        /// <summary> Writes <paramref name="model"/> as a new skin under a fresh id and wears it; returns the
        /// id, or null when nothing was written. </summary>
        public async UniTask<AvatarSkinId?> Create(AvatarSkin model, CancellationToken token = default)
        {
            if (model == null) return null;
            model = model.Copy();
            model.Id = AvatarSkinId.NewId();
            if (string.IsNullOrWhiteSpace(model.Name)) model.Name = NextSkinName();

            if (AvatarSkinValidation.Validate(model).Count > 0) return null;
            if (!_busy.TryEnter(out var slot)) return null;

            using (slot)
            {
                Wear(model.Id, model.Copy());
                await WriteAsync(PathOf(model.Id), model, token);
                await WriteAsync(SelectionPath, new AvatarSkinSelection(model.Id), token);
                return _fileLoader.GameSavesSuppressed ? null : model.Id;
            }
        }

        // "My skin", then "My skin 2", "My skin 3": one past the files there are, so a new one reads as new.
        private string NextSkinName()
        {
            var count = Directory.Exists(_root)
                ? Directory.GetFiles(_root, "*.json").Count(path => AvatarSkinFiles.IsSkinFile(Path.GetFileName(path)))
                : 0;
            return count == 0 ? FirstSkinName : $"{FirstSkinName} {count + 1}";
        }

        /// <summary> Deletes the skin file at <paramref name="path"/> - one the library listed, readable or
        /// not. The worn file and anything outside <c>skins/</c> are refused. </summary>
        public UniTask<bool> DeleteFile(string path, CancellationToken token = default)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return UniTask.FromResult(false);

            var full = Path.GetFullPath(path);
            var inRoot = string.Equals(Path.GetDirectoryName(full), Path.GetFullPath(_root),
                StringComparison.OrdinalIgnoreCase);
            var worn = !CurrentId.IsBuiltin() && string.Equals(full, Path.GetFullPath(PathOf(CurrentId)),
                StringComparison.OrdinalIgnoreCase);
            if (!inRoot || worn) return UniTask.FromResult(false);
            if (_fileLoader.GameSavesSuppressed || !_busy.TryEnter(out var slot)) return UniTask.FromResult(false);

            using (slot)
            {
                File.Delete(full);
                foreach (var stale in _paths.Where(pair =>
                             string.Equals(Path.GetFullPath(pair.Value), full, StringComparison.OrdinalIgnoreCase))
                             .Select(pair => pair.Key).ToList())
                    _paths.Remove(stale);
                return UniTask.FromResult(true);
            }
        }

        /// <summary> Deletes a skin file. The worn one is never deleted - wear another first. </summary>
        public UniTask<bool> Delete(AvatarSkinId id, CancellationToken token = default)
        {
            if (!id.IsEnabled() || id.IsBuiltin() || id == CurrentId) return UniTask.FromResult(false);
            if (_fileLoader.GameSavesSuppressed || !_busy.TryEnter(out var slot)) return UniTask.FromResult(false);

            using (slot)
            {
                var path = PathOf(id);
                if (!File.Exists(path)) return UniTask.FromResult(false);
                File.Delete(path);
                _paths.Remove(id);
                return UniTask.FromResult(true);
            }
        }

        /// <summary> Copies a picked skin file into the library after checking it, under a fresh id when it
        /// has none or one already taken; returns its id, or null when it was refused. </summary>
        public async UniTask<AvatarSkinId?> Import(string pickedLocation, CancellationToken token = default)
        {
            if (_fileLoader.GameSavesSuppressed) return null;

            string text;
            using (var stream = PickedLocationStores.OpenReadStream(pickedLocation))
            {
                if (stream == null) return null;
                using var reader = new StreamReader(stream);
                text = await reader.ReadToEndAsync();
            }

            AvatarSkin model;
            try
            {
                model = _serialization.DeserializeData<AvatarSkin>(text);
            }
            catch (Exception e)
            {
                BHLogger.LogWarning<AvatarSkinService>($"A skin import was refused: {e.Message}");
                return null;
            }

            if (model == null) return null;
            if (!model.Id.IsEnabled() || model.Id.IsBuiltin() || await LoadModelAsync(model.Id, token) != null)
                model.Id = AvatarSkinId.NewId();
            if (AvatarSkinValidation.Validate(model).Count > 0) return null;
            if (!_busy.TryEnter(out var slot)) return null;

            using (slot)
            {
                await WriteAsync(PathOf(model.Id), model, token);
                return model.Id;
            }
        }

        /// <summary> Writes a skin to a picked location; false when it could not be. </summary>
        public async UniTask<bool> Export(AvatarSkinId id, string pickedLocation, CancellationToken token = default)
        {
            var model = await LoadModelAsync(id, token);
            if (model == null) return false;

            var bytes = System.Text.Encoding.UTF8.GetBytes(_serialization.SerializeData(model));
            await using var stream = PickedLocationStores.OpenWriteStream(pickedLocation);
            if (stream == null) return false;
            await stream.WriteAsync(bytes, 0, bytes.Length, token);
            return true;
        }

        private string SelectionPath => Path.Combine(_root, FileNames.SkinSelectionFileName);

        private string PathOf(AvatarSkinId id) =>
            _paths.TryGetValue(id, out var path) ? path : Path.Combine(_root, AvatarSkinFiles.FileNameOf(id));

        // Null when the skin can be worn from the library; a built-in id is not a file's to carry.
        private static string Problem(AvatarSkin model)
        {
            if (model == null) return "The file could not be read.";
            if (model.Id.IsBuiltin()) return "'id' is reserved for a built-in skin.";
            var errors = AvatarSkinValidation.Validate(model);
            return errors.Count > 0 ? errors[0] : null;
        }

        // <id>.json first; only a skin filed under another name costs a scan of the folder.
        private async UniTask<AvatarSkin> LoadModelAsync(AvatarSkinId id, CancellationToken token)
        {
            if (id == AvatarSkinId.Classic) return AvatarSkinBuiltins.Classic;
            if (!id.IsEnabled() || id.IsBuiltin()) return null;

            try
            {
                var model = await ReadAsync<AvatarSkin>(PathOf(id), token);
                if (model == null || model.Id != id)
                {
                    await ScanLibrary(token);
                    model = _paths.TryGetValue(id, out var path) ? await ReadAsync<AvatarSkin>(path, token) : null;
                }

                if (model == null) return null;
                if (Problem(model) == null) return model;
                BHLogger.LogWarning<AvatarSkinService>($"Skin {id.value} is not drawable; the classic one is worn.");
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                BHLogger.LogWarning<AvatarSkinService>($"Skin {id.value} could not be read: {e.Message}");
            }

            return null;
        }

        private void Wear(AvatarSkinId id, AvatarSkin model)
        {
            UnregisterShapes();

            // Drawn baked: AvatarSkinBaking says why. The worn model itself stays as the file has it.
            var drawn = AvatarSkinBaking.BakeTransforms(model);
            var registered = new Dictionary<ShapeId, ShapeId>();
            foreach (var mesh in drawn.Meshes)
            {
                var fresh = ShapeId.NewId();
                _meshes.Add(new CompositeShape(fresh, "skin mesh",
                    mesh.Vertices.Select(vertex => vertex.Copy()).ToList(), mesh.Indices.ToList()));
                _registered.Add(fresh);
                registered[mesh.Id] = fresh;
            }

            CurrentId = id;
            CurrentModel = model;
            Current = AvatarSkinValidation.Validate(model).Count > 0
                ? AvatarSkinState.Default
                : AvatarSkinResolver.ResolveUnchecked(drawn,
                    own => registered.TryGetValue(own, out var fresh) ? fresh : ShapeId.Square.Fill);
            _changed.OnNext(Current);
        }

        private void UnregisterShapes()
        {
            foreach (var id in _registered) _meshes.Remove(id);
            _registered.Clear();
        }

        private async UniTask<T> ReadAsync<T>(string path, CancellationToken token)
        {
            if (!File.Exists(path)) return default;
            var text = await UniTask.RunOnThreadPool(() => File.ReadAllText(path), cancellationToken: token);
            return _serialization.DeserializeData<T>(text);
        }

        // Respects GameSavesSuppressed like settings.json: the choice holds in memory, nothing is written.
        private async UniTask WriteAsync<T>(string path, T value, CancellationToken token)
        {
            if (_fileLoader.GameSavesSuppressed)
            {
                BHLogger.Log<AvatarSkinService>($"Game saves are suppressed - {path} was not written");
                return;
            }

            var text = _serialization.SerializeData(value);
            await UniTask.RunOnThreadPool(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                FileLoaderService.WriteTextAtomic(path, text);
            }, cancellationToken: token);
        }
    }
}
