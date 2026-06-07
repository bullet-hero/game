using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    public struct PlayerCollisionResult
    {
        public bool IsCollided;
        public float2 CollisionPoint;

        public PlayerCollisionResult(float2 collisionPoint)
        {
            IsCollided = true;
            CollisionPoint = collisionPoint;
        }
        public PlayerCollisionResult(bool isCollided, float2 collisionPoint)
        {
            IsCollided = isCollided;
            CollisionPoint = collisionPoint;
        }
    }
}