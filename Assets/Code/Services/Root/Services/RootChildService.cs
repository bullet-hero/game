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
        private readonly UIDocument _document;
        private readonly ViewManager _viewManager;
        private readonly ControlService _controls;
        private readonly IReadOnlyList<View> _views;

        public RootChildService(UIDocument document,
            ViewManager viewManager, ControlService controls, IReadOnlyList<View> views)
        {
            _document = document;
            _viewManager = viewManager;
            _controls = controls;
            _views = views;
        }
        public void Initialize()
        {
            var root = _document != null ? _document.rootVisualElement : null;

            // Every screen's tree passes through here exactly once, which is why the clip fix is
            // applied from this service rather than repeated in each *Scope - see PanelClipFix. The
            // control core is handed the same root for the same reason: it needs to know what a pointer
            // is over, and this is the one place that knows which screen is up.
            PanelClipFix.Apply(root);
            _controls.SetUiRoot(root);

            foreach (var view in _views)
                _viewManager.RegisterView(view);
        }
        public void Dispose()
        {
            _viewManager.Clear();
            _controls.ClearUiRoot(_document != null ? _document.rootVisualElement : null);

            if (_document)
                Object.Destroy(_document.gameObject);
        }
    }
}