using System;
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

        public SettingsApplier(GameData gameData)
        {
            _gameData = gameData;
        }

        public void Initialize()
        {
            _gameData.OnSettingsChanged += OnSettingsChanged;
        }
        public void Dispose()
        {
            _gameData.OnSettingsChanged -= OnSettingsChanged;
        }
        
        private void OnSettingsChanged(UserSettings settings)
        {
            UpdateGraphics(settings.Graphics);
        }
        private void UpdateGraphics(GraphicsSettings graphicsSettings)
        {
            if (QualitySettings.vSyncCount != 0)
            {
                // TODO implement VSync options (only for PC)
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