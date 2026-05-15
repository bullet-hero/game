using System;
using UnityEngine.UIElements;

namespace UI.Base
{
    public class UIView : IDisposable
    {
        public UIManager Manager { get; }
        public VisualElement Root { get; }
        
        public bool IsVisible => Root.style.display == DisplayStyle.Flex;

        public UIView(VisualElement root, UIManager manager, bool visibleOnStart = false)
        {
            Manager = manager;
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Construct(visibleOnStart);
        }

        private void Construct(bool visibleOnStart)
        {
            SetVisible(visibleOnStart);
            Initialize();
        }
        
        public virtual void Initialize() { }
        public virtual void Dispose() { }
        
        public void SetVisible(bool visible)
        {
            if (visible) Show();
            else Hide();
        }
        public virtual void Show()
        {
            Root.style.display = DisplayStyle.Flex;
        }
        public virtual void Hide()
        {
            Root.style.display = DisplayStyle.None;
        }
    }
}