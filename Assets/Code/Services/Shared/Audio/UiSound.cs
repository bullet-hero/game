namespace BH.Services.Shared.Audio
{
    // A closed list of ROLES, not a sound per button; a new role wants a reason, not a spare clip.
    // None of them vary: one clip per role, no random pick, no pitch jitter. Why: INTERFACE_SOUND.md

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
