using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Menu.Views;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Tutorial;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Menu
{
    public class MenuEntryPoint : IStartable
    {
        private readonly ViewManager _viewManager;
        private readonly Camera _camera;
        private readonly LoadingScreenService _loading;
        private readonly LaunchArgsService _launchArgs;
        private readonly GameData _gameData;
        private readonly FileLoaderService _fileLoader;
        private readonly ScopeManager _scopeManager;
        private readonly TutorialOfferView _tutorialOffer;
        private readonly QuickSetupView _quickSetup;

        public MenuEntryPoint(ViewManager viewManager, Camera camera, LoadingScreenService loading,
            LaunchArgsService launchArgs, GameData gameData, FileLoaderService fileLoader,
            ScopeManager scopeManager, TutorialOfferView tutorialOffer, QuickSetupView quickSetup)
        {
            _viewManager = viewManager;
            _camera = camera;
            _loading = loading;
            _launchArgs = launchArgs;
            _gameData = gameData;
            _fileLoader = fileLoader;
            _scopeManager = scopeManager;
            _tutorialOffer = tutorialOffer;
            _quickSetup = quickSetup;
        }

        public void Start()
        {
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
            _viewManager.Show<StartMenuView>();

            // The start menu is shown first even when a level was named, so Back has somewhere to land; the
            // browser itself turns `--level` into a level.
            var launchedSomewhere = _launchArgs.HasPendingLevel;
            if (_launchArgs.HasPendingLevel) _viewManager.Show<LevelsView>();

            // Back to Options from a run: the level screen over the browser, so Back lands somewhere. A
            // request whose level is gone is dropped here rather than left to reopen on a later visit.
            if (_gameData.ReturnToLaunchOptions)
            {
                if (_gameData.MetaInfo.IsValid() && _gameData.PlayerInfo.Initialized)
                {
                    launchedSomewhere = true;
                    _viewManager.Show<LevelsView>();
                    _viewManager.Show<LevelView>();
                }
                else
                {
                    _gameData.TryTakeLaunchOptions(out _);
                    _gameData.ClearPlayerInfo();
                }
            }

            // LAST, because settings is an overlay rather than a screen: it goes over whatever the
            // menu has just put up - the start menu, or the browser a `--level` asked for - and
            // closing it lands there instead of on nothing.
            if (_launchArgs.TryTakeSettings(out var tab))
            {
                launchedSomewhere = true;
                var settings = _viewManager.Show<SettingsView>();
                if (tab.HasValue) settings.SelectTab(tab.Value);
            }

            // The menu loads nothing, so it closes the swap's loading screen the moment it is up - the
            // app's own boot goes through here too (`RootEntryPoint.Boot` -> `ScopeManager.Load`).
            _loading.EndScreenLoad();

            // A launch that already said where to go is not interrupted with a question.
            if (!launchedSomewhere) FirstLaunchAsync().Forget();
        }

        // Quick Setup first, then the tutorial, never both at once: two stacked modals on a first launch
        // are a wall, and how the game runs and steers decides what the tutorial feels like.
        private async UniTaskVoid FirstLaunchAsync()
        {
            if (_gameData.FirstLaunch && !_gameData.QuickSetupShown)
            {
                _gameData.QuickSetupShown = true;
                await _quickSetup.ShowAndWaitAsync();

                // Its Controls page can open the tutorial itself; the offer would then be asked over
                // a screen swap that already answered it.
                if (_gameData.TutorialRequested) return;
            }

            await OfferTutorialAsync();
        }

        // Asked once a session; remembered only on NO or when the tutorial is finished (the sandbox writes
        // that half). A yes leaves the flag unset, so leaving the sandbox early offers it again.
        private async UniTask OfferTutorialAsync()
        {
            if (_gameData.Settings.TutorialCompleted || _gameData.TutorialOfferShown) return;
            _gameData.TutorialOfferShown = true;

            if (await _tutorialOffer.AskAsync())
            {
                _scopeManager.Load(SandboxScopeKey);
                return;
            }

            _gameData.Settings.TutorialCompleted = true;
            try
            {
                await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                    _gameData.Settings);
                _gameData.SettingsChanged();
            }
            catch (System.Exception exception)
            {
                BHLogger.LogError($"Could not save the declined tutorial offer: {exception}");
            }
        }

        private const string SandboxScopeKey = "Sandbox";
    }
}