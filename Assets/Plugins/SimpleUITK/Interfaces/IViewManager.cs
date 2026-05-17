using System;

namespace SimpleUITK.Interfaces
{
    public interface IViewManager
    {
        public TView Show<TView>() where TView : View;
        public View Show(Type viewType);

        public TView Hide<TView>() where TView : View;
        public View Hide(Type viewType);
        
        public void UpdateMode<TView>(ViewManagedMode mode) where TView : View;
        public void UpdateMode(Type viewType, ViewManagedMode mode);
    }
}