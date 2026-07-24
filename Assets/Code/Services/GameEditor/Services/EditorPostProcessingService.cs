using System;
using BH.GamePlayer;

namespace BH.Services.GameEditor.Services
{
    // Owns the "post-processing preview" editor toggle (see EditorView's "editor-postprocessing-active"
    // button) - forwards straight to LevelPlayer.PostProcessingActive (PostProcessingProvider.ForceDisabled
    // underneath), which forces the Volume's weight to 0 every frame regardless of the level's own
    // Active keyframe. Dispose always resets it back to true (weight 1), so leaving the level editor
    // (this scope tearing down) can never leave gameplay post-processing forced off behind it, no
    // matter how the editor was exited.
    public class EditorPostProcessingService : IDisposable
    {
        private readonly LevelPlayer _levelPlayer;

        public bool Active => _levelPlayer.PostProcessingActive;

        public EditorPostProcessingService(LevelPlayer levelPlayer)
        {
            _levelPlayer = levelPlayer;
        }

        public void SetActive(bool active) => _levelPlayer.PostProcessingActive = active;

        public void Dispose() => _levelPlayer.PostProcessingActive = true;
    }
}
