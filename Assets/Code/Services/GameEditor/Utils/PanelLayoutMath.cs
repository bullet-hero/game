using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    /// <summary>
    /// Resolved shares of the editor's panel frame - one value per element EditorPanelsService
    /// sizes. Each pair sums to 100 within its own flex container, and is applied as a
    /// <c>flex-grow</c> ratio rather than a percentage (see the note below).
    /// </summary>
    public readonly struct PanelLayout
    {
        /// <summary> main-panel, against right-panel: everything left of the right panel. </summary>
        public readonly float MainWidth;
        /// <summary> top-panel, against bottom-panel: everything above the bottom panel. </summary>
        public readonly float TopHeight;
        /// <summary> left-panel, against container-panel. </summary>
        public readonly float LeftWidth;
        /// <summary> container-panel, against left-panel: what the preview gets. </summary>
        public readonly float ContainerWidth;
        /// <summary> right-panel, against main-panel. </summary>
        public readonly float RightWidth;
        /// <summary> bottom-panel, against top-panel. </summary>
        public readonly float BottomHeight;

        public PanelLayout(float mainWidth, float topHeight, float leftWidth,
            float containerWidth, float rightWidth, float bottomHeight)
        {
            MainWidth = mainWidth;
            TopHeight = topHeight;
            LeftWidth = leftWidth;
            ContainerWidth = containerWidth;
            RightWidth = rightWidth;
            BottomHeight = bottomHeight;
        }
    }

    // The nesting this math exists for: container is a row of [main-panel, right-panel], and
    // main-panel is a column of [top-panel, bottom-panel], with top-panel a row of [left-panel,
    // container-panel]. So the bottom panel is squeezed only by the right one and spans under the
    // left one, while the left one is squeezed by the bottom one - the opposite of the older flat
    // [left, container, right] row, where the bottom panel lived inside the middle column and was
    // squeezed from both sides.
    //
    // These numbers are applied as flex-grow RATIOS - every element in the frame is authored
    // flex-basis: 0 / min-width: 0 / min-height: 0 - and never as width/height percentages. That is
    // load-bearing, and it is exactly what the nesting above cost. A percentage resolves only
    // against a parent with a definite size in that axis; once bottom-panel sat two flex levels
    // deep, its height: 50% stopped resolving and fell back to content. The panel then measured its
    // own tab headers plus the 50px button row, which still leaves tab headers, buttons and even
    // the ScrollView's scrollbars perfectly visible - while the content viewport underneath them is
    // a couple of pixels tall, so every timeline drawer culls its entire viewport and draws
    // nothing. Nothing is logged; it just looks like the timelines stopped working. A flex-grow
    // ratio needs no definite parent and so cannot fail that way at any depth.
    //
    // The three authored settings (Left/Right/Bottom) are fractions of the WHOLE screen, so the
    // left panel's own share has to be rescaled: its ratio is against container-panel, not against
    // the screen. Bottom needs no such rescale - main-panel is full height either way.
    //
    // main-panel's third child is the fixed-height timeline strip (timeline-panel), sitting between
    // top-panel and bottom-panel. It is authored, never sized here: being a main-panel child is what
    // makes it span under the left panel and be squeezed only by the right one, exactly like the
    // bottom panel. Its height comes off the top before either ratio resolves, so both vertical shares
    // are really fractions of the screen minus the strip - a difference too small to author against.

    /// <summary>
    /// Turns "left/right/bottom take this percent of the screen" into the per-element flex-grow
    /// ratios the nested panel frame actually needs. A closed panel is passed as 0 by the caller.
    /// </summary>
    public static class PanelLayoutMath
    {
        public static PanelLayout Resolve(float leftPercent, float rightPercent, float bottomPercent)
        {
            leftPercent = math.clamp(leftPercent, 0f, 100f);
            rightPercent = math.clamp(rightPercent, 0f, 100f);
            bottomPercent = math.clamp(bottomPercent, 0f, 100f);

            var mainWidth = 100f - rightPercent;
            var topHeight = 100f - bottomPercent;

            // A right panel wide enough to leave nothing (or to leave less than the left panel
            // asks for) collapses the left panel into what remains instead of overflowing it.
            var leftWidth = mainWidth > 0f ? math.min(leftPercent * 100f / mainWidth, 100f) : 0f;

            return new PanelLayout(mainWidth, topHeight, leftWidth, 100f - leftWidth,
                rightPercent, bottomPercent);
        }
    }
}
