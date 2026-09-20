using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // HOW A TINTED TIMELINE ITEM SHOWS THAT IT IS SELECTED, and it exists because the ordinary way
    // cannot work here. Every item's authored colour is written as an INLINE style
    // (TimelineItemsDrawer's tint pass), and an inline declaration beats every USS rule there is -
    // so `.timeline-point:checked`, which is what marks a selected point everywhere else, is
    // painted over by the very colour that makes the item recognizable. The Beat lane hit this
    // first and answered it by not tinting at all; a marker cannot, since its colour IS its
    // identity in that lane.
    //
    // So the tint itself carries the selection: selected, the item draws its own colour inverted.
    // That reads as "the same item, switched" rather than as a different item, and it needs no
    // border, no second element and no z-order.
    //
    // A PLAIN INVERSION IS NOT ENOUGH, and the failure is silent: mid grey inverts to mid grey, so
    // a marker authored at 0.5 would go on looking exactly as it did - which is the defect this
    // whole file exists to fix, reproduced for one band of colours. Anything that close to the
    // middle is therefore sent to the far end of the ramp instead, away from where it started. The
    // band is deliberately narrow: outside it a plain inversion is both truer to the authored
    // colour and further from it than any rule could be.
    //
    // THE RESULT IS ALWAYS OPAQUE, because a timeline item is. Alpha used to be carried through
    // from the authored colour on the grounds that a marker made faint was meant to be faint; it
    // is not carried any more, since TimelineItemsDrawer.ResolveTint now draws every item at full
    // opacity before this is ever reached. Transparency on a lane holding a thousand overlapping
    // clips is not a colour anyone authored, and TimelineOcclusion depends on a covering item
    // actually hiding the one underneath.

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
                // Away from where it started, so the switch is visible in both directions: a hair
                // above the middle goes black, a hair below goes white. Exactly at the middle the
                // tie is broken towards white, which is the more legible of the two over this
                // project's own dark timeline.
                var value = luma > 0.5f ? 0f : 1f;
                return new Color(value, value, value, 1f);
            }

            return new Color(1f - color.r, 1f - color.g, 1f - color.b, 1f);
        }

        private static float Luma(Color color)
            => RedLuma * color.r + GreenLuma * color.g + BlueLuma * color.b;
    }
}