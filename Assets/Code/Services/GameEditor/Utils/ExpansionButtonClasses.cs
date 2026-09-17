using BH.Services.GameEditor.Models;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // THREE STATES CANNOT RIDE ON `:checked`, which is a bool - so the fold button wears exactly one
    // of three classes instead, and EditorStyle.uss gives each its own background-image. Two views
    // draw the same button (the frame hierarchy's and the two object timelines'), which is the whole
    // reason the names live here rather than being spelled twice.
    //
    // THE CLASS REPORTS THE STATE, NOT THE NEXT ACTION - the contract the bool version carried, and
    // the reason it reported the default rather than "is anything folded anywhere". A button naming
    // the next of three steps names nothing an author can read back off the toolbar.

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
