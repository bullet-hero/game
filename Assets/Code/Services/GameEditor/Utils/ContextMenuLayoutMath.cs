using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // Where a context menu of a known size may sit so that all of it stays on screen. Pure, and
    // separate from the view drawing it, for the reason PanelLayoutMath is: UI Toolkit resolves
    // layout only for an element on a live panel, so arithmetic written inside a VisualElement cannot
    // be covered in EditMode at all.
    //
    // The menu FLIPS to the other side of the press rather than sliding back inside the edge. Sliding
    // leaves the menu under the cursor, so the item that happens to land there is one twitch away from
    // being invoked by the same press that opened it - the direction every desktop menu flips for.
    // Sliding is still the fallback for a menu too large to fit either way, since a clipped menu with
    // its first item reachable beats one whose top is off screen.

    /// <summary> Places a context menu next to the press that opened it, wholly inside the panel. </summary>
    public static class ContextMenuLayoutMath
    {
        /// <summary>
        /// Top-left corner for a menu of <paramref name="menuSize"/> opened at
        /// <paramref name="pressPosition"/> inside a panel of <paramref name="panelSize"/>.
        /// </summary>
        public static float2 Resolve(float2 pressPosition, float2 menuSize, float2 panelSize)
        {
            return new float2(
                ResolveAxis(pressPosition.x, menuSize.x, panelSize.x),
                ResolveAxis(pressPosition.y, menuSize.y, panelSize.y));
        }

        private static float ResolveAxis(float press, float menu, float panel)
        {
            // Fits ahead of the press - the ordinary case, and the only one that needs no reasoning.
            if (press + menu <= panel) return math.max(press, 0f);

            // Doesn't fit ahead: flip to the other side of the press, if the menu fits there.
            var flipped = press - menu;
            if (flipped >= 0f) return flipped;

            // Fits neither way: pin to whichever edge keeps the most of it visible, never past 0.
            return math.max(panel - menu, 0f);
        }
    }
}
