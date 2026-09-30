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

            // THE START MENU IS SHOWN FIRST EVEN WHEN A LEVEL WAS NAMED, and that is what makes Back
            // work: the browser is a screen the player is dropped INTO, not one they were teleported
            // to, so leaving it has to land somewhere. The browser itself is what turns `--level` into
            // a level - it is the thing that scans the sources - so all that happens here is opening it.
            var launchedSomewhere = _launchArgs.HasPendingLevel;
            if (_launchArgs.HasPendingLevel) _viewManager.Show<LevelsView>();

            // BACK TO OPTIONS FROM A RUN: the level screen again, over the browser for the same reason
            // the browser goes over the start menu - Back has to land somewhere. LevelView consumes
            // the request and seeds its controls from the run's PlayerInfo. A request whose level
            // is gone is dropped here rather than left to reopen some later visit.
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

        // QUICK SETUP FIRST, THEN THE TUTORIAL, and never both at once: two modals stacked on a first
        // launch is a wall, and the order is the order a player needs them in - how the game runs
        // and steers decides what the tutorial feels like. Quick Setup is shown once, on the session
        // that wrote the settings file; the tutorial offer keeps its own rule below.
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

        // THE OFFER IS ASKED ONCE A SESSION and remembered only when ANSWERED NO or when the tutorial is
        // finished (the sandbox writes that half). A yes leaves the flag unset on purpose: a player who
        // leaves the sandbox before the last step is offered it again on the next launch, and the
        // sandbox opens on its Tutorial tab for exactly as long as the flag is unset.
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