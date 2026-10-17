using System;
using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Versions;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Cloud;
using BH.Services.Root.Services.ProfileTransfer;
using BH.Services.Shared;
using BH.Services.Shared.Steam;
using BH.Services.Shared.Steam.Discord;
using BH.Services.Shared.Build;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Performance;
using BH.Shared.Localization;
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
        private readonly CloudSyncService _cloud;
        private readonly AchievementsService _achievements;
        private readonly AvatarSkinService _skins;
        private readonly DeviceProfileService _deviceProfiles;
        private readonly UiFallbackFontService _uiFonts;
        private readonly LocalizationService _localization;

        private readonly CompositeDisposable _disposables = new();

        /// <summary> Frames the first screen gets to render before the background font load starts
        /// competing with it. </summary>
        private const int FramesBeforeFallbackLoad = 2;

        public RootEntryPoint(GameData gameData, ScopeManager scopeManager,
            PlayerService playerService, FileLoaderService fileLoader, ControlService controls,
            StatisticsService statistics, LaunchArgsService launchArgs, UserLogger logger,
            BuildSpecService buildSpec, GameSavesService saves, GameSavesFlow savesFlow,
            ProfileTransferService profileTransfer, CloudSyncService cloud, AchievementsService achievements,
            AvatarSkinService skins, DeviceProfileService deviceProfiles, UiFallbackFontService uiFonts,
            LocalizationService localization)
        {
            _uiFonts = uiFonts;
            _localization = localization;
            _deviceProfiles = deviceProfiles;
            _skins = skins;
            _cloud = cloud;
            _achievements = achievements;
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
            // First line of every session's log, built by the formatter the Settings screen uses, so a
            // screenshot and a log can never name two builds.
            BHLogger.Log<RootEntryPoint>(VersionText.Current(_buildSpec.BuildType));

            // Steam decides what a session is within a second of launch, so this runs first and is NOT
            // awaited here; only the cloud reconcile below waits for it. Main thread only: the Steam
            // pipe is thread-bound.
            var steam = InitializeSteam();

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

            // A CJK reader's whole interface is drawn from these faces, so the first screen waits for them;
            // anyone else's boot does not pay for them (Docs/Architecture/CJK_FONTS.md).
            if (HanScript.ReadsCjk(_localization.Current)) await _uiFonts.LoadAsync(cancellation);

            // After the settings and before the first screen: the menu draws level cards with
            // progress on them, so the device-wide file has to be readable by the time it does.
            // A missing file is a fresh player rather than an error, so nothing here can fail.
            await _statistics.LoadAsync(cancellation);
            if (_statistics.GlobalNewerOnDisk) _saves.Add(GameSavesSuppression.NewerFiles);

            // Before the first screen too: the level browser scores its cards with it.
            await _deviceProfiles.Load(cancellation);

            _playerService.InitGame();

            // After InitGame, so a skin's own shapes have a registry to become meshes in; before Boot, so the
            // first avatar already wears it. Only the selection and the one worn file are read.
            await _skins.LoadActive(cancellation);

            _gameData.RootEnabled = true;
            // The command line only picks the first screen; that screen resolves the level and autoplay
            // itself. An argument naming nothing bootable resolves to null and the ordinary boot key applies.
            _scopeManager.Boot(_launchArgs.BootScopeKey);
            LoadFallbacksAfterFirstScreenAsync(cancellation).Forget();

            // On every launch while the newer files are still there - the mode is never persisted,
            // so neither is the answer. It opens over whatever screen booted.
            _savesFlow.AskAtStartupAsync(cancellation).Forget();

            // After both loads, over the screen that booted: a pull is applied live, like a profile import.
            // Achievements derive from what the cloud left, with Steam's record already reachable.
            await steam;
            StartLateAsync().Forget();
        }

        /// <summary> Loads the CJK fallbacks once the first screen is up; a no-op for a CJK reader,
        /// whose boot already waited for them. </summary>
        private async UniTaskVoid LoadFallbacksAfterFirstScreenAsync(CancellationToken cancellation)
        {
            try
            {
                await UniTask.DelayFrame(FramesBeforeFallbackLoad, PlayerLoopTiming.PostLateUpdate, cancellation);
                await _uiFonts.LoadAsync(cancellation);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async UniTaskVoid StartLateAsync()
        {
            await _cloud.ReconcileAsync();
            await _achievements.StartAsync();
        }

        public void Dispose()
        {
            _disposables.Dispose();
            EnhancedTouchSupport.Disable();

            _gameData.RootEnabled = false;
            _playerService.DisposeGame();
        }

        // Third check of "at least one active device" (SDK rule, controls UI): a hand-edited, copied or
        // older-build file would otherwise start a game that cannot move or reach the menu that fixes it.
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
        private async UniTask InitializeSteam()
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