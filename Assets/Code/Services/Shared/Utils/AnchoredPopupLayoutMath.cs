using Unity.Mathematics;

namespace BH.Services.Shared.Utils
{
    // Where a popup of a known size stays on screen. Pure (layout resolves only on a live panel). It FLIPS to
    // the other side of the anchor, not slides: a slid popup sits under the cursor, one twitch from invoking
    // an item. Sliding is the fallback for a popup too large either way.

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
