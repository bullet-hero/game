using System.Collections.Generic;
using BH.SDK.Models.Primitives;

namespace BH.GamePlayer.Models
{
    // Deliberately NOT a CollisionResult. That one answers "what did the player hit", carries the
    // contact point and is produced by the real triangle-level narrowphase; this one answers "what
    // is under the cursor", carries the draw order instead, and is produced by an AABB test with no
    // shape and no collider in it. Sharing a type would have made a picker that hunts triangles the
    // obvious next change - and picking must stay a rect test: an author clicks the box they see
    // handles on, not the silhouette painted inside it, and an object with no collider at all is
    // just as selectable as one that kills.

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
