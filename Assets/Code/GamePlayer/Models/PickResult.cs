using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.GamePlayer.Models
{
    // Not a CollisionResult: that answers "what did the player hit" (the COLLIDER alone, with a contact
    // point); this answers "what is under the cursor" (draw order; collider or drawn shape, else the rect -
    // PickObjectsJob).

    /// <summary> One object found under a picking point, with what decides its place in the stack. </summary>
    public readonly struct PickResult
    {
        public readonly ObjectId ObjectId;

        /// <summary> The object's composed global layer - higher is nearer the camera. </summary>
        public readonly float Layer;

        public PickResult(ObjectId objectId, float layer)
        {
            ObjectId = objectId;
            Layer = layer;
        }

        /// <summary> Front to back, which is the order an author expects a click to walk. Ties break
        /// on the id so a stack of coplanar objects keeps ONE order between two clicks - without it
        /// the sort is free to swap them and the cycling walks in circles. </summary>
        public struct FrontToBackComparer : IComparer<PickResult>
        {
            public int Compare(PickResult a, PickResult b)
            {
                var byLayer = b.Layer.CompareTo(a.Layer);
                return byLayer != 0 ? byLayer : a.ObjectId.value.CompareTo(b.ObjectId.value);
            }
        }

        /// <summary> Identity by object alone: the stack under an unmoved cursor is "the same stack"
        /// even as the layers themselves animate. </summary>
        public struct ObjectIdComparer : IEqualityComparer<PickResult>
        {
            public bool Equals(PickResult a, PickResult b) => a.ObjectId == b.ObjectId;
            public int GetHashCode(PickResult obj) => obj.ObjectId.GetHashCode();
        }
    }
}
