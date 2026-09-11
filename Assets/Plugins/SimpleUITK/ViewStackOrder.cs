namespace SimpleUITK
{
    // SIBLING ORDER IS THE ONLY Z-ORDER UI TOOLKIT HAS, and `View.Attach` cannot preserve it on its
    // own: it restores the index a view left from, clamped to the current child count, and that index
    // stops meaning anything once other siblings have come and gone. A modal declared after three
    // screens could therefore re-enter the tree underneath one of them and open invisibly behind it.
    //
    // A VIEW STATES WHERE IT BELONGS INSTEAD OF REMEMBERING IT, and both ends are needed rather than
    // one: `Back` alone fails when the modal is shown after the screen (the screen is not re-sorted
    // by somebody else's show), `Front` alone fails when a screen is shown while a modal is already
    // open. Declaring both ends makes the stack independent of the order the two were shown in.

    /// <summary> Where a view puts itself among its siblings when shown. </summary>
    public enum ViewStackOrder
    {
        /// <summary> Wherever it already was - the default, and right for anything that is not a
        /// sibling of something it must cover or stay under. </summary>
        Keep = 0,

        /// <summary> Behind every sibling: a base screen, so every modal declared beside it draws
        /// over it. </summary>
        Back = 1,

        /// <summary> In front of every sibling: a modal that must cover the screens it sits
        /// beside. </summary>
        Front = 2,
    }
}
