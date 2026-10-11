using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Services.Root.Services
{
    // The three ways out of SuppressGameSaves (Overwrite, toggle off, launch argument), kept here because
    // each reaches something Services.Shared cannot see: Docs/Issues/FORWARD_COMPATIBILITY_HISTORY.md.

    /// <summary> Enters and leaves SuppressGameSaves, and asks the startup question when saves are newer. </summary>
    public class GameSavesFlow
    {
        private readonly GameSavesService _saves;
        private readonly StatisticsService _statistics;
        private readonly FileLoaderService _fileLoader;
        private readonly GameData _gameData;
        private readonly UpdateRequiredView _updateRequired;

        public GameSavesFlow(GameSavesService saves, StatisticsService statistics, FileLoaderService fileLoader,
            GameData gameData, UpdateRequiredView updateRequired)
        {
            _saves = saves;
            _statistics = statistics;
            _fileLoader = fileLoader;
            _gameData = gameData;
            _updateRequired = updateRequired;
        }

        /// <summary> A settings file as a fresh install writes it - the one seed the boot and Overwrite share. </summary>
        public static UserSettings CreateDefaultSettings()
        {
            var platform = InputPlatformRules.Resolve(Application.isMobilePlatform);
            var settings = new UserSettings { Controls = InputPlatformRules.BuildDefaultControls(platform) };

            // The editor opens with the preview effects off on a phone (most expensive thing it draws). The
            // MODEL default stays true: see EditorEffectsSettings.
            settings.GameEditor.Effects.ActiveDefault = platform != PlatformKind.Mobile;

            ApplyPlatformGraphics(settings.Graphics, platform);
            return settings;
        }

        // No AA on a phone is a frame-rate decision: Docs/Issues/CAMERA_LETTERBOX_HISTORY.md, and the
        // reasoning in Docs/Architecture/ENGINE_SETTINGS.md. FXAA against none is not measured; the gpu
        // p50 of FrameStatsReporter answers it. The MSAA count is left alone so switching back restores it.

        /// <summary> Seeds the graphics defaults that differ per platform. Every reset that restores
        /// graphics defaults goes through here too, so a phone never resets into MSAA. </summary>
        public static void ApplyPlatformGraphics(GraphicsSettings graphics, PlatformKind platform)
        {
            if (graphics?.AntiAliasing == null) return;

            if (platform == PlatformKind.Mobile)
                graphics.AntiAliasing.Type = AntiAliasingType.None;
        }

        /// <summary> The startup question, asked on every launch while settings or the global statistics
        /// are newer. Does nothing otherwise. </summary>
        public async UniTask AskAtStartupAsync(CancellationToken token = default)
        {
            if (!_saves.HasNewerFiles) return;

            var answer = await _updateRequired.AskNewerSavesAsync(!_saves.ForcedByLaunchArgument, token);
            if (answer == NewerSavesAnswer.Overwrite) await OverwriteAsync();
        }

        /// <summary> Writes defaults over settings.json and the global statistics, and lifts the mode.
        /// Refused while the launch argument holds it, which cannot be lifted. </summary>
        public async UniTask OverwriteAsync()
        {
            if (_saves.ForcedByLaunchArgument) return;

            // Lifted FIRST: the writes below go through the very funnels the mode gates.
            _saves.Remove(GameSavesSuppression.NewerFiles | GameSavesSuppression.Manual);

            var settings = CreateDefaultSettings();
            await _fileLoader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, settings);
            await _statistics.OverwriteGlobalAsync();

            _gameData.PullSettings(settings);
            BHLogger.Log<GameSavesFlow>("Newer saves were overwritten with defaults");
        }

        /// <summary> What the Settings toggle does. Returns whether the mode is on afterwards, which is
        /// not always what was asked for: the launch argument cannot be lifted, and newer files are
        /// lifted only by confirming Overwrite. </summary>
        public async UniTask<bool> SetManualAsync(bool on)
        {
            if (on)
            {
                _saves.Add(GameSavesSuppression.Manual);
                return true;
            }

            if (_saves.ForcedByLaunchArgument) return true;

            if (_saves.HasNewerFiles)
            {
                await AskAtStartupAsync();
                return _saves.Suppressed;
            }

            _saves.Remove(GameSavesSuppression.Manual);

            await _fileLoader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, _gameData.Settings);
            await _statistics.DiscardPendingAsync();
            return _saves.Suppressed;
        }
    }
}