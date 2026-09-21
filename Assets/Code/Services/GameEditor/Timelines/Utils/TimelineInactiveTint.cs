using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // WHAT AN INACTIVE CLIP LOOKS LIKE, and it is a derivation in code for TimelineCollapseTint's
    // own reason: a new Color field on a serialized settings group reads back as transparent black
    // out of the asset already on disk, so every inactive clip would come up invisible until
    // somebody filled it in by hand. That file's header records the trap in full.
    //
    // A CAST APPLIED LAST, NOT A COLOUR OF ITS OWN. Inactive is orthogonal to the two questions the
    // row's colour already answers - is it prefab-sourced, is its subtree folded away - so it wraps
    // whatever those resolved to rather than replacing it. Three states therefore survive together:
    // what kind of row it is, whether content hides under it, and whether the level draws it at all.
    //
    // IT WASHES OUT RATHER THAN DIMMING. Dimming is the obvious spelling of "disabled" and is the
    // one that cannot work here: an ordinary clip is already `--color-background3` (37,37,38) on a
    // near-black timeline, so taking light off it makes it vanish into the lane instead of reading
    // as switched off - and a clip too narrow for an element has no border left to give it an edge
    // (TimelineItemsMesh). Killing most of the chroma and lifting the result toward a neutral slate
    // says "inert" in the one direction this theme has room for, and it stays clear of the fold's
    // warm amber, which is the only other cast a clip can take.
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
