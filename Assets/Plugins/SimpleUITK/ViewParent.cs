using System.Collections.Generic;
using UnityEngine.UIElements;

namespace SimpleUITK
{
    public class ViewParent : View
    {
        private readonly List<View> _children;
        
        public ViewParent(VisualElement root) : base(root)
        {
            _children = new List<View>();
        }
        public ViewParent(VisualElement root, int childrenCapacity) : base(root)
        {
            _children = new List<View>(childrenCapacity);
        }
        public ViewParent(VisualElement root, ManagedMode managedMode) : base(root, managedMode)
        {
            _children = new List<View>();
        }
        public ViewParent(VisualElement root, ManagedMode managedMode, int childrenCapacity) : base(root, managedMode)
        {
            _children = new List<View>(childrenCapacity);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            foreach (var child in _children)
                child.Initialize();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            ClearChildren();
        }

        public bool AddChild(View viewUnmanaged)
        {
            if (viewUnmanaged.IsManaged)
                return false;
            
            _children.Add(viewUnmanaged);
            if (Initialized)
                viewUnmanaged.Initialize();
            return true;
        }
        public void ClearChildren()
        {
            foreach (var child in _children)
                child.Dispose();
            _children.Clear();
        }
    }
}