using System;
using System.Collections.Generic;
using UnityEngine;

namespace UI.Base
{
    public class UIManager : MonoBehaviour
    {
        private readonly Dictionary<Type, UIView> _views = new();

        public void Register(UIView view, bool visible = false)
        {
            _views.Add(view.GetType(), view);
            view.Initialize();
            view.SetVisible(visible);
        }
        public void Unregister(UIView view)
        {
            view.Dispose();
            _views.Remove(view.GetType());
        }
        public void Clear()
        {
            _views.Clear();
        }

        private void Awake()
        {
            RegisterViews();
        }
        private void OnDestroy()
        {
            UnregisterViews();
            foreach (var view in _views.Values)
                view.Dispose();
            _views.Clear();
        }
        
        protected virtual void RegisterViews() { }
        protected virtual void UnregisterViews() { }
        
        public TView GetView<TView>() where TView : UIView => (TView)_views[typeof(TView)];
        public void Show<TView>() where TView : UIView => _views[typeof(TView)].Show();
        public void Hide<TView>() where TView : UIView => _views[typeof(TView)].Hide();
    }
}