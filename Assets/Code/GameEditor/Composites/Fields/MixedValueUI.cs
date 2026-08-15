using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Fields
{
    // Two mechanisms, and which one applies is decided by what the control IS, not by preference.
    // Anything deriving from BaseField<T> already has showMixedValue in the runtime UIElements
    // module (verified present in 6000.5.3f1: showMixedValue, IMixedValueSupport,
    // UpdateMixedValueContent, mixedValueString), so a text/number/toggle/dropdown/slider field
    // gets the built-in treatment. Everything hand-drawn - the colour wheel, the alignment grids,
    // a Button standing in for a resource picker, a Painter2D preview - has no such notion and
    // takes the project's own MixedClass plus, where it shows text, the dash.
    //
    // Ordering matters and is easy to get backwards: write the VALUE first and the flag second, in
    // the same refresh pass, and clear the flag explicitly when the targets agree again. A control
    // left flagged shows a dash over a perfectly good value for the rest of the session.
    //
    // No reflection and no IMixedValueSupport: that interface is not part of the public contract we
    // want to depend on, and every control here is reachable through its own concrete base.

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
