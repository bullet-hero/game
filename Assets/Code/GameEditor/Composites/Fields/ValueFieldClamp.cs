using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Fields
{
    // For the `*ValueView` family, which edits a template's named FloatFields and cannot use BoundedFieldRow:
    // the same clamp funnel. Kept out of ValueClampReporter so that type stays free of UIElements and
    // testable.

    /// <summary> Clamp-on-commit helper for a template-owned `FloatField`. </summary>
    public static class ValueFieldClamp
    {
        /// <summary>
        /// Clamps the field's current value into <paramref name="range"/>, writes the result back
        /// without notifying, and returns it.
        /// </summary>
        public static float Apply(FloatField field, in ValueRange range, string fieldPath)
        {
            var clamped = ValueClampReporter.Apply(field.value, range, fieldPath);
            if (clamped != field.value) field.SetValueWithoutNotify(clamped);
            return clamped;
        }

        /// <summary> Same, for a whole-numbered field that a UXML template owns. </summary>
        public static int Apply(IntegerField field, in ValueRange range, string fieldPath)
        {
            var clamped = ValueClampReporter.ApplyInt(field.value, range, fieldPath);
            if (clamped != field.value) field.SetValueWithoutNotify(clamped);
            return clamped;
        }

        // A step or radius is a DISTANCE: never negative, never beyond the range's width (the SDK's
        // Step/Radius carry [FloatZero, MaxFloatValue]).
        public static ValueRange MagnitudeOf(in ValueRange range) =>
            range.IsBounded ? ValueRange.Of(0f, range.Span) : ValueRange.Of(0f, float.PositiveInfinity);

        // A UXML-owned field cannot be swapped for a BoundedFieldRow without editing the .uxml, so
        // the interval is shown on hover instead of in the label. The clamp is the part that
        // matters; the tooltip is what stops it from looking arbitrary when it fires.
        /// <summary> Shows the allowed interval on hover, since these views' labels come from UXML. </summary>
        public static void SetRangeTooltip(VisualElement field, in ValueRange range)
        {
            if (field == null) return;
            var described = range.Describe();
            if (!string.IsNullOrEmpty(described)) field.tooltip = described;
        }
    }
}
