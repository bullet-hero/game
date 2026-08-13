using System;
using System.Collections.Generic;
using BH.Services.Root.Utils;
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
        private readonly IReadOnlyList<View> _views;

        public RootChildService(UIDocument document,
            ViewManager viewManager, IReadOnlyList<View> views)
        {
            _document = document;
            _viewManager = viewManager;
            _views = views;
        }
        public void Initialize()
        {
            // Every screen's tree passes through here exactly once, which is why the clip fix is
            // applied from this service rather than repeated in each *Scope - see PanelClipFix.
            PanelClipFix.Apply(_document != null ? _document.rootVisualElement : null);

            foreach (var view in _views)
                _viewManager.RegisterView(view);
        }
        public void Dispose()
        {
            _viewManager.Clear();
            if (_document)
                Object.Destroy(_document.gameObject);
        }
    }
}