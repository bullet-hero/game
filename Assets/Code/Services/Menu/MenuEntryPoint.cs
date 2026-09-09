using BH.Core.Utils;
using BH.Services.Menu.Views;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Shared.Progress;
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

        public MenuEntryPoint(ViewManager viewManager, Camera camera, LoadingScreenService loading,
            LaunchArgsService launchArgs)
        {
            _viewManager = viewManager;
            _camera = camera;
            _loading = loading;
            _launchArgs = launchArgs;
        }

        public void Start()
        {
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
            _viewManager.Show<StartMenuView>();

            // THE START MENU IS SHOWN FIRST EVEN WHEN A LEVEL WAS NAMED, and that is what makes Back
            // work: the browser is a screen the player is dropped INTO, not one they were teleported
            // to, so leaving it has to land somewhere. The browser itself is what turns `--level` into
            // a level - it is the thing that scans the sources - so all that happens here is opening it.
            if (_launchArgs.HasPendingLevel) _viewManager.Show<LevelsView>();

            // LAST, because settings is an overlay rather than a screen: it goes over whatever the
            // menu has just put up - the start menu, or the browser a `--level` asked for - and
            // closing it lands there instead of on nothing.
            if (_launchArgs.TryTakeSettings(out var tab))
            {
                var settings = _viewManager.Show<SettingsView>();
                if (tab.HasValue) settings.SelectTab(tab.Value);
            }

            // The menu loads nothing, so it closes the swap's loading screen the moment it is up - the
            // app's own boot goes through here too (`RootEntryPoint.Boot` -> `ScopeManager.Load`).
            _loading.EndScreenLoad();
        }
    }
}