using BH.Player.Utils;
using Unity.Mathematics;
using Unity.Mathematics.Geometry;

namespace BH.Player.Models
{
    public struct PlayerCollisionData
    {
        public float2 Position;
        public float Radius;
        public AABB2D AABB;
        
        public PlayerCollisionData(float2 position, float radius)
        {
            Position = position;
            Radius = radius;
            AABB = CollisionUtils.GetAABB(position, radius);
        }
    }
}