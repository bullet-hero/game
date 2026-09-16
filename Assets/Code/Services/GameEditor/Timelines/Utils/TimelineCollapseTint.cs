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
    // THE COLOUR MEANS "THERE IS CONTENT UNDER THIS", not "this is a prefab" and not "this is
    // selected". Amber is the pick because it is the one hue in this editor's timeline that is
    // neither the neutral clip nor the prefab violet, so a folded row is told apart from both at a
    // glance and at any zoom - and because warm-means-more reads the same way the rest of the
    // editor's attention colours do.
    //
    // A FOLDED PREFAB LERPS FROM AMBER TOWARDS VIOLET, never the other way round. Amber and the
    // prefab violet sit close to complementary, so a 50/50 mix in RGB lands on a muddy grey-brown
    // that is indistinguishable from an untinted clip - the exact thing both colours exist to
    // avoid. Starting at amber and pulling a quarter of the way to violet keeps "folded" as the
    // louder half of the message, with "and it is a prefab" as the cast on top of it.
    public static class TimelineCollapseTint
    {
        /// <summary> The hue that means a folded row is hiding content. </summary>
        public static readonly Color Collapsed = new(0.95f, 0.65f, 0.20f, 0.85f);

        /// <summary> How far a folded PREFAB's colour travels from <see cref="Collapsed"/> towards
        /// the prefab tint. </summary>
        public const float PrefabBias = 0.25f;

        /// <summary> An ordinary object whose subtree is folded away. </summary>
        public static Color ForCollapsed() => Collapsed;

        /// <summary> A placement whose subtree is folded away - amber with the prefab tint's cast
        /// on it, so the row still reads as prefab content. </summary>
        public static Color ForCollapsedPrefab(Color prefabTint)
            => Color.Lerp(Collapsed, prefabTint, PrefabBias);
    }
}
