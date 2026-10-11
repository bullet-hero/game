using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // Derived in code, not EditorSettings fields (a new Color field reads back transparent black from the
    // existing asset). The ordinary base COPIES --color-background3 (.timeline-item in TimelineStyle.uss)
    // and must move with it. A fold is a cast on the row's own colour (Docs/Editor/TIMELINES.md).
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