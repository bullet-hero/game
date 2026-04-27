using System;
using System.Threading;
using BH.Player.Models;
using BH.Player.Models.Groups;
using BH.Player.Utils;
using BH.Shared.Extensions;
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
        
        [NativeDisableParallelForRestriction] public NativeReference<int> ShouldStop;
        
        public void Execute(int textureIndex)
        {
            if (Interlocked.CompareExchange(ref ShouldStop.GetUnsafeRef(), 0, 0) == 1) return;
            // if (ShouldStop.Value == 1) return;
            
            var colliderId = TextureInstancesFrame.ColliderIds[textureIndex];
            if (!colliderId.IsValid()) return;
            
            var index = IdsFrame.TextureIndex2Index[textureIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[index];
            
            var aabb = instanceTransform.GetAABB();
            if (!aabb.Overlaps(PlayerData.AABB)) return;

            var compositeShape = Colliders.CompositeShapes.GetSlice(colliderId);

            var collided = false;
            float sin = math.sin(instanceTransform.Rot), cos = math.cos(instanceTransform.Rot);
            foreach (var triangle in compositeShape)
            {
                var globalTriangle = instanceTransform.LocalToGlobalFast(triangle, sin, cos);
                
                collided = CollisionDetection.CircleTriangle(
                    PlayerData.Position.x, PlayerData.Position.y, PlayerData.Radius,
                    globalTriangle.Point1.x, globalTriangle.Point1.y,
                    globalTriangle.Point2.x, globalTriangle.Point2.y,
                    globalTriangle.Point3.x, globalTriangle.Point3.y);
                if (collided) break;
            }

            if (collided)
            {
                Interlocked.CompareExchange(ref ShouldStop.GetUnsafeRef(), 1, 0);
                // ShouldStop.Value = 1;
            }
        }
    }
}