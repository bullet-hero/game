using BH.SDK.Models.Enums.Controls;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Controls
{
    // Screen fractions, y up, shared by the touch driver and the drawing view so a button cannot be visible
    // yet unpressable. Sizes use the SHORT axis (not height) so a thumb-sized control survives portrait;
    // landscape is unchanged to the bit (OnScreenLayoutTests). CONTROLS_HISTORY.md section 15

    /// <summary>
    /// Placement of the on-screen touch controls, in screen fractions.
    /// </summary>
    public static class OnScreenLayout
    {
        /// <summary>Gap between a control and the screen edge, as a fraction of the short axis.</summary>
        public const float Margin = 0.04f;

        /// <summary>The rect one control occupies, in screen fractions with (0, 0) bottom-left.</summary>
        public static Rect GetRect(ScreenAnchor anchor, float sizeFraction, Handedness handedness, float aspect)
        {
            var safeAspect = math.abs(aspect) > math.EPSILON ? aspect : 1f;

            // Height-fractions per short-axis-fraction. Exactly 1 above 1:1, so the whole landscape
            // range this ships for computes what it always did; below it, the height stops being the
            // axis a thumb is measured against.
            var shortAxis = math.min(1f, safeAspect);

            var height = math.saturate(sizeFraction) * shortAxis;
            var width = height / safeAspect;

            var marginY = Margin * shortAxis;
            var marginX = marginY / safeAspect;
            var resolved = Mirror(anchor, handedness);

            var x = HorizontalOf(resolved) switch
            {
                -1 => marginX,
                0 => 0.5f - width * 0.5f,
                _ => 1f - marginX - width,
            };
            var y = VerticalOf(resolved) switch
            {
                -1 => marginY,
                0 => 0.5f - height * 0.5f,
                _ => 1f - marginY - height,
            };

            return new Rect(x, y, width, height);
        }

        public static bool Contains(Rect rect, float2 screenFraction)
            => screenFraction.x >= rect.xMin && screenFraction.x <= rect.xMax
                                             && screenFraction.y >= rect.yMin && screenFraction.y <= rect.yMax;

        public static float2 Center(Rect rect) => new(rect.center.x, rect.center.y);

        // Deliberately NOT clamped: a clamp would move what is drawn away from what the driver measures.

        /// <summary>The same rect moved to sit centred on a point, in screen fractions.</summary>
        public static Rect CenterOn(Rect rect, float2 center)
            => new(center.x - rect.width * 0.5f, center.y - rect.height * 0.5f, rect.width, rect.height);

        /// <summary>Mirrors an anchor for a left-handed layout. Centre columns are unaffected.</summary>
        public static ScreenAnchor Mirror(ScreenAnchor anchor, Handedness handedness)
        {
            if (handedness == Handedness.Right) return anchor;

            return anchor switch
            {
                ScreenAnchor.BottomLeft => ScreenAnchor.BottomRight,
                ScreenAnchor.BottomRight => ScreenAnchor.BottomLeft,
                ScreenAnchor.CenterLeft => ScreenAnchor.CenterRight,
                ScreenAnchor.CenterRight => ScreenAnchor.CenterLeft,
                ScreenAnchor.TopLeft => ScreenAnchor.TopRight,
                ScreenAnchor.TopRight => ScreenAnchor.TopLeft,
                _ => anchor,
            };
        }

        /// <summary>-1 left, 0 centre, 1 right.</summary>
        public static int HorizontalOf(ScreenAnchor anchor) => anchor switch
        {
            ScreenAnchor.BottomLeft or ScreenAnchor.CenterLeft or ScreenAnchor.TopLeft => -1,
            ScreenAnchor.BottomCenter or ScreenAnchor.Center or ScreenAnchor.TopCenter => 0,
            _ => 1,
        };

        /// <summary>-1 bottom, 0 centre, 1 top.</summary>
        public static int VerticalOf(ScreenAnchor anchor) => anchor switch
        {
            ScreenAnchor.BottomLeft or ScreenAnchor.BottomCenter or ScreenAnchor.BottomRight => -1,
            ScreenAnchor.CenterLeft or ScreenAnchor.Center or ScreenAnchor.CenterRight => 0,
            _ => 1,
        };
    }
}