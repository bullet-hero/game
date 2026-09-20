namespace BH.Services.GameEditor.Utils
{
    // Result of one row of EditorInputRoles' table, kept as its own type because the viewport assigns
    // all three of these to a pointer entry at once and carries them for the gesture's whole life.
    // The rule that produces it - and the reasoning behind every branch of it - lives in
    // EditorInputRoles.ResolveViewportRoles; nothing here decides anything.

    /// <summary>
    /// Which of the viewport's three jobs one pointer press may do.
    /// </summary>
    public readonly struct ViewportPointerRoles
    {
        /// <summary>May move the camera.</summary>
        public readonly bool Pans;

        /// <summary>May hit-test and drag gizmos.</summary>
        public readonly bool Interacts;

        /// <summary>May select on release.</summary>
        public readonly bool Selects;

        /// <summary>Whether this press has any role at all - a press with none never becomes an entry.</summary>
        public bool Any => Pans || Interacts || Selects;

        public ViewportPointerRoles(bool pans, bool interacts, bool selects)
        {
            Pans = pans;
            Interacts = interacts;
            Selects = selects;
        }

        public static readonly ViewportPointerRoles All = new(true, true, true);
        public static readonly ViewportPointerRoles None = new(false, false, false);
    }
}
