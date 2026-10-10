using BH.SDK.Models.Enums.Settings;

namespace BH.Services.GameEditor.Models
{
    // The enum itself lives in the SDK (BH.SDK.Models.Enums.Settings.ExpansionMode): settings.json spells
    // a starting rung, and a serialized member may not use a consumer's enum. Only the cycle stays here.

    /// <summary> How the one fold button on each folding surface steps through the rungs. </summary>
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