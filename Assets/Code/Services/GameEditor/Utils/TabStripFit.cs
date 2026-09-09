using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    // WHEN A TAB STRIP STOPS SHOWING ITS LABELS, as one pure decision so it can be tested without a
    // laid-out panel - which is the half of TabHeaderScroll an EditMode test has never been able to
    // reach (see TabHeaderScrollTests' header).
    //
    // THE HYSTERESIS IS THE WHOLE REASON THIS IS NOT ONE COMPARISON. Compacting CHANGES the width
    // being compared: hide the labels and the strip needs a third of what it did, so a rule reading
    // "does it fit right now" would immediately answer yes, expand, no longer fit, compact again,
    // and do it once per frame forever. So the width remembered is the EXPANDED one, measured while
    // the labels were shown, and it is what both directions are decided against - a strip goes back
    // to labels only when the frame is wide enough for the strip it was.
    //
    // The slack on the way back is not the same kind of number: it is there because a strip that
    // expands at exactly the width it needs sits one pixel of a resize drag away from compacting
    // again, and a caption blinking under the pointer reads as a defect whatever the arithmetic
    // says.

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
