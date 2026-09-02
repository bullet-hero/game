using System;
using BH.GameEditor.Services;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // "ARE THERE EDITS THE FILE ON DISK DOES NOT HAVE", answered in one place. SEVEN operations ask
    // it through `UnsavedChangesGuard` - opening a level, creating one, restoring a backup, copying
    // the level and opening the copy, rewriting it in another format, setting a password, leaving for
    // the menu, and playing it - and the answer has to be the same for all of them, or which button
    // the author happened to press would decide whether their work survived.
    //
    // The eighth consumer is the toolbar's own save button, which wears the answer (`EditorView`'s
    // `save--dirty`). That is the only thing here that is not a question about losing work: it is
    // what stops the modal from being the first time the author hears there is anything to lose.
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
