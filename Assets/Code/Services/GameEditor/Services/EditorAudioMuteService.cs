using System;
using BH.GamePlayer;

namespace BH.Services.GameEditor.Services
{
    /// <summary>
    /// The "mute all game audio" editor toggle: forwards to LevelPlayer.AudioMuted. Dispose resets it to
    /// false, so leaving the editor can never leave gameplay audio muted.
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
