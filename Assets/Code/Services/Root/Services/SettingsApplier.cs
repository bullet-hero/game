using System;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared;
using BH.Shared.Logging;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class SettingsApplier : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelPlayerSettings _playerSettings;

        private bool _renderScaleApplied;
        private float _renderScaleBeforeApply;

        public SettingsApplier(GameData gameData, LevelPlayerSettings playerSettings)
        {
            _gameData = gameData;
            _playerSettings = playerSettings;
        }

        public void Initialize()
        {
            _gameData.OnSettingsChanged += OnSettingsChanged;
            ApplyRenderScale();
        }
        public void Dispose()
        {
            _gameData.OnSettingsChanged -= OnSettingsChanged;
            RestoreRenderScale();
        }

        // Applied once at boot rather than from OnSettingsChanged: this is a per-device build
        // constant off LevelPlayerSettings, not a user setting, and URP rebuilds its render targets
        // on every renderScale write. See the note above LevelPlayerSettings.RenderScale for why
        // UniversalRP.asset itself must stay at 1.

        /// <summary> Pushes the device's authored render scale into the live URP asset. </summary>
        private void ApplyRenderScale()
        {
            if (_renderScaleApplied) return;
            if (!RenderScaleUtils.TryGet(out _renderScaleBeforeApply)) return;

            var renderScale = _playerSettings.RenderScale;
            if (Mathf.Approximately(renderScale, _renderScaleBeforeApply)) return;
            if (!RenderScaleUtils.TrySet(renderScale)) return;

            _renderScaleApplied = true;
            BHLogger.Log<SettingsApplier>($"Set render scale: {renderScale:0.###}");
        }

        /// <summary> Undoes <see cref="ApplyRenderScale"/> so an Editor session never leaves the
        /// shared URP asset mutated after Play mode exits. </summary>
        private void RestoreRenderScale()
        {
            if (!_renderScaleApplied) return;

            RenderScaleUtils.TrySet(_renderScaleBeforeApply);
            _renderScaleApplied = false;
        }

        private void OnSettingsChanged(UserSettings settings)
        {
            UpdateGraphics(settings.Graphics);
        }
        private void UpdateGraphics(GraphicsSettings graphicsSettings)
        {
            // TODO implement VSync options
            if (QualitySettings.vSyncCount != 0)
            {
                QualitySettings.vSyncCount = 0;
            }
            
            var targetHz = graphicsSettings.GetFramerate();
            if (Application.targetFrameRate != targetHz)
            {
                Application.targetFrameRate = targetHz;
                BHLogger.Log<SettingsApplier>($"Set target FPS: {targetHz}");
            }
        }
    }
}