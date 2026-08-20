using System;
using System.Collections.Generic;
using BH.Services.Root.Utils;
using BH.Services.Shared.Controls;
using SimpleUITK;
using UnityEngine.UIElements;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace BH.Services.Root.Services
{
    public class RootChildService : IInitializable, IDisposable
    {
        private readonly ScreenPanel _panel;
        private readonly ViewManager _viewManager;
        private readonly ControlService _controls;
        private readonly SafeAreaService _safeArea;
        private readonly IReadOnlyList<View> _views;

        public RootChildService(ScreenPanel panel, ViewManager viewManager,
            ControlService controls, SafeAreaService safeArea, IReadOnlyList<View> views)
        {
            _panel = panel;
            _viewManager = viewManager;
            _controls = controls;
            _safeArea = safeArea;
            _views = views;
        }
        public void Initialize()
        {
            var root = _panel?.Root;

            // The control core is handed the screen root from here because it needs to know what a
            // pointer is over, and this is the one place that knows which screen is up - every screen's
            // tree passes through this service exactly once.
            _controls.SetUiRoot(root);

            // Every screen is inset from here rather than per scope, so that a new screen cannot be
            // written without one - the whole point of the root padding (see SafeAreaService).
            _safeArea.Register(root);

            foreach (var view in _views)
                _viewManager.RegisterView(view);
        }
        // Every view's teardown here touches its own VisualElements, so this must run while the
        // screen's tree is still alive. What keeps it that way is `ScopeManager.Dispose` unloading
        // the active screen rather than waiting for Unity to destroy its GameObject - see the note
        // on that method.
        public void Dispose()
        {
            _viewManager.Clear();
            _controls.ClearUiRoot(_panel?.Root);
            _safeArea.Unregister(_panel?.Root);

            if (_panel != null && _panel.Renderer)
                Object.Destroy(_panel.Renderer.gameObject);
        }
    }
}