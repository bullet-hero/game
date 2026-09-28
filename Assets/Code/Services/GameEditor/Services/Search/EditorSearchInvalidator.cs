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
    // THE EDITOR'S HALF OF KEEPING THE INDEX FRESH, and it exists because the other half stopped
    // being the editor's. SearchIndexService used to subscribe to LevelEditor.AnyApplied and
    // PlayerService.LevelInitialized itself; that was the single thing pinning the whole search
    // engine inside this assembly, and the level browser that now shares the engine has neither
    // service. So the index became a passive store with a public invalidation API, and this is what
    // drives it for a level being EDITED.
    //
    // SearchInvalidation stays here with it, and that is the point of the split rather than a
    // leftover: translating a LevelEditorOperation into "which domains are stale and which objects
    // changed" is knowledge about the editor's operation set, and Services.Shared must not have it.
    // What crosses the boundary is the ANSWER - a domain mask and a list of ids - never the question.
    //
    // A level load invalidates everything, for the reason ClipboardService clears its buffers there:
    // every id, span and resource reference the index holds is answered by the level that was open
    // when it was collected.

    // IT IS AN ENTRY POINT, AND HAS TO BE. Nothing injects this - it is a pure subscriber, which is
    // the whole of what it does - and a VContainer singleton is built the first time somebody
    // resolves it. Registered as an IDisposable alone it was therefore never CONSTRUCTED at all:
    // the index collected once per session and every edit after that went unseen, so a resource
    // created after a picker had been opened once could not be found in it. IInitializable is what
    // makes the container build it (the shape ClipboardService already uses), and the subscriptions
    // moved into Initialize so the interface is not a lie told to get it instantiated.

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

            // The one source of staleness that is not an operation and not a level load: the prefab
            // domain has a tier that lives on DISK outside the level (SearchOrigin.Library), so
            // exporting a prefab to the library or deleting one from it changes what the picker must
            // offer without anything being applied to the level at all.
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