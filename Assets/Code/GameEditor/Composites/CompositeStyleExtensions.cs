using UnityEngine.UIElements;

namespace BH.GameEditor.Composites
{
    public static class CompositeStyleExtensions
    {
        // Mirrors the inline style every UXML-authored "dropdown1" field carries alongside the
        // class (see Values/Vector2ValueView.uxml) - the class alone doesn't stretch width, so any
        // DropdownField built directly in C# (no UXML template) needs this applied explicitly.
        public static void StretchWidth(this VisualElement element)
        {
            element.style.flexGrow = 1;
            element.style.width = Length.Percent(100);
            element.style.marginTop = 0;
            element.style.marginRight = 0;
            element.style.marginBottom = 0;
            element.style.marginLeft = 0;
        }
    }
}
