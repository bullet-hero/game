using System;
using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Versions;
using BH.Services.Root.Services;
using BH.Services.Root.Services.ProfileTransfer;
using BH.Services.Shared;
using BH.Services.Shared.Steam;
using BH.Services.Shared.Steam.Discord;
using BH.Services.Shared.Build;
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
        private readonly BuildSpecService _buildSpec;
        private readonly GameSavesService _saves;
        private readonly GameSavesFlow _savesFlow;
        private readonly ProfileTransferService _profileTransfer;

        private readonly CompositeDisposable _disposables = new();

        public RootEntryPoint(GameData gameData, ScopeManager scopeManager,
            PlayerService playerService, FileLoaderService fileLoader, ControlService controls,
            StatisticsService statistics, LaunchArgsService launchArgs, UserLogger logger,
            BuildSpecService buildSpec, GameSavesService saves, GameSavesFlow savesFlow,
            ProfileTransferService profileTransfer)
        {
            _profileTransfer = profileTransfer;
            _saves = saves;
            _savesFlow = savesFlow;
            _gameData = gameData;
            _scopeManager = scopeManager;
            _playerService = playerService;
            _fileLoader = fileLoader;
            _controls = controls;
            _statistics = statistics;
            _launchArgs = launchArgs;
            _logger = logger;
            _buildSpec = buildSpec;
        }

        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            // THE FIRST LINE OF EVERY SESSION'S LOG, and the same line the Settings screen shows -
            // one formatter AND one build type, so a player quoting the screen and a log file
            // attached to a report can never name two different builds. It is here rather than in a
            // static constructor because a player log is read from the top and this is where the
            // game's own start is.
            BHLogger.Log<RootEntryPoint>(VersionText.Current(_buildSpec.BuildType));

            // BEFORE EVERYTHING ELSE THIS METHOD DOES, and deliberately NOT awaited. Steam decides
            // what a session IS within a second of launching the process - its own log runs
            // LaunchApp -> Game process added -> WaitingGameWindow -> Completed and is finished
            // before the menu exists - so a game that identifies itself minutes later, when a level
            // browser first scans, or never at all, is a process the client launched and never
            // heard from. Every other title calls SteamAPI_Init within a second of starting and
            // Steamworks asks for it "as early as possible"; this used to be the outlier.
            //
            // NOT AWAITED, because nothing in this boot needs an answer from it: the workshop
            // source asks the same question again when a browser scans and takes the same one-shot
            // early exit. A native call into a client that happens to be busy therefore delays
            // nothing here. It still runs on the MAIN THREAD - the Steam pipe belongs to the thread
            // that opened it, and Shutdown has to come from the same one - which is why it is a
            // forgotten UniTask rather than anything that touches the thread pool.
            InitializeSteam().Forget();

            // Multi-finger tracking (a second finger as dash, one finger per on-screen control) needs
            // EnhancedTouch, and nothing else in the project enables it. Enabled before the first screen
            // loads, so the very first level already has working touch input.
            EnhancedTouchSupport.Enable();

            _controls.Fallbacks.Subscribe(OnControlFallback).AddTo(_disposables);

            // BEFORE THE FIRST READ, because the first read can be followed by the first WRITE: a
            // missing settings.json is seeded straight away, and under the launch argument even
            // that seed is one of the game's own saves.
            if (_launchArgs.Args.SuppressGameSaves) _saves.Add(GameSavesSuppression.LaunchArgument);

            // BEFORE ANYTHING READS THE PROFILE: a profile import that died mid-swap may have
            // settings.json, stats/ or levels/ moved aside, and its journal is what puts them back.
            _profileTransfer.RecoverIfInterrupted();

            await LoadSettings();

            // After the settings and before the first screen: the menu draws level cards with
            // progress on them, so the device-wide file has to be readable by the time it does.
            // A missing file is a fresh player rather than an error, so nothing here can fail.
            await _statistics.LoadAsync(cancellation);
            if (_statistics.GlobalNewerOnDisk) _saves.Add(GameSavesSuppression.NewerFiles);

            _playerService.InitGame();
            _gameData.RootEnabled = true;
            // THE COMMAND LINE ONLY EVER PICKS THE FIRST SCREEN. Everything else it asked for -
            // which level, whether to play it - is resolved by that screen, since only a browser
            // can turn a name into a level. An argument that named nothing bootable resolves to
            // null here and the ordinary boot key applies.
            _scopeManager.Boot(_launchArgs.BootScopeKey);

            // On every launch while the newer files are still there - the mode is never persisted,
            // so neither is the answer. It opens over whatever screen booted.
            _savesFlow.AskAtStartupAsync(cancellation).Forget();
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
            UserSettings settings;
            try
            {
                settings = await _fileLoader.Load<UserSettings>(BasePathType.PersistentData,
                    FileNames.SettingsFileName);
            }
            catch (NewerGenerationException e)
            {
                // A NEWER FILE IS NOT SEEDED OVER. The session runs on defaults in memory, the mode
                // goes on so nothing writes them back, and the startup question decides the rest.
                BHLogger.LogWarning<RootEntryPoint>($"settings.json is from a newer build ({e.Message})");
                _saves.Add(GameSavesSuppression.NewerFiles);
                _gameData.PullSettings(GameSavesFlow.CreateDefaultSettings());
                return;
            }

            var platform = InputPlatformRules.Resolve(Application.isMobilePlatform);

            if (settings == null)
            {
                settings = GameSavesFlow.CreateDefaultSettings();
                await _fileLoader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, settings);
                _gameData.FirstLaunch = true;
            }
            else if (settings.Controls == null || !settings.Controls.HasActiveDevice())
            {
                settings.Controls = InputPlatformRules.BuildDefaultControls(platform);

                _logger.WarnKey("root_controls_defaults-restored");
            }

            _gameData.PullSettings(settings);
        }

        // One frame, so the container finishes building before a native call can hold anything up,
        // and no more than one - the whole point is to be inside the window Steam is still deciding
        // in. PlayerLoopTiming.Initialization is the earliest resume point of the next frame.
        private async UniTaskVoid InitializeSteam()
        {
            await UniTask.Yield(PlayerLoopTiming.Initialization);

            SteamWorkshopSourceProvider.EnsureInitialized(_buildSpec.Spec.SteamAppId);
            DiscordPresence.EnsureInitialized(_buildSpec.Spec.DiscordAppId);
        }

        private void OnControlFallback(ControlFallbackReport report)
        {
            // Logged as a KEY rather than as resolved text: UserLogger resolves at render time, so
            // a line already in the console follows a language change like everything else.
            switch (report.Reason)
            {
                case ControlFallbackReason.NoEligibleDevice:
                    _logger.WarnKey("root_controls_no-eligible-device", report.Device);
                    break;
                default:
                    _logger.WarnKey("root_controls_no-device");
                    break;
            }
        }
    }
}