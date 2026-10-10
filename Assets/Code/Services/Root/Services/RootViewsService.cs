using System;
using System.Collections.Generic;
using BH.Services.Root.Utils;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // The screen-independent half, done ONCE: views registered here have no owner, so ViewLayer.Dispose
    // (ClearOwner) never takes them down with a screen (Settings, the loading screen).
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

        // The CONTROL SURFACE is deliberately not registered here: it arrives and leaves with a screen's
        // layer, and resolved against the panel root it is always absent (the avatar loses input).
        public void Initialize()
        {
            _safeArea.Register(_panel?.Root);

            // The orientation class goes on the element both screen-host and overlay-host share.
            _orientation.Register(_panel?.Root);

            // Navigation too, and THIS element: the trap disables one host while the other holds focus.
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