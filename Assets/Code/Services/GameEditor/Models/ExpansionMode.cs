using BH.SDK.Models.Enums.Settings;

namespace BH.Services.GameEditor.Models
{
    // THE ENUM ITSELF MOVED INTO THE SDK (BH.SDK.Models.Enums.Settings.ExpansionMode) once two
    // settings started spelling a STARTING rung in settings.json - a serialized member may not be
    // typed by a consumer's enum. What stayed here is the cycle, which is how a BUTTON behaves
    // rather than what a file stores, and which is therefore nobody's business but this screen's.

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