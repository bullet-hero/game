using System.Threading;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Services
{
    // ONE gate in front of everything that can lose unsaved work (seven operations, on different screens).
    // Save means save AND CARRY ON, hence true. It ASKS, never guesses: no level open or nothing unsaved
    // means no modal.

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

        // PLAY may not offer discard: the trip back from Game re-reads the level FROM DISK, so it would take
        // the work at the RETURN.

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