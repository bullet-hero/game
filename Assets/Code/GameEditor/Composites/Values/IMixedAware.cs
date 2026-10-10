using BH.GameEditor.Composites.Fields;

namespace BH.GameEditor.Composites.Values
{
    // NOT a member of IValueView<T> (shape copied from IThemeRefAware): generic track bases reach it through
    // `is`, and a view with nothing mixed does not implement it. A mask, not a bool: Bind() supplies the
    // agreeing baseline.

    /// <summary> A value editor that can show "the selected targets disagree here", per sub-field. </summary>
    public interface IMixedAware
    {
        /// <summary>
        /// Marks sub-fields as mixed. <see cref="ValueMixedMask.None"/> clears every mark: send it when the
        /// targets agree again, or a stale dash outlives the selection.
        /// </summary>
        void SetMixed(ValueMixedMask mask);
    }
}
