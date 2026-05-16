using UnityEngine;
using UnityEngine.UIElements;

namespace UI
{
    [UxmlElement]
    public partial class ExampleElement : VisualElement
    {
        public ExampleElement()
        {
            // RegisterCallback<AttachToPanelEvent>(Debug.Log);
            // RegisterCallback<DetachFromPanelEvent>(Debug.Log);
            
            // RegisterCallback<MouseEnterEvent>(Debug.Log);
            // RegisterCallback<MouseLeaveEvent>(Debug.Log);
            // RegisterCallback<MouseDownEvent>(Debug.Log);
            // RegisterCallback<MouseUpEvent>(Debug.Log);
        }
    }
}
