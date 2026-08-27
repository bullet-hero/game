using System;
using System.Runtime.CompilerServices;
using SimpleUITK.Interfaces;
using UnityEngine.UIElements;

namespace SimpleUITK
{
    public class View : IDisposable
    {
        public VisualElement Root { get; }
        public IViewManager Manager { get; internal set; }
        public ManagedMode ManagedMode { get; internal set; }
        public bool Initialized { get; internal set; }

        // Who registered this view, so a manager shared by several lifetimes can drop one of them
        // without touching the others - see ViewLayer. Null means "belongs to whoever owns the
        // manager itself" and is the state every view registered without an owner stays in.

        /// <summary> The object that registered this view, or null. </summary>
        public object Owner { get; internal set; }

        public bool IsManaged => Manager != null;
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
            if (Initialized) return;
            Initialized = true;
            InitializeImpl();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose()
        {
            if (!Initialized) return;
            Initialized = false;
            DisposeImpl();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void InitializeManaged()
        {
            InitializeImpl();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void DisposeManaged()
        {
            DisposeImpl();
        }

        protected virtual void InitializeImpl() // do not call it directly
        {
        }

        protected virtual void DisposeImpl() // do not call it directly
        {
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetManagedMode(ManagedMode mode)
        {
            if (IsManaged)
                Manager.UpdateMode(ViewType, mode);
            else ManagedMode = mode;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetVisible(bool visible)
        {
            if (visible) Show();
            else Hide();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Show()
        {
            if (IsManaged)
                Manager.Show(ViewType);
            else ShowImpl();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Hide()
        {
            if (IsManaged)
                Manager.Hide(ViewType);
            else HideImpl();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ShowManaged() => ShowImpl();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void HideManaged() => HideImpl();

        protected virtual void ShowImpl() // do not call it directly
        {
            Root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        }

        protected virtual void HideImpl() // do not call it directly
        {
            Root.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
        }
    }
}