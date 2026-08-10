using System;
using BH.Core.Services;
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
        private readonly LocalizationService _localization;
        private readonly TextRegistry _textRegistry;
        private readonly LevelPlayer _player;

        private bool _renderScaleApplied;
        private float _renderScaleBeforeApply;

        public SettingsApplier(GameData gameData, LevelPlayerSettings playerSettings,
            LocalizationService localization, TextRegistry textRegistry, LevelPlayer player)
        {
            _gameData = gameData;
            _playerSettings = playerSettings;
            _localization = localization;
            _textRegistry = textRegistry;
            _player = player;
        }

        public void Initialize()
        {
            _gameData.OnSettingsChanged += OnSettingsChanged;
            ApplyRenderScale();

            // Boot order matters here: settings are loaded before any level, so this only pins the
            // language for the first load rather than refreshing anything.
            _localization.Apply(_gameData.Settings?.General);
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
            UpdateLanguage(settings.General);
        }

        // The whole of "the language changed" from the game's point of view. Level text needs no walk
        // of its own: TextRegistry re-resolves in place and bumps every version, and TextsProvider
        // already recopies a slot whose version moved, so the next Apply picks it up. The glyph cache
        // does need a nudge, because the character set it warmed is itself localized.
        private void UpdateLanguage(GeneralSettings generalSettings)
        {
            if (!_localization.Apply(generalSettings)) return;

            _textRegistry.RefreshLanguage();

            if (_gameData.ValidLevel)
                _player.TextCharacterCache.UpdateCache(_gameData.Level.Resources);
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