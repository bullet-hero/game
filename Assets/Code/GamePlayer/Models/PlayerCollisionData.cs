using System;
using BH.GamePlayer.Utils;
using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    public struct PlayerCollisionData : IEquatable<PlayerCollisionData>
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

        public bool IsValid() => AABB.IsValid && Radius > 0f;

        public bool Equals(PlayerCollisionData other)
            => Position.Equals(other.Position) && Radius.Equals(other.Radius);
        public override bool Equals(object obj)
            => obj is PlayerCollisionData other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Position, Radius, AABB);
    }
}