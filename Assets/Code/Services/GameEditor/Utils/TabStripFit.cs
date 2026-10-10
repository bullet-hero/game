using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    // When a tab strip stops showing labels, as one pure decision (TabHeaderScroll's layout is out of
    // EditMode's reach). HYSTERESIS: compacting changes the width compared, so the remembered EXPANDED width
    // decides both directions, with slack on the way back (a caption must not blink at the resize edge).

    /// <summary> Decides whether a tab strip draws its icons alone. </summary>
    public static class TabStripFit
    {
        /// <summary> Extra room the frame must have beyond the expanded strip's own width before the
        /// labels come back, in panel points. </summary>
        public const float Slack = 12f;

        /// <summary> Whether the strip should draw icons alone, given the width it takes with its
        /// labels shown, the width it has to live in, and what it is doing now. Either width being
        /// unmeasured leaves the answer where it was - nothing is decided off a frame that has not
        /// been laid out yet. </summary>
        public static bool ShouldCompact(float expandedWidth, float availableWidth, bool isCompact)
        {
            if (float.IsNaN(expandedWidth) || expandedWidth <= 0f) return isCompact;
            if (float.IsNaN(availableWidth) || availableWidth <= 0f) return isCompact;

            return isCompact
                ? availableWidth < expandedWidth + Slack
                : availableWidth < expandedWidth;
        }

        /// <summary> Whether a newly measured expanded width should replace the remembered one. Only
        /// a measurement taken while the labels are actually shown describes the expanded strip -
        /// one taken in compact mode describes the icons. </summary>
        public static bool AcceptsMeasurement(float width, bool isCompact)
            => !isCompact && !float.IsNaN(width) && width > 0f && !Mathf.Approximately(width, 0f);
    }
}
