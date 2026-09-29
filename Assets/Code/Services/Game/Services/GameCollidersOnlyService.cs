using System;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK.Models;
using BH.Services.Shared;
using Unity.Mathematics;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    // LEVELPLAYER IS A ROOT SINGLETON, so everything set here is undone in Dispose - otherwise the mode
    // leaks into the editor and the menu background. Post-processing is restored only when THIS
    // service turned it off, which is what keeps the editor's own toggle (EditorPostProcessingService)
    // from being overwritten on the Game -> Editor round trip.
    //
    // EFFECTS ARE HIDDEN IN BuildInstancesParentingJob, NOT THROUGH LevelPlayer.EffectsActive:
    // SettingsApplier rewrites that flag on every settings change, and it would also hide the avatar's
    // own inframe effects.
    //
    // GAME SCREEN ONLY, by the author's decision - not the editor, the sandbox or the menu. Only what is
    // drawn changes: audio, collision, the camera, checkpoints, the HUD and statistics behave as without
    // the mode, and a run in it counts like any other.

    /// <summary> Applies GraphicsSettings' Colliders Only mode to the level player for as long as the
    /// game screen lives, following settings changes made from the pause menu. </summary>
    public class GameCollidersOnlyService : IInitializable, IDisposable
    {
        private readonly LevelPlayer _player;
        private readonly GameData _gameData;
        private bool _appliedPostProcessing;

        public GameCollidersOnlyService(LevelPlayer player, GameData gameData)
        {
            _player = player;
            _gameData = gameData;
        }

        // An entry point rather than constructor work: VContainer builds a singleton lazily, and nothing
        // depends on this one, so without IInitializable it would never be constructed at all.
        public void Initialize()
        {
            Apply(_gameData.Settings);
            _gameData.OnSettingsChanged += Apply;
        }

        private void Apply(UserSettings settings)
        {
            var s = settings?.Graphics?.CollidersMode;
            var on = s != null && s.Active;

            _player.CollidersOnlyTransparent = on && s.UseAlpha;
            if (on)
            {
                var c = s.Color;
                _player.CollidersOnlyColor = CollidersOnlyMath.ResolveFill(new float4(c.R, c.G, c.B, c.A),
                    s.UseAlpha);
                var b = s.Background;
                _player.CollidersOnlyBackground = new float4(b.R, b.G, b.B, 1f);
            }
            _player.CollidersOnly = on;

            if (on)
            {
                _player.PostProcessingActive = false;
                _appliedPostProcessing = true;
            }
            else if (_appliedPostProcessing)
            {
                _player.PostProcessingActive = true;
                _appliedPostProcessing = false;
            }
        }

        public void Dispose()
        {
            _gameData.OnSettingsChanged -= Apply;

            _player.CollidersOnly = false;
            _player.CollidersOnlyTransparent = false;
            if (_appliedPostProcessing) _player.PostProcessingActive = true;
        }
    }
}
