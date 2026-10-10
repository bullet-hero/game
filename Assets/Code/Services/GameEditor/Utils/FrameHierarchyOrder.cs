using BH.SDK.Models.Primitives;
using Unity.Collections;

namespace BH.Services.GameEditor.Utils
{
    // The frame's own id order is not an order (LevelFrameState.FrameIds.Ids is whatever the span index
    // emitted). Layer-first is the draw order, and since Layer is parent-relative, comparing SIBLINGS by it
    // compares effective layers; the id makes the result total.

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
