using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    public struct CollisionResult
    {
        public bool IsCollided;
        public int ObjectId;
        public float2 CollisionPoint;

        public CollisionResult(int objectId, float2 collisionPoint)
        {
            IsCollided = true;
            ObjectId = objectId;
            CollisionPoint = collisionPoint;
        }
        public CollisionResult(bool isCollided, int objectId, float2 collisionPoint)
        {
            IsCollided = isCollided;
            ObjectId = objectId;
            CollisionPoint = collisionPoint;
        }

        public struct ObjectIdComparer : IEqualityComparer<CollisionResult>
        {
            public bool Equals(CollisionResult a, CollisionResult b) => a.ObjectId == b.ObjectId;
            public int GetHashCode(CollisionResult obj) => obj.ObjectId;
        }
    }
}