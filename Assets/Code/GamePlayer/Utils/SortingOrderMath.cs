using System;
using BH.SDK.Rules;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GamePlayer.Utils
{
    // UniText's world text does not render itself: UniTextWorldBatcher feeds every active
    // UniTextWorld into media.lightside.core's WorldBatcher, which groups them by a BatchKey of
    // (sortingLayerID, sortingOrder, sortingGroupID, unityLayer, sceneHandle, castShadows) and bakes
    // each group into shard meshes drawn by one MeshRenderer each. World position is not part of
    // that key, so every text left on a shared sortingOrder collapses into a single draw and
    // therefore a single sort position - they stop ordering against each other, and against level
    // content they all sort as one blob at their averaged depth. Deriving the order from the
    // object's own layer is what splits them back into separately sortable draws, and derives it
    // from the same number the renderer would otherwise have sorted by, so the two cannot disagree.
    //
    // Sorting order is stored in a short, which is why this cannot scale by 1 / MinLayerDelta to
    // keep sub-layer precision - the authored range alone would overflow it. Objects closer together
    // than a whole layer therefore share an order and batch together, which is what we want: they
    // sit at the same depth, so no ordering between them exists to preserve.

    /// <summary> Converts this project's layer convention into a renderer sorting order. </summary>
    public static class SortingOrderMath
    {
        public const int MinSortingOrder = short.MinValue;
        public const int MaxSortingOrder = short.MaxValue;

        /// <summary> Sorting order for a composed transform's z, higher meaning closer to camera.
        /// Takes the z rather than the logical layer because that is what callers hold after
        /// parenting, and divides by LayerCoefficient so the sign stays tied to the one constant
        /// that defines it. </summary>
        public static int FromLayerPosition(float layerPosition)
        {
            var layer = layerPosition / ValueRules.LayerCoefficient;
            return math.clamp((int)Math.Round(layer), MinSortingOrder, MaxSortingOrder);
        }
    }
}
