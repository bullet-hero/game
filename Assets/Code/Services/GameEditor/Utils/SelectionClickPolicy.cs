namespace BH.Services.GameEditor.Utils
{
    // What one click on a selectable item does to the selection. It lives here rather than inside
    // each timeline/hierarchy view for the same reason ViewportPointerRoles does: a
    // PointerDownEvent cannot be constructed in an EditMode test, so a rule written inside a
    // VisualElement is untestable by construction - and this rule is now shared by six views (four
    // timelines, the frame hierarchy and the viewport) that must not drift apart.
    //
    // The input is ONE bool rather than "was Ctrl held", and that is the whole point: a mode entered
    // by long press makes a plain tap additive with no modifier at all, because a finger has no Ctrl
    // key. Collapsing "the mode applies right now OR Ctrl is down" happens once, in
    // MultiSelectModeService.AdditiveClick, so no view reads a keyboard modifier directly any more.
    //
    // What a click on an ALREADY-selected item does when not additive is deliberately NOT decided
    // here: the viewport and the events timeline toggle it off, the level timeline re-selects it,
    // and those are existing, separately-reasoned behaviours rather than an inconsistency to
    // flatten as a side effect of this feature.

    public enum SelectionClickAction
    {
        /// <summary>Drop whatever was selected and select this alone.</summary>
        Replace,

        /// <summary>Add this to the selection, or remove it if it was already in.</summary>
        Toggle,
    }

    public static class SelectionClickPolicy
    {
        public static SelectionClickAction Resolve(bool additive)
            => additive ? SelectionClickAction.Toggle : SelectionClickAction.Replace;
    }
}
