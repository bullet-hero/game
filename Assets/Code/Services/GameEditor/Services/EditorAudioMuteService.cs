using System;
using BH.GamePlayer;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// Owns the "mute all game audio" editor toggle (see EditorView's "editor-mute" button) -
    /// forwards straight to LevelPlayer.AudioMuted (AudioProvider.Muted underneath), which forces
    /// every audio track silent every frame regardless of its own keyframed volume. Dispose always
    /// resets it to false, so leaving the level editor (this scope tearing down) can never leave
    /// gameplay audio muted behind it, no matter how the editor was exited.
    /// </summary>
    public class EditorAudioMuteService : IDisposable
    {
        private readonly LevelPlayer _levelPlayer;

        public bool Muted => _levelPlayer.AudioMuted;

        public EditorAudioMuteService(LevelPlayer levelPlayer)
        {
            _levelPlayer = levelPlayer;
        }

        public void SetMuted(bool muted) => _levelPlayer.AudioMuted = muted;

        public void Dispose() => _levelPlayer.AudioMuted = false;
    }
}
