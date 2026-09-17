namespace BH.Services.GameEditor.Models
{
    // THREE RUNGS ON ONE BUTTON, and the middle one is the only one an author configures - it
    // resolves to UserSettings.GameEditor.Interface.ExpansionMask, while the two ends resolve to
    // every bit and to no bit whatever that mask says.
    //
    // The cycle keeps all three steps even when the configured mask is All or None and the middle
    // rung therefore lands on the same rows as a neighbour. A cycle that silently dropped a step
    // would make the button's behaviour depend on a setting two screens away, and an author counting
    // presses would be wrong without being told why.

    /// <summary> How much of a surface is unfolded before any per-node exception. </summary>
    public enum ExpansionMode : byte
    {
        /// <summary> Every kind of object unfolded. </summary>
        Expanded = 0,

        /// <summary> Only the kinds the author's own mask names. </summary>
        Partial = 1,

        /// <summary> Nothing unfolded. </summary>
        Collapsed = 2,
    }

    public static class ExpansionModeExtensions
    {
        /// <summary> The next rung the fold button steps to. Declared once, since two views press
        /// the same button. </summary>
        public static ExpansionMode Next(this ExpansionMode mode) => mode switch
        {
            ExpansionMode.Expanded => ExpansionMode.Partial,
            ExpansionMode.Partial => ExpansionMode.Collapsed,
            _ => ExpansionMode.Expanded,
        };
    }
}
