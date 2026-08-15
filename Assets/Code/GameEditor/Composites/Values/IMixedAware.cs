using BH.GameEditor.Composites.Fields;

namespace BH.GameEditor.Composites.Values
{
    // Deliberately NOT a member of IValueView<T>, and the shape is copied from IThemeRefAware next
    // door for the same reasons: a generic track base does not know its concrete TValueViewImpl and
    // reaches this through an `is` test rather than a widened interface, a view that has no mixed
    // state to show simply does not implement it, and IValueView<T> stays the minimal Bind/Unbind/
    // ValueChanged contract its own doc comment is proud of.
    //
    // Why a mask and not a bool: Bind() still supplies the baseline for the components that DO
    // agree. Three positions sharing X and differing in Y must read as "8" beside a dash, and a
    // single bool throws that away.

    /// <summary> A value editor that can show "the selected targets disagree here", per sub-field. </summary>
    public interface IMixedAware
    {
        /// <summary>
        /// Marks individual sub-fields as mixed. <see cref="ValueMixedMask.None"/> clears every
        /// mark - callers must send it when the targets agree again, or a stale dash outlives the
        /// selection that caused it.
        /// </summary>
        void SetMixed(ValueMixedMask mask);
    }
}
