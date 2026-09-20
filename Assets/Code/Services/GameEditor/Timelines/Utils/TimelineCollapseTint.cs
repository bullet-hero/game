using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // WHAT A FOLDED CLIP LOOKS LIKE, and the reason it is a derivation in code rather than two
    // fields on EditorSettings: a new field on a serialized struct/asset reads back as
    // `default` out of the asset that already exists on disk, and for a Color that is transparent
    // black - i.e. every folded clip would come up invisible until somebody opened the Inspector
    // and filled it in by hand. tintBackgroundColor's own doc comment records that trap in full.
    // Derived colours have no such state.
    //
    // A FOLD IS A CAST ON THE ROW'S OWN COLOUR, NOT A COLOUR OF ITS OWN. It used to be one flat
    // amber for both kinds of row, which said "there is content under this" loudly and then said
    // nothing else: an ordinary object and a placement folded to within a quarter-lerp of each
    // other, and the fill was bright enough that the clip's white label stopped being readable on
    // it. Warming each row's existing colour by a small share keeps the two kinds as far apart
    // folded as they are unfolded, and keeps both dark enough to carry that label.
    //
    // THE ORDINARY ROW'S COLOUR IS DUPLICATED FROM USS AND MUST STAY IN LOCKSTEP WITH IT.
    // An unfolded ordinary clip takes no inline tint at all - it is `--color-background3` out of
    // TimelineStyle.uss's `.timeline-item` - so the folded one has to be mixed from a copy of that
    // number here. The prefab half needs no such copy: its base colour is already a field the
    // caller hands in.
    public static class TimelineCollapseTint
    {
        /// <summary> The warm cast a fold adds on top of whatever the row already was. </summary>
        public static readonly Color Fold = new(0.90f, 0.50f, 0.12f, 1f);

        /// <summary> An ordinary clip's own fill - a copy of `--color-background3`, the colour
        /// TimelineStyle.uss gives `.timeline-item`. </summary>
        public static readonly Color Ordinary = new(37f / 255f, 37f / 255f, 38f / 255f, 1f);

        /// <summary> How much of <see cref="Fold"/> an ordinary row takes. </summary>
        public const float OrdinaryBias = 0.40f;

        /// <summary> How much of <see cref="Fold"/> a PREFAB row takes - less, since it is mixing
        /// into a saturated violet rather than into a near-black. </summary>
        public const float PrefabBias = 0.30f;

        /// <summary> An ordinary object whose subtree is folded away. </summary>
        public static Color ForCollapsed() => Warm(Ordinary, OrdinaryBias);

        /// <summary> A placement whose subtree is folded away - the prefab tint warmed, so the row
        /// still reads as prefab content first. </summary>
        public static Color ForCollapsedPrefab(Color prefabTint) => Warm(prefabTint, PrefabBias);

        /// <summary> Mixes the cast into a base colour's HUE and hands it back opaque. A clip's
        /// opacity used to be carried through here on the grounds that it said what kind of row
        /// the clip was; it says nothing any more, since every item tint is drawn at full opacity
        /// (TimelineItemsDrawer.ResolveTint). </summary>
        private static Color Warm(Color baseColor, float bias)
        {
            var mixed = Color.Lerp(baseColor, Fold, bias);
            mixed.a = 1f;
            return mixed;
        }
    }
}