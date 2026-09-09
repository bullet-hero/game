using System;
using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Logging;
using BH.Shared.Utils;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using VContainer.Unity;

namespace BH.Services.Root
{
    public class RootEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly ScopeManager _scopeManager;
        private readonly PlayerService _playerService;
        private readonly FileLoaderService _fileLoader;
        private readonly ControlService _controls;
        private readonly StatisticsService _statistics;
        private readonly LaunchArgsService _launchArgs;
        private readonly UserLogger _logger;

        private readonly CompositeDisposable _disposables = new();

        public RootEntryPoint(GameData gameData, ScopeManager scopeManager,
            PlayerService playerService, FileLoaderService fileLoader, ControlService controls,
            StatisticsService statistics, LaunchArgsService launchArgs, UserLogger logger)
        {
            _gameData = gameData;
            _scopeManager = scopeManager;
            _playerService = playerService;
            _fileLoader = fileLoader;
            _controls = controls;
            _statistics = statistics;
            _launchArgs = launchArgs;
            _logger = logger;
        }

        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            // THE FIRST LINE OF EVERY SESSION'S LOG, and the same line the Settings screen shows -
            // one formatter, so a player quoting the screen and a log file attached to a report can
            // never name two different builds. It is here rather than in a static constructor
            // because a player log is read from the top and this is where the game's own start is.
            BHLogger.Log<RootEntryPoint>(VersionText.Current());

            // Multi-finger tracking (a second finger as dash, one finger per on-screen control) needs
            // EnhancedTouch, and nothing else in the project enables it. Enabled before the first screen
            // loads, so the very first level already has working touch input.
            EnhancedTouchSupport.Enable();

            _controls.Fallbacks.Subscribe(OnControlFallback).AddTo(_disposables);

            await LoadSettings();

            // After the settings and before the first screen: the menu draws level cards with
            // progress on them, so the device-wide file has to be readable by the time it does.
            // A missing file is a fresh player rather than an error, so nothing here can fail.
            await _statistics.LoadAsync(cancellation);

            _playerService.InitGame();
            _gameData.RootEnabled = true;
            // THE COMMAND LINE ONLY EVER PICKS THE FIRST SCREEN. Everything else it asked for -
            // which level, whether to play it - is resolved by that screen, since only a browser
            // can turn a name into a level. An argument that named nothing bootable resolves to
            // null here and the ordinary boot key applies.
            _scopeManager.Boot(_launchArgs.BootScopeKey);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            EnhancedTouchSupport.Disable();

            _gameData.RootEnabled = false;
            _playerService.DisposeGame();
        }

        // The settings file is the third of the three places the "at least one active device" invariant
        // is checked (the SDK rule and the controls UI are the other two). All three are needed: a rule
        // only reports, the UI only guards the checkbox a player can reach, and neither helps a file that
        // was hand-edited, copied from another machine, or written by an older build. Without this a
        // player can start the game unable to move and unable to reach the menu that would fix it.
        private async UniTask LoadSettings()
        {
            var settings =
                await _fileLoader.Load<UserSettings>(BasePathType.PersistentData, FileNames.SettingsFileName);
            var platform = InputPlatformRules.Resolve(Application.isMobilePlatform);

            if (settings == null)
            {
                settings = new UserSettings { Controls = InputPlatformRules.BuildDefaultControls(platform) };

                // The second thing a fresh settings file is seeded per platform, and the only one
                // that is not input. Post-processing is the most expensive thing the editor draws
                // and a phone runs it inside a viewport a fraction of the screen, so the editor
                // opens there with the preview off; a desktop keeps it. The MODEL's own default
                // stays true, since that is what answers "what did this field mean before it
                // existed" - see EditorEffectsSettings, which states why the two disagree.
                settings.GameEditor.Effects.ActiveDefault = platform != PlatformKind.Mobile;

                await _fileLoader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, settings);
            }
            else if (settings.Controls == null || !settings.Controls.HasActiveDevice())
            {
                settings.Controls = InputPlatformRules.BuildDefaultControls(platform);

                _logger.Log("Controls settings had no active device - platform defaults restored",
                    UserLogger.Type.Warn);
            }

            _gameData.PullSettings(settings);
        }

        private void OnControlFallback(ControlFallbackReport report)
        {
            var text = report.Reason switch
            {
                ControlFallbackReason.ManualDeviceUnavailable =>
                    $"Selected control device ({report.Device}) is unavailable - falling back",
                ControlFallbackReason.NoEligibleDevice =>
                    $"No active control device - falling back to {report.Device}",
                _ => "No usable control device at all",
            };

            _logger.Log(text, UserLogger.Type.Warn);
        }
    }
}