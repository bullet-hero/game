using BH.SDK.Models.Enums.Settings;
using BH.Services.GameEditor.Models;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // THREE STATES CANNOT RIDE ON `:checked`, which is a bool - so the fold button wears exactly one
    // of three classes instead, and EditorStyle.uss turns and colours the glyph by it (one arrow,
    // rotated: up / a quarter turn left / upside down, over neutral, amber and blue). Two views
    // draw the same button (the frame hierarchy's and the two object timelines'), which is the whole
    // reason the names live here rather than being spelled twice.
    //
    // THE CLASS GOES ON THE BUTTON AND THE STYLE LANDS ON ITS CHILD (`.collapse-cycle__icon`, an
    // absolutely positioned element the uxml authors inside each button). That indirection is what
    // lets the rung be an ANGLE: `rotate` turns a whole element, so turning the button would swing
    // its plate and its focus ring with the arrow, and a background-image cannot be turned alone.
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
