using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    /// <summary> Resolved shares of the editor's panel frame, one per element EditorPanelsService sizes. Each
    /// pair sums to 100 in its flex container and is applied as a <c>flex-grow</c> ratio, not a percentage.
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

    // Applied as flex-grow ratios, never as width/height percentages: two flex levels deep a
    // percentage stops resolving and the timelines silently draw nothing. The frame's nesting, the
    // left-share rescale and the timeline strip: Docs/Editor/PANELS.md.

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
