using System;
using BH.GameEditor.Services;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // "Are there edits the file on disk does not have", answered once for UnsavedChangesGuard and the save
    // button. Signal: OperationBuffer.BufferUpdated, cleared by LevelOpened/LevelSaved - NOT one flag with
    // AutosaveService's, or a backup would look like a save (Docs/Editor/SAVING_AND_DIRTY_STATE.md).

    /// <summary> Whether the open level carries edits the file on disk does not. </summary>
    public class LevelDirtyService : IInitializable, IDisposable
    {
        private readonly OperationBuffer _operationBuffer;
        private readonly EditorService _editorService;

        private readonly Subject<bool> _changed = new();
        private readonly CompositeDisposable _disposables = new(3);

        /// <summary> True while there are edits no save has written out. </summary>
        public bool IsDirty { get; private set; }

        /// <summary> Fires on every transition, never twice on the same value. </summary>
        public IObservable<bool> Changed => _changed;

        public LevelDirtyService(OperationBuffer operationBuffer, EditorService editorService)
        {
            _operationBuffer = operationBuffer;
            _editorService = editorService;
        }

        public void Initialize()
        {
            _operationBuffer.BufferUpdated.Subscribe(_ => Set(true)).AddTo(_disposables);

            // `LevelOpened` has to be one of them rather than an optimization: opening a level clears
            // the operation buffer, which raises `BufferUpdated` like any other edit would.
            _editorService.LevelOpened.Subscribe(_ => Set(false)).AddTo(_disposables);
            _editorService.LevelSaved.Subscribe(_ => Set(false)).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _changed.Dispose();
        }

        private void Set(bool dirty)
        {
            if (IsDirty == dirty) return;
            IsDirty = dirty;
            _changed.OnNext(dirty);
        }
    }
}
