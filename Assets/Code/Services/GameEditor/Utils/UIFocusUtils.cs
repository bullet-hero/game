using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Guards global keyboard shortcuts (Delete, Space, ...) that are bound as raw InputSystem
    /// actions and therefore fire regardless of UI Toolkit focus - without this, e.g. Delete-ing a
    /// character while renaming an object in a TextField also deletes the selected object/keyframe,
    /// and Space typed into a text field also toggles play/pause.
    /// </summary>
    public static class UIFocusUtils
    {
        /// <summary> True if the current UI Toolkit focus is inside a field that accepts raw
        /// keyboard text/character input - walks up from the focused element since focus on a
        /// composite field (Vector2Field, RectField, ...) actually lands on one of its inner
        /// sub-fields, not the composite field itself. </summary>
        public static bool IsEditingText(VisualElement root)
        {
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;

            while (focused != null)
            {
                switch (focused)
                {
                    case TextField:
                    case IntegerField:
                    case UnsignedIntegerField:
                    case FloatField:
                    case DoubleField:
                    case LongField:
                    case Vector2Field:
                    case Vector2IntField:
                    case Vector3Field:
                    case Vector3IntField:
                    case Vector4Field:
                    case RectField:
                    case RectIntField:
                    case BoundsField:
                    case BoundsIntField:
                        return true;
                }
                focused = focused.parent;
            }
            return false;
        }
    }
}
