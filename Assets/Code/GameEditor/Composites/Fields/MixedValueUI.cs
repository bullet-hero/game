using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Fields
{
    // Two mechanisms by what the control IS: BaseField<T> has the built-in showMixedValue; hand-drawn
    // controls take MixedClass plus the dash. Write the VALUE first and the flag second in one pass, and
    // clear the flag when the targets agree again.

    public static class MixedValueUI
    {
        /// <summary> Project-owned marker for controls UIElements has no mixed state for. Styled in EditorStyle.uss. </summary>
        public const string MixedClass = "mixed-value";

        /// <summary> What a mixed field shows instead of a value. </summary>
        public const string Dash = "—";

        public static void Set<TValue>(BaseField<TValue> field, bool mixed)
        {
            if (field == null) return;
            field.showMixedValue = mixed;
        }

        /// <summary> Writes the value and the flag in the one correct order. </summary>
        public static void Write<TValue>(BaseField<TValue> field, bool mixed, TValue value)
        {
            if (field == null) return;
            field.SetValueWithoutNotify(value);
            field.showMixedValue = mixed;
        }

        /// <summary>
        /// A Button standing in for a value - the resource pickers (Parent/Shape/Texture/Font/
        /// Effect/Prefab/Theme/Collider/Audio) all work this way.
        /// </summary>
        public static void Write(Button button, bool mixed, string text)
        {
            if (button == null) return;
            button.text = mixed ? Dash : text;
            Set(button, mixed);
        }

        /// <summary> Class only, for hand-drawn controls with nothing to write a dash into. </summary>
        public static void Set(VisualElement element, bool mixed)
        {
            if (element == null) return;
            element.EnableInClassList(MixedClass, mixed);
        }
    }
}
