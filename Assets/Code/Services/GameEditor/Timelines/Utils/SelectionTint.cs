using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // A tinted item shows selection by drawing its own colour INVERTED (an inline tint beats `:checked`). A
    // plain inversion fails silently near mid grey, so a narrow band there goes to the far end. Always
    // opaque, as ResolveTint draws every item (TimelineOcclusion needs a covering item to hide the rest).

    /// <summary> The colour a selected timeline item draws in, given the one it was authored with. </summary>
    public static class SelectionTint
    {
        /// <summary> How close to mid grey a colour has to be before inverting it would return
        /// something indistinguishable from where it started. </summary>
        public const float FlatBand = 0.08f;

        /// <summary> Rec. 601 luma weights - what "how light is this" means here. The same
        /// weighting UI Toolkit's own contrast decisions use, and the reason a saturated blue is
        /// treated as dark while a yellow of the same value is not. </summary>
        private const float RedLuma = 0.299f;

        private const float GreenLuma = 0.587f;
        private const float BlueLuma = 0.114f;

        /// <summary> Inverts <paramref name="color"/>, always opaque - and sends a colour too
        /// close to mid grey to the opposite end of the ramp instead, since inverting that one
        /// changes nothing a reader can see. </summary>
        public static Color Invert(Color color)
        {
            var luma = Luma(color);

            if (Mathf.Abs(luma - 0.5f) < FlatBand)
            {
                // Away from where it started: a hair above the middle goes black, below goes white, and the
                // exact middle goes white (more legible on the dark timeline).
                var value = luma > 0.5f ? 0f : 1f;
                return new Color(value, value, value, 1f);
            }

            return new Color(1f - color.r, 1f - color.g, 1f - color.b, 1f);
        }

        private static float Luma(Color color)
            => RedLuma * color.r + GreenLuma * color.g + BlueLuma * color.b;
    }
}