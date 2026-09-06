using BH.SDK.Models.Primitives;
using Unity.Collections;

namespace BH.Services.GameEditor.Utils
{
    // THE FRAME'S OWN ID ORDER IS NOT AN ORDER. LevelFrameState.FrameIds.Ids is whatever the span
    // index emitted, and that is nobody's promise by design - NativeIntervalIndex says so in its own
    // header, exactly as the interval tree before it did. The order it happens to produce shifts
    // whenever the index is rebuilt or an entry is moved, and objects sharing one span (every set of
    // children materialized from one prefab placement) move as a block when it does.
    //
    // So the order is imposed here instead, and a membership query owes nobody one.
    //
    // Layer-first is what an author reads the list as - it is the draw order. Layer is parent-relative (see LayerMath.GetGlobalLayer), so comparing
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
