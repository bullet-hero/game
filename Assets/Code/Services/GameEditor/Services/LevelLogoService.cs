using System;
using System.IO;
using System.Threading;
using BH.Core.Models.Primitives;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Resources;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Storage;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Services
{
    // Not part of LevelResourcesService, and deliberately so: a logo is METADATA, not one of the
    // level's own resources. It never reaches RegistryManager, carries no TextureResourceId, and
    // loads through ResourceManager directly - the same path LevelLoaderService.LoadMetaInfo uses,
    // which is what lets a level browser show a cover without opening the level at all.
    //
    // Two halves that must not be confused. The FILE is copied into the level folder under whichever
    // of the two names the format reserves its own bytes call for (Core's LevelLogoFile, which also
    // removes the other one - a level has exactly one cover) and that copy is NOT undoable.
    // The REFERENCE (LevelMeta.LevelLogo) is an ordinary operation, so undo/redo works on it - and
    // because the reference can therefore move without this service being asked, the AnyApplied
    // subscription below is what keeps the loaded texture honest.

    /// <summary>
    /// Setting, clearing and (re)loading the open level's cover image.
    /// </summary>
    public class LevelLogoService : IInitializable, IDisposable
    {
        private const string BrowseTitleKey = "editor_logo_browse-title";
        private const string BrowseExtensions = "png,jpg,jpeg";

        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly ResourceManager _resourceManager;
        private readonly LevelsCache _levelsCache;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly FileSystemService _fileSystem;

        private readonly Subject<Unit> _changed = new();

        /// <summary> Fires whenever the loaded logo texture changed - bind previews off this. </summary>
        public IObservable<Unit> Changed => _changed;

        private readonly CompositeDisposable _disposables = new(4);

        // What GameData.MetaInfo's texture was actually loaded from, so an undo/redo that moves
        // LevelMeta.LevelLogo somewhere else is recognizable as needing a reload.
        private ResourceKey _loadedKey;

        /// <summary> False on platforms with no native file picker at all (iOS, WebGL). </summary>
        public bool CanBrowse => _fileSystem.CanPickFile;

        public LevelLogoService(GameData gameData, ResourceManager resourceManager, LevelsCache levelsCache,
            LevelEditor levelEditor, OperationPool operationPool, FileSystemService fileSystem,
            ILocalizedText text)
        {
            _gameData = gameData;
            _text = text;
            _resourceManager = resourceManager;
            _levelsCache = levelsCache;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _fileSystem = fileSystem;
        }

        public void Initialize()
        {
            _levelEditor.AnyApplied.Subscribe(OnAnyApplied).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _changed.Dispose();
        }

        /// <summary> Opens the OS picker, returning the chosen location or null. On Android that
        /// is a document uri rather than a path - only <see cref="SetFromFile"/> may open it. </summary>
        public UniTask<string> PickFileAsync()
            => _fileSystem.OpenFileAsync(_text.Get(BrowseTitleKey), BrowseExtensions);

        /// <summary> Copies <paramref name="sourcePath"/> into the level folder under the name its
        /// own bytes call for, points the level's metadata at it, and reloads the preview
        /// texture. </summary>
        public async UniTask<bool> SetFromFile(string sourcePath, CancellationToken token = default)
        {
            if (!_gameData.ValidLevel || _gameData.MetaInfo.IsNotValid()) return false;
            if (string.IsNullOrWhiteSpace(sourcePath)) return false;

            // THE COPY LANDS ON A STAGING NAME AND IS NAMED AFTERWARDS, because which of the two
            // names the format reserves this file takes is a fact about its CONTENT, and a picked
            // location - a `content://` document above all - is not obliged to carry a truthful
            // extension. LevelLogoFile owns the rest: the move, the other name's removal, and the
            // refusal of anything that is not a PNG or a JPEG.
            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            var staged = Path.Combine(levelDirectory.FullName, LevelLogoFile.StagingFileName);
            try
            {
                Directory.CreateDirectory(levelDirectory.FullName);

                // THROUGH `PickedLocationStores`, NOT `File.Copy`, and that one substitution is the
                // whole of this method's Android support: the SOURCE is whatever a picker handed
                // back (a path on desktop, a `content://` document on Android) while the DESTINATION
                // is the level's own folder under `persistentDataPath`, an ordinary path everywhere.
                if (!PickedLocationStores.CopyToFile(sourcePath, staged))
                {
                    BHLogger.LogError<LevelLogoService>($"Can't read a logo from {sourcePath}.");
                    return false;
                }
            }
            catch (Exception exception)
            {
                BHLogger.LogError<LevelLogoService>($"Can't copy logo from {sourcePath}: {exception.Message}");
                return false;
            }

            var fileName = LevelLogoFile.Place(levelDirectory, staged);
            if (fileName == null)
            {
                BHLogger.LogError<LevelLogoService>($"A logo has to be a PNG or a JPEG: {sourcePath}.");
                return false;
            }

            Apply(new ResourceKey(ResourceUriType.LevelPath, fileName));
            await Reload(token);
            return true;
        }

        /// <summary> Clears the reference. The file itself stays in the level folder - see the note
        /// at the top of <see cref="OpMetaLevelLogo"/>. </summary>
        public async UniTask Clear(CancellationToken token = default)
        {
            if (!_gameData.ValidLevel || _gameData.MetaInfo.IsNotValid()) return;

            Apply(new ResourceKey(ResourceUriType.LevelPath, string.Empty));
            await Reload(token);
        }

        /// <summary> Re-reads whatever LevelMeta.LevelLogo currently points at into
        /// GameData.MetaInfo, releasing the texture that was there before. </summary>
        public async UniTask Reload(CancellationToken token = default)
        {
            if (_gameData.MetaInfo.IsNotValid()) return;

            var key = _gameData.MetaInfo.Meta.LevelLogo;
            var resourceId = ResourceId.Null;
            Texture logo = null;

            if (key != null && !string.IsNullOrWhiteSpace(key.Uri))
            {
                resourceId = await _resourceManager.Load(key.Uri, key.UriType, ResourceType.Texture,
                    _gameData.ResourceContext, token);
                if (resourceId != ResourceId.Null) logo = _resourceManager.GetTexture(resourceId);
            }

            // The level can have been closed while the file was being read.
            if (_gameData.MetaInfo.IsNotValid())
            {
                if (resourceId != ResourceId.Null) _resourceManager.Unload(resourceId);
                return;
            }

            var previous = _gameData.MetaInfo.LogoResourceId;

            // The browser's cached LevelMetaInfo holds the very Texture that is about to be
            // destroyed, so it has to go first - dropped rather than patched, since re-scanning one
            // folder is cheaper than keeping a second copy of this struct in step. Clear() unloads
            // only what it currently LISTS, which in the editor is nothing (EditorService already
            // called Clear(metaInfo)), hence the explicit Unload below rather than instead of it.
            _levelsCache.Clear();
            if (previous != ResourceId.Null && previous != resourceId) _resourceManager.Unload(previous);

            _loadedKey = key?.Copy();
            _gameData.SetMeta(_gameData.MetaInfo.WithLogo(logo, resourceId));
            _changed.OnNext(Unit.Default);
        }

        private void Apply(ResourceKey key)
        {
            if (_gameData.MetaInfo.Meta.LevelLogo != null && _gameData.MetaInfo.Meta.LevelLogo.Equals(key)) return;

            var operation = _operationPool.Get<OpMetaLevelLogo>();
            operation.Init(key);
            _levelEditor.Execute(operation, _gameData);
        }

        // Undo/redo of OpMetaLevelLogo moves the reference without going through Reload, and so does
        // an imported/generated level rewriting its own metadata - comparing against what was
        // actually loaded catches all of them without this service knowing which operation ran.
        private void OnAnyApplied(LevelEditorOperation operation)
        {
            if (_gameData.MetaInfo.IsNotValid()) return;

            var key = _gameData.MetaInfo.Meta.LevelLogo;
            if (_loadedKey == null)
            {
                // First edit after a level load: LevelLoaderService already read whatever the
                // metadata pointed at, so adopt that rather than loading a second copy of the file.
                _loadedKey = key?.Copy();
                return;
            }

            if (_loadedKey.Equals(key)) return;

            Reload().Forget();
        }
    }
}