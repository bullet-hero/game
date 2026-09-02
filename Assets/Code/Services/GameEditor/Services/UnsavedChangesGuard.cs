using System.Threading;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    // ONE GATE IN FRONT OF EVERYTHING THAT CAN LOSE UNSAVED WORK. Seven operations reach it and no
    // two of them are on the same screen - opening a level, creating one, restoring a backup, copying
    // the level and opening the copy, rewriting it in another format, setting a password, leaving for
    // the menu, and playing it. They used to answer the question three different ways: three asked,
    // two threw the edits away without a word, and the rest called `Save()` on the author's behalf
    // and then carried on. The point of one gate is that which of them the author happened to press
    // cannot decide what becomes of their work.
    //
    // SAVE MEANS SAVE AND CARRY ON, hence `true`. It used to return false - "saved, now press it
    // again" - which reads as deliberate for a level browser and as a bug everywhere else, and five
    // of the seven callers are everywhere else.
    //
    // The service ASKS, it never guesses: with no level open, or with nothing unsaved, there is no
    // modal at all and the caller goes straight through.

    /// <summary> Asks what to do with the open level's unsaved edits before an operation that would
    /// lose them. </summary>
    public class UnsavedChangesGuard
    {
        private readonly GameData _gameData;
        private readonly LevelDirtyService _dirty;
        private readonly EditorService _editorService;
        private readonly UnsavedChangesView _view;

        public UnsavedChangesGuard(GameData gameData, LevelDirtyService dirty,
            EditorService editorService, UnsavedChangesView view)
        {
            _gameData = gameData;
            _dirty = dirty;
            _editorService = editorService;
            _view = view;
        }

        /// <summary> True when the caller may go on with an operation that replaces or leaves the
        /// open level. Offers all three answers. </summary>
        public UniTask<bool> ConfirmReplaceAsync(CancellationToken token)
            => ConfirmAsync(UnsavedChangesKind.Replace, token);

        // PLAY IS THE ONE OPERATION THAT MAY NOT OFFER DISCARD, and the reason is not in this file:
        // the trip back from Game re-reads the level FROM DISK, so discarding here would look like it
        // worked and take the work at the RETURN instead - the one shape a confirmation must never
        // produce. Two answers, and the Save button says what it is about to do.

        /// <summary> True when the caller may go on and play the open level. Save or Cancel. </summary>
        public UniTask<bool> ConfirmPlayAsync(CancellationToken token)
            => ConfirmAsync(UnsavedChangesKind.Play, token);

        private async UniTask<bool> ConfirmAsync(UnsavedChangesKind kind, CancellationToken token)
        {
            if (!_gameData.ValidLevel || !_dirty.IsDirty) return true;

            var answer = await _view.AskAsync(kind, token);
            switch (answer)
            {
                case UnsavedChangesAnswer.Discard:
                    return true;

                case UnsavedChangesAnswer.Save:
                    await _editorService.Save(token);
                    return true;

                case UnsavedChangesAnswer.Cancel:
                default:
                    return false;
            }
        }
    }
}