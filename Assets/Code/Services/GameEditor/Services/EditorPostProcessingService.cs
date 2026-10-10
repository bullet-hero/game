using System;
using BH.GamePlayer;
using BH.Services.Shared;

namespace BH.Services.GameEditor.Services
{
    // The "post-processing preview" toggle: forwards to LevelPlayer.PostProcessingActive (Volume weight 0
    // regardless of the level's Active keyframe); Dispose resets it to true. The start state is read ONCE,
    // never polled (as GridModeService).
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
