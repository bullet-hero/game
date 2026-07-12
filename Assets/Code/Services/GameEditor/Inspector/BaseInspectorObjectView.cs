using System;
using BH.SDK.Models.Objects;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public abstract class BaseInspectorObjectView<TObject> : View where TObject : RectObject
    {
        public TObject Object { get; private set; }

        public bool IsBind => Object != null;

        protected BaseInspectorObjectView(VisualElement root) : base(root)
        {
            
        }

        public void Bind(TObject obj)
        {
            if (IsBind) return;
            Object = obj;
            BindImpl();
        }
        public void Unbind()
        {
            if (!IsBind) return;
            UnbindImpl();
            Object = null;
        }

        protected abstract void BindImpl();
        protected abstract void UnbindImpl();
    }
}