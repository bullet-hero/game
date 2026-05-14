using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace UI.Base
{
    public abstract class BaseBinder<T> : MonoBehaviour where T : VisualElement
    {
        [field: SerializeField] public UIDocument Document { get; private set; }
        [field: SerializeField] public string DocumentName { get; private set; }
        [field: SerializeField] public bool QueryAll { get; private set; }

        private void OnValidate()
        {
            if (!Document)
                Document = GetComponentInChildren<UIDocument>();
        }

        private void OnEnable()
        {
            if (!Document) return;
            var root = Document.rootVisualElement;
            if (root == null) return;
            
            var elementName = string.IsNullOrEmpty(DocumentName) ? null : DocumentName;
            if (QueryAll)
            {
                var elements = root.Query<T>(elementName);
                elements.ForEach(element =>
                {
                    Bind(element);
                    if (element is IVisualElementInitialize elementInitialize)
                        elementInitialize.Initialize();
                });
            }
            else
            {
                var element = root.Q<T>(elementName);
                if (element == null) return;
            
                Bind(element);
                if (element is IVisualElementInitialize elementInitialize)
                    elementInitialize.Initialize();
            }
        }
        private void OnDisable()
        {
            if (!Document) return;
            var root = Document.rootVisualElement;
            if (root == null) return;
            
            var elementName = string.IsNullOrEmpty(DocumentName) ? null : DocumentName;
            if (QueryAll)
            {
                var elements = root.Query<T>(elementName);
                elements.ForEach(element =>
                {
                    if (element is IVisualElementDispose elementInitialize)
                        elementInitialize.Dispose();
                });
            }
            else
            {
                var element = root.Q<T>(elementName);
                if (element == null) return;
            
                if (element is IVisualElementDispose elementInitialize)
                    elementInitialize.Dispose();
            }
        }

        protected abstract void Bind(T element);
    }
}