using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Shared;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BH.Services.Root.Services
{
    // THE DECISIONS AROUND SuppressGameSaves, as opposed to the state. GameSavesService (Services.
    // Shared) only knows WHETHER the mode is on and why; turning it off is where the consequences
    // live, and every one of them reaches something Services.Shared cannot see - the statistics
    // store, the default settings, the update window's answer. So the three ways out of the mode
    // are here, in one place, rather than split between the boot and the settings screen:
    //
    // - Overwrite (the startup question's danger button, and the only way out while settings or the
    //   global statistics are newer): write DEFAULTS over both newer files and carry on with them.
    //   Newer per-level statistics files are left alone - with the mode off, each is overwritten by
    //   the next flush of its level, which is the ordinary rule for a refused per-level file.
    // - Turning the manual toggle off: current settings are written at once, and every statistic
    //   accumulated meanwhile is DISCARDED, so what was played anonymously never reaches the disk.
    // - The launch argument: no way out at all.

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

            // The second thing a fresh settings file is seeded per platform, and the only one
            // that is not input. Post-processing is the most expensive thing the editor draws
            // and a phone runs it inside a viewport a fraction of the screen, so the editor
            // opens there with the preview off; a desktop keeps it. The MODEL's own default
            // stays true, since that is what answers "what did this field mean before it
            // existed" - see EditorEffectsSettings, which states why the two disagree.
            settings.GameEditor.Effects.ActiveDefault = platform != PlatformKind.Mobile;
            return settings;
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
