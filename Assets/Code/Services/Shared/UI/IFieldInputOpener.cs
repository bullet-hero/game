using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // THE ONE THING A VIEW BELOW Services.Root MAY ASK OF THE INPUT WINDOW, and an interface rather
    // than a direct call for the ordinary reason: the window and the service that owns it live in
    // Services.Root, which sits ABOVE this assembly, so a shared view here could not name either.
    // One read-only interface declared down here and implemented up there inverts that with no
    // asmdef change - the same shape ISearchLimits and ILevelProgressSource already use.
    //
    // It is deliberately the narrow half of PointerScrubService rather than the whole of it: every
    // field reached by a PRESS is already handled inside that service and nothing needs to ask. What
    // needs asking is the other case - a screen that opens ready to be typed into and focuses its own
    // field in code, which on a phone is exactly the in-place editing the window exists to replace.

    /// <summary> Opens the on-phone input window on a field nothing pressed. </summary>
    public interface IFieldInputOpener
    {
        /// <summary>
        /// Opens the input window on <paramref name="field"/>. False when there is no window to open
        /// - on desktop, where a field is edited in place, and for an element that is not a field.
        /// The caller focuses the field itself on false, since that is a desktop behaviour rather
        /// than a fallback.
        /// </summary>
        bool TryOpenFor(VisualElement field);
    }
}
