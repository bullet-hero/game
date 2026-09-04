using System;
using BH.GamePlayer;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    // Owns the "post-processing preview" editor toggle (see EditorView's "editor-postprocessing-active"
    // button) - forwards straight to LevelPlayer.PostProcessingActive (PostProcessingProvider.ForceDisabled
    // underneath), which forces the Volume's weight to 0 every frame regardless of the level's own
    // Active keyframe. Dispose always resets it back to true (weight 1), so leaving the level editor
    // (this scope tearing down) can never leave gameplay post-processing forced off behind it, no
    // matter how the editor was exited.
    //
    // WHERE A SESSION STARTS is read ONCE, here, and never polled - the same split and the same shape
    // GridModeService documents: changing the setting with the editor open would otherwise reach over
    // and undo whatever the author had just toggled. EditorView reads Active when it builds its
    // button, so nothing has to be pushed at it.
    public class EditorPostProcessingService : IDisposable
    {
        private readonly LevelPlayer _levelPlayer;

        public bool Active => _levelPlayer.PostProcessingActive;

        public EditorPostProcessingService(LevelPlayer levelPlayer, GameData gameData)
        {
            _levelPlayer = levelPlayer;
            _levelPlayer.PostProcessingActive = gameData.Settings.GameEditor.Effects.ActiveDefault;
        }

        public void SetActive(bool active) => _levelPlayer.PostProcessingActive = active;

        public void Dispose() => _levelPlayer.PostProcessingActive = true;
    }
}
