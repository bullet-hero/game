using Unity.Mathematics;

namespace BH.Services.Shared.Utils
{
    // Where a popup of a known size may sit so that all of it stays on screen. Pure, and separate
    // from the view drawing it, for the reason PanelLayoutMath is: UI Toolkit resolves layout only
    // for an element on a live panel, so arithmetic written inside a VisualElement cannot be
    // covered in EditMode at all.
    //
    // The popup FLIPS to the other side of the anchor rather than sliding back inside the edge.
    // Sliding leaves the popup under the cursor, so the item that happens to land there is one
    // twitch away from being invoked by the same press that opened it - the direction every desktop
    // menu flips for. Sliding is still the fallback for a popup too large to fit either way, since a
    // clipped popup with its first item reachable beats one whose top is off screen.
    //
    // It lives in Services.Shared rather than beside its first caller because a second one arrived:
    // Services.GameEditor's ContextMenuView and Services.Root's HintTooltipView both anchor a popup
    // to a point, and Root sits BELOW GameEditor - the editor could never have lent it downwards.

    /// <summary> Places a popup next to the anchor that opened it, wholly inside the panel. </summary>
    public static class AnchoredPopupLayoutMath
    {
        /// <summary>
        /// Top-left corner for a popup of <paramref name="popupSize"/> opened at
        /// <paramref name="anchorPosition"/> inside a panel of <paramref name="panelSize"/>.
        /// </summary>
        public static float2 Resolve(float2 anchorPosition, float2 popupSize, float2 panelSize)
        {
            return new float2(
                ResolveAxis(anchorPosition.x, popupSize.x, panelSize.x),
                ResolveAxis(anchorPosition.y, popupSize.y, panelSize.y));
        }

        private static float ResolveAxis(float anchor, float popup, float panel)
        {
            // Fits ahead of the anchor - the ordinary case, and the only one that needs no reasoning.
            if (anchor + popup <= panel) return math.max(anchor, 0f);

            // Doesn't fit ahead: flip to the other side of the anchor, if the popup fits there.
            var flipped = anchor - popup;
            if (flipped >= 0f) return flipped;

            // Fits neither way: pin to whichever edge keeps the most of it visible, never past 0.
            return math.max(panel - popup, 0f);
        }
    }
}
