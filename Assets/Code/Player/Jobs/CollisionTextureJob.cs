using System;
using BH.Player.Models;
using BH.Player.Models.Groups;
using BH.Player.Utils;
using BHSDK.Models.Enum.Values;
using Core.Models.Groups;
using Core.Utils;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using vertoker.CollisionDetection2D;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct CollisionTextureJob : IJobParallelFor
    {
        [ReadOnly] public PlayerCollisionData PlayerData;
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public ColliderGroup Colliders;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        [ReadOnly] public TextureInstancesFrameGroup TextureInstancesFrame;
        
        [NativeDisableParallelForRestriction] public NativeReference<bool> IsCollided;
        
        public void Execute(int textureIndex)
        {
            if (IsCollided.Value) return;
            
            var colliderId = TextureInstancesFrame.ColliderIds[textureIndex];
            if (!colliderId.IsValid()) return;
            
            var index = IdsFrame.TextureIndex2Index[textureIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[index];
            
            var aabb = instanceTransform.GetAABB();
            if (!aabb.Overlaps(PlayerData.AABB)) return;

            var compositeShape = Colliders.CompositeShapes.GetSlice(colliderId);

            // TODO rewrite it
            instanceTransform.GlobalToLocal(PlayerData.Position, PlayerData.Radius,
                out var localCenter, out var localRadius);
            var collided = false;
            
            foreach (var triangle in compositeShape)
            {
                collided = CollisionDetection.CircleTriangle(
                    localCenter.x, localCenter.y, localRadius,
                    triangle.Point1.x, triangle.Point1.y,
                    triangle.Point2.x, triangle.Point2.y,
                    triangle.Point3.x, triangle.Point3.y);
                if (collided) break;
            }
            
            if (collided) IsCollided.Value = true;
        }
    }
}