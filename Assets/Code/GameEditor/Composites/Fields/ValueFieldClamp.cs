using UnityEngine.UIElements;

namespace BH.GameEditor.Composites.Fields
{
    // The `Composites/Values/*ValueView` family edits a polymorphic SDK value through a template's
    // named FloatFields, so it cannot use BoundedFieldRow (which builds its own controls). This is
    // the same clamp funnel for that shape: read the field, run it through ValueClampReporter, put
    // the result back. Kept out of ValueClampReporter itself so that type stays free of
    // UnityEngine.UIElements and therefore testable outside a live panel.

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

        // A step or a radius is a DISTANCE inside the range, not a point in it: it is never
        // negative, and it can never usefully exceed the range's own width. Deriving it here keeps
        // every view from restating the same two lines - and matches the SDK, where Step/Radius
        // carry [FloatZero, MaxFloatValue] rather than the value range their siblings carry.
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
