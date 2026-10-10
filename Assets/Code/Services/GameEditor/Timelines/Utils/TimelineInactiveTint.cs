using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // Derived in code for TimelineCollapseTint's reason, and a cast applied LAST: inactive is orthogonal to
    // prefab-sourced and folded. It WASHES OUT (chroma killed, lifted toward a slate), not dims: a dark clip
    // would vanish into the lane.
    public static class TimelineInactiveTint
    {
        /// <summary> The neutral an inactive row is lifted toward. </summary>
        public static readonly Color Wash = new(0.45f, 0.48f, 0.54f, 1f);

        /// <summary> How much of <see cref="Wash"/> the row takes. </summary>
        public const float Bias = 0.50f;

        /// <summary> The share of the row's own chroma that survives - enough for a prefab row to
        /// still read as violet, little enough that it cannot be mistaken for an active one. </summary>
        public const float Saturation = 0.35f;

        /// <summary> An ordinary clip that is inactive and takes no other tint. </summary>
        public static Color ForInactive() => Apply(TimelineCollapseTint.Ordinary);

        /// <summary> The cast on top of whatever colour the row already resolved to, handed back
        /// opaque - alpha is not a feature of a timeline item, see TimelineItemsDrawer.ResolveTint. </summary>
        public static Color Apply(Color baseColor)
        {
            // Rec. 601 luma, the same weights the rest of the editor's colour UI reads brightness
            // with - the point is only that a desaturated violet keeps a violet's darkness rather
            // than collapsing to the average of its channels.
            var luma = 0.299f * baseColor.r + 0.587f * baseColor.g + 0.114f * baseColor.b;
            var flat = Color.Lerp(baseColor, new Color(luma, luma, luma, 1f), 1f - Saturation);

            var mixed = Color.Lerp(flat, Wash, Bias);
            mixed.a = 1f;
            return mixed;
        }
    }
}
