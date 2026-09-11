namespace BH.Services.Shared.Audio
{
    // A CLOSED LIST OF ROLES, NOT A SOUND PER BUTTON. The same decision Style.uss' --radius-* scale
    // makes: a rule picks the rung its ROLE sits on, and a literal beside one element is a bug
    // unless that element is genuinely off the scale. Eleven rungs is what the two Kenney sets can
    // fill with sounds that are dry and short enough to sit under an interface rather than on top
    // of it; a twelfth wants a reason, not a spare clip.
    //
    // NONE OF THESE VARY. One clip per role, no random pick out of the five clicks the library
    // ships, no pitch jitter - the sound accompanies a press the player already made and must not
    // become something they listen TO. A varied click is a click that draws attention to itself.

    /// <summary> What an interface sound says, independent of which clip says it. </summary>
    public enum UiSound : byte
    {
        /// <summary> An ordinary press: a button, a submit from a gamepad or the keyboard. </summary>
        Click = 0,

        /// <summary> The pointer arrived on something pressable. Nothing raises it: the router
        /// stopped listening for the pointer, and the catalog holds it silent. </summary>
        Hover = 1,

        /// <summary> Leaving: Escape, a Back button, a modal dismissed. </summary>
        Back = 2,

        /// <summary> A two-state control changed state - a toggle, a checkbox, a mode. </summary>
        Switch = 3,

        /// <summary> One of several was chosen - a tab, a row, a context-menu item. </summary>
        Select = 4,

        /// <summary> A modal or an overlay appeared. </summary>
        Open = 5,

        /// <summary> A modal or an overlay went away. </summary>
        Close = 6,

        /// <summary> Refused or failed - an error window, a busy slot already taken, a value the
        /// rules reject. The one role that was previously silent everywhere. </summary>
        Error = 7,

        /// <summary> Finished and succeeded - a save, an export, an import. </summary>
        Confirm = 8,

        /// <summary> A small step happened - undo, redo. The quietest thing in the set, because it
        /// is the one that repeats. </summary>
        Tick = 9,

        /// <summary> Something was removed. </summary>
        Drop = 10,
    }
}
