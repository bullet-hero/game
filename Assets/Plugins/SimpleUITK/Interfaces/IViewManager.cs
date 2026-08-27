using System;

namespace SimpleUITK.Interfaces
{
    public interface IViewManager
    {
        // The registration pair is on the interface because ViewLayer is what calls it, and a layer
        // must not need the concrete manager to do its one job.
        public void RegisterView(View view, object owner = null);
        public void ClearOwner(object owner);

        public bool IsVisible<TView>() where TView : View => IsVisible(typeof(TView));
        public bool IsVisible(Type viewType);

        public TView Show<TView>() where TView : View;
        public View Show(Type viewType);

        public TView Hide<TView>() where TView : View;
        public View Hide(Type viewType);

        public void UpdateMode<TView>(ManagedMode mode) where TView : View;
        public void UpdateMode(Type viewType, ManagedMode mode);

        public void BackUntil<TView>(bool include = false)
            where TView : View => BackUntil(typeof(TView), include);

        public void BackUntil(Type viewType, bool include = false);

        public void Back();
        public void HideAll();
    }
}