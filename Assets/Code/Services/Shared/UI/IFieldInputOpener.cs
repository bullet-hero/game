using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // The one thing a view below Services.Root may ask of the input window; an interface because the window
    // lives ABOVE this assembly (the shape ISearchLimits has). The narrow half of PointerScrubService: a
    // PRESS is handled there, this serves a screen that focuses its own field in code.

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
