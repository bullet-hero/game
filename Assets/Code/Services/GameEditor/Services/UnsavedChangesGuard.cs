using System.Threading;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    // ONE GATE IN FRONT OF EVERY LEVEL SWAP. Opening a level and creating one are two screens with
    // nothing else in common, and both replace whatever is open - so the question has to be asked
    // identically by both, or which of the two the author happened to use would decide whether their
    // edits survived.
    //
    // The SAVE answer returns false, and that is the design rather than an omission: it saves the
    // level and stops there, leaving the author looking at the browser they opened. Continuing
    // afterwards would fold two decisions into one press, and the one they took is "not yet".
    // See UnsavedChangesView's header.
    //
    // The service ASKS, it never guesses: with no level open, or with nothing unsaved, there is no
    // modal at all and the caller goes straight through.

    /// <summary> Asks whether the open level may be replaced, saving it instead if that is the answer. </summary>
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

        /// <summary> True when the caller may go on and replace the open level. </summary>
        public async UniTask<bool> ConfirmReplaceAsync(CancellationToken token)
        {
            if (!_gameData.ValidLevel || !_dirty.IsDirty) return true;

            var answer = await _view.AskAsync(token);
            switch (answer)
            {
                case UnsavedChangesAnswer.Discard:
                    return true;

                case UnsavedChangesAnswer.Save:
                    await _editorService.Save(token);
                    return false;

                default:
                    return false;
            }
        }
    }
}
