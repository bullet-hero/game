using BH.SDK.Models.Enums.Settings;
using BH.Services.GameEditor.Models;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // Three states cannot ride on `:checked`: the fold button wears one of three classes and EditorStyle.uss
    // turns the glyph on the child `.collapse-cycle__icon` (rotating the button would turn its plate and
    // focus ring). The class reports the STATE, not the next action.

    /// <summary> What the fold button wears to say which rung it is on. </summary>
    public static class ExpansionButtonClasses
    {
        public const string Expanded = "collapse--expanded";
        public const string Partial = "collapse--partial";
        public const string Collapsed = "collapse--collapsed";

        /// <summary> Puts exactly one of the three on the button. Null-tolerant, since a tab may
        /// author no fold button at all. </summary>
        public static void Apply(VisualElement button, ExpansionMode mode)
        {
            if (button == null) return;

            button.RemoveFromClassList(Expanded);
            button.RemoveFromClassList(Partial);
            button.RemoveFromClassList(Collapsed);

            button.AddToClassList(ClassOf(mode));
        }

        public static string ClassOf(ExpansionMode mode) => mode switch
        {
            ExpansionMode.Expanded => Expanded,
            ExpansionMode.Partial => Partial,
            _ => Collapsed,
        };
    }
}
