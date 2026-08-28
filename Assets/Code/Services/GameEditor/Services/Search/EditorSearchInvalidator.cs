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

    /// <summary> Keeps <see cref="SearchIndexService"/> current against the level being edited. </summary>
    public class EditorSearchInvalidator : IDisposable
    {
        private readonly SearchIndexService _index;

        private readonly List<ObjectId> _scratch = new();
        private readonly CompositeDisposable _disposables = new(2);

        public EditorSearchInvalidator(SearchIndexService index, LevelEditor levelEditor,
            PlayerService playerService)
        {
            _index = index;

            levelEditor.AnyApplied.Subscribe(OnOperationApplied).AddTo(_disposables);
            playerService.LevelInitialized.Subscribe(_ => _index.InvalidateAll()).AddTo(_disposables);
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
