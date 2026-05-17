using System;
using SimpleUITK.Interfaces;
using UnityEngine.UIElements;

namespace SimpleUITK
{
    public class View : IDisposable
    {
        public VisualElement Root { get; }
        public IViewManager Manager { get; internal set; }
        public ViewManagedMode ManagedMode { get; internal set; }
        
        public bool IsOwned => Manager != null;
        public bool IsVisible => Root.style.display == DisplayStyle.Flex;
        public Type ViewType => GetType().UnderlyingSystemType;

        public View(VisualElement root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Manager = null;
            ManagedMode = ViewManagedMode.InStackFront;
        }
        public View(VisualElement root, ViewManagedMode managedMode)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Manager = null;
            ManagedMode = managedMode;
        }

        public void Initialize()
        {
            InitializeImpl();
        }
        public void Dispose()
        {
            if (IsVisible) Hide();
            DisposeImpl();
        }

        public virtual void InitializeImpl()
        {
            
        }
        public virtual void DisposeImpl()
        {
            
        }
        
        public void SetManagedMode(ViewManagedMode mode)
        {
            if (IsOwned)
                Manager.UpdateMode(ViewType, mode);
            else ManagedMode = mode;
        }
        
        public void SetVisible(bool visible)
        {
            if (visible) Show();
            else Hide();
        }
        public void Show()
        {
            if (IsOwned)
                Manager.Show(ViewType);
            else ShowForce();
        }
        public void Hide()
        {
            if (IsOwned)
                Manager.Hide(ViewType);
            else HideForce();
        }
        
        public void SetVisibleForce(bool visible)
        {
            if (visible) ShowForce();
            else HideForce();
        }
        public virtual void ShowForce()
        {
            Root.style.display = DisplayStyle.Flex;
        }
        public virtual void HideForce()
        {
            Root.style.display = DisplayStyle.None;
        }
    }
}