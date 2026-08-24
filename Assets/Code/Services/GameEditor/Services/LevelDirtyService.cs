using System;
using BH.GameEditor.Services;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // "ARE THERE EDITS THE FILE ON DISK DOES NOT HAVE", answered in one place. Two screens ask it -
    // the level browser and the create-level screen, both of which are about to throw the open level
    // away - and the answer has to be the same on both, or one of them silently loses work.
    //
    // The signal is `OperationBuffer.BufferUpdated`, cleared by `EditorService.LevelOpened` and
    // `LevelSaved`, which is exactly what `AutosaveService` already does with its own flag. The two
    // are deliberately NOT one field, and the difference is what clears them: autosave clears its own
    // at the moment it takes a snapshot, because a backup that is in flight still owes nothing, while
    // a backup is not the level's own file and leaves the level every bit as unsaved as it was. One
    // flag serving both would make writing a backup look like saving.
    //
    // An edit that reaches the level without going through an operation is invisible here - that is
    // a bug in the edit rather than a case to special-case, the same position `AutosaveService`'s own
    // header takes.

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
