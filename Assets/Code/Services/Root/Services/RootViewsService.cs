using System;
using System.Collections.Generic;
using BH.Services.Root.Utils;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // The screen-independent half of what `RootChildService` used to do per screen, and it is done
    // ONCE because there is one panel now. The views registered here have no owner, which is what
    // keeps `ViewLayer.Dispose` (`ClearOwner`) from taking them down with a screen: Settings opened
    // from the pause menu is the same Settings the menu opens, and the loading screen has to survive
    // the very swap it exists to cover.
    public class RootViewsService : IInitializable, IDisposable
    {
        private readonly ScreenPanel _panel;
        private readonly ViewManager _viewManager;
        private readonly SafeAreaService _safeArea;
        private readonly OrientationService _orientation;
        private readonly UINavigationService _navigation;
        private readonly IReadOnlyList<View> _views;

        public RootViewsService(ScreenPanel panel, ViewManager viewManager,
            SafeAreaService safeArea, OrientationService orientation,
            UINavigationService navigation, IReadOnlyList<View> views)
        {
            _panel = panel;
            _viewManager = viewManager;
            _safeArea = safeArea;
            _orientation = orientation;
            _navigation = navigation;
            _views = views;
        }

        // The safe-area walk moved here and the CONTROL SURFACE deliberately did not. The walk is about
        // the panel - it descends from the root and every screen added into it is inherited. The
        // surface is about the screen: `ControlPointerGuard` looks for the one element the game is
        // played through, and that element arrives with a screen's layer and leaves with it. Resolved
        // once against the panel root it is always absent, which reads as "the pointer is over the UI"
        // everywhere and takes the avatar's input away entirely.
        public void Initialize()
        {
            _safeArea.Register(_panel?.Root);

            // The orientation class goes on the SAME element and for the same reason: it is the one
            // ancestor both `screen-host` and `overlay-host` share, so Settings, the loading screen,
            // the error window and the hint surfaces are covered by it as well as every screen. On
            // `screen-host` alone, none of those would ever see a portrait layout.
            _orientation.Register(_panel?.Root);

            // And the third, for the third form of the same reason. It also has to be THIS element
            // rather than `screen-host`: a modal in `overlay-host` is a navigation layer as much as
            // a screen is, and the trap has to be able to disable one host while the other holds
            // what is focused.
            _navigation.Register(_panel?.Root);

            foreach (var view in _views)
                _viewManager.RegisterView(view);
        }

        // Clear rather than ClearOwner: this runs when the app itself is going away, and by then
        // every screen has already dropped its own layer (`ScopeManager.Dispose` unloads the active
        // screen before this container tears down).
        public void Dispose()
        {
            _viewManager.Clear();
            _safeArea.Unregister(_panel?.Root);
            _orientation.Unregister(_panel?.Root);
            _navigation.Unregister(_panel?.Root);
        }
    }
}