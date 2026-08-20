using BH.SDK.Models.Primitives;
using Unity.Collections;

namespace BH.Services.GameEditor.Utils
{
    // THE FRAME'S OWN ID ORDER IS NOT AN ORDER. LevelFrameState.FrameIds.Ids is whatever
    // NativeQuickIntervalTree.Query emitted, and that traversal reads a node's intervals ascending by
    // start frame on one side of its center and DESCENDING BY END FRAME on the other - so the
    // playhead crossing a node center reverses a whole block of rows at once, and objects sharing one
    // span (every set of children materialized from one prefab placement) is exactly such a block.
    // On top of that Interval.CompareTo compares only (From, To), so the tree's own build sort leaves
    // equal spans in an arbitrary order that any edit rebuilding the tree reshuffles. Neither is a
    // defect down there: a membership query owes nobody an order.
    //
    // So the order is imposed here instead, and layer-first is what an author reads the list as - it
    // is the draw order. Layer is parent-relative (see LayerMath.GetGlobalLayer), so comparing
    // SIBLINGS by their own layer is comparing their effective ones, and this is only ever used
    // inside one sibling group. The id breaks the tie, which is what makes the result total: without
    // it two objects on one layer would be left in whatever order they arrived in, which is the very
    // thing this exists to stop.

    /// <summary> The order rows are shown in inside one sibling group of the frame hierarchy. </summary>
    public static class FrameHierarchyOrder
    {
        /// <summary> Compares two rows by their object ids, resolving the layer of each against the
        /// live level state. A row with no layer of its own (the camera, an inframe object added
        /// outside the normal path) counts as layer zero and is still ordered by its id. </summary>
        public static int Compare(in NativeHashMap<ObjectId, float> layers, int leftId, int rightId)
        {
            var leftLayer = TryGetLayer(layers, leftId);
            var rightLayer = TryGetLayer(layers, rightId);

            var compare = leftLayer.CompareTo(rightLayer);
            return compare != 0 ? compare : leftId.CompareTo(rightId);
        }

        private static float TryGetLayer(in NativeHashMap<ObjectId, float> layers, int objectId)
        {
            if (!layers.IsCreated) return 0f;
            return layers.TryGetValue(new ObjectId(objectId), out var layer) ? layer : 0f;
        }
    }
}
