using System;

namespace SimpleUITK.Interfaces
{
    public interface IViewManager
    {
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