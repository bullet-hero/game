using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    public struct CollisionResult
    {
        public bool IsCollided;
        public ObjectId ObjectId;
        public float2 CollisionPoint;

        public CollisionResult(ObjectId objectId, float2 collisionPoint)
        {
            IsCollided = true;
            ObjectId = objectId;
            CollisionPoint = collisionPoint;
        }
        public CollisionResult(bool isCollided, ObjectId objectId, float2 collisionPoint)
        {
            IsCollided = isCollided;
            ObjectId = objectId;
            CollisionPoint = collisionPoint;
        }

        public struct ObjectIdComparer : IEqualityComparer<CollisionResult>
        {
            public bool Equals(CollisionResult a, CollisionResult b) => a.ObjectId == b.ObjectId;
            public int GetHashCode(CollisionResult obj) => obj.ObjectId.GetHashCode();
        }
    }
}