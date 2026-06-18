using System;
using System.Runtime.CompilerServices;
using SimpleUITK.Interfaces;
using UnityEngine;
using UnityEngine.UIElements;

namespace SimpleUITK
{
    public class View : IDisposable
    {
        public VisualElement Root { get; }
        public IViewManager Manager { get; internal set; }
        public ManagedMode ManagedMode { get; internal set; }
        
        public bool IsOwned => Manager != null;
        public bool IsVisible => Root.style.display.value == DisplayStyle.Flex;
        public Type ViewType => GetType().UnderlyingSystemType;
        public string ViewName => GetType().Name;

        public View(VisualElement root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Manager = null;
            ManagedMode = ManagedMode.Window;
        }
        public View(VisualElement root, ManagedMode managedMode)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Manager = null;
            ManagedMode = managedMode;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Initialize()
        {
            InitializeImpl();
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose()
        {
            DisposeImpl();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void InitializeInternal() => InitializeImpl();
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void DisposeInternal() => DisposeImpl();
        
        protected virtual void InitializeImpl()
        {
            
        }
        protected virtual void DisposeImpl()
        {
            
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetManagedMode(ManagedMode mode)
        {
            if (IsOwned)
                Manager.UpdateMode(ViewType, mode);
            else ManagedMode = mode;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetVisible(bool visible)
        {
            if (visible) Show(); else Hide();
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Show()
        {
            if (IsOwned)
                Manager.Show(ViewType);
            else ShowImpl();
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Hide()
        {
            if (IsOwned)
                Manager.Hide(ViewType);
            else HideImpl();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ShowInternal() => ShowImpl();
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void HideInternal() => HideImpl();
        
        protected virtual void ShowImpl()
        {
            Root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        }
        protected virtual void HideImpl()
        {
            Root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
        }
    }
}