using System;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using System.Collections.Generic;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services.Search
{
    // The editor's half of keeping the search index fresh: it translates a LevelEditorOperation into "which
    // domains are stale, which objects changed" (editor knowledge Services.Shared must not have) and drives
    // the index's invalidation API. A level load invalidates everything.

    // An entry point on purpose: nothing injects this pure subscriber, so a singleton registered only as
    // IDisposable is never CONSTRUCTED. IInitializable makes the container build it.

    /// <summary> Keeps <see cref="SearchIndexService"/> current against the level being edited. </summary>
    public class EditorSearchInvalidator : IInitializable, IDisposable
    {
        private readonly SearchIndexService _index;
        private readonly LevelEditor _levelEditor;
        private readonly PlayerService _playerService;
        private readonly PrefabLibraryService _prefabLibrary;
        private readonly ThemeLibraryService _themeLibrary;
        private readonly ShapeLibraryService _shapeLibrary;
        private readonly EffectLibraryService _effectLibrary;

        private readonly List<ObjectId> _scratch = new();
        private readonly CompositeDisposable _disposables = new(6);

        public EditorSearchInvalidator(SearchIndexService index, LevelEditor levelEditor,
            PlayerService playerService, PrefabLibraryService prefabLibrary, ThemeLibraryService themeLibrary,
            ShapeLibraryService shapeLibrary, EffectLibraryService effectLibrary)
        {
            _themeLibrary = themeLibrary;
            _shapeLibrary = shapeLibrary;
            _effectLibrary = effectLibrary;
            _index = index;
            _levelEditor = levelEditor;
            _playerService = playerService;
            _prefabLibrary = prefabLibrary;
        }

        public void Initialize()
        {
            _levelEditor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
            _playerService.LevelInitialized.Subscribe(_ => _index.InvalidateAll()).AddTo(_disposables);

            // The one staleness that is neither an operation nor a load: the prefab Library tier lives on
            // DISK (SearchOrigin.Library), so exporting to or deleting from it changes what the picker must
            // offer.
            _prefabLibrary.EntriesUpdated
                .Subscribe(_ => _index.Invalidate(SearchDomainMask.Prefab)).AddTo(_disposables);
            _themeLibrary.EntriesUpdated
                .Subscribe(_ => _index.Invalidate(SearchDomainMask.Theme)).AddTo(_disposables);
            _shapeLibrary.EntriesUpdated
                .Subscribe(_ => _index.Invalidate(SearchDomainMask.Shape)).AddTo(_disposables);
            _effectLibrary.EntriesUpdated
                .Subscribe(_ => _index.Invalidate(SearchDomainMask.Effect)).AddTo(_disposables);
        }

        public void Dispose() => _disposables.Dispose();

        private void OnOperationApplied(LevelEditorOperation operation)
        {
            _scratch.Clear();
            var result = SearchInvalidation.Resolve(operation, _scratch);

            _index.Invalidate(result.FullRebuild);

            // QueuePatches drops these itself when the object domain is about to be rebuilt whole,
            // so there is nothing to check for here.
            _index.QueuePatches(_scratch);
        }
    }
}