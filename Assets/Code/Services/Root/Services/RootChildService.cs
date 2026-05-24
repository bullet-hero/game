using System;
using System.Collections.Generic;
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