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

            instanceTransform.GlobalToLocal(PlayerData.Position, PlayerData.Radius,
                out var localCenter, out var localRadius);
            var collided = false;
            
            foreach (var shape in compositeShape)
            {
                switch (shape.Type)
                {
                    case ColliderShapeType.Circle:
                    {
                        collided = CollisionDetection.CircleCircle(localCenter.x, localCenter.y,
                            localRadius, shape.Value1, shape.Value2, shape.Value3);
                        break;
                    }
                    case ColliderShapeType.Rectangle:
                    {
                        var circleOffset = localCenter - new float2(shape.Value1, shape.Value2);
                        var localLocalCenter = circleOffset.RotateVector(-shape.Value5);
                        
                        collided = CollisionDetection.CircleRectangle(localLocalCenter.x, localLocalCenter.y,
                            localRadius, shape.Value1, shape.Value2, shape.Value3, shape.Value4);
                        break;
                    }
                    case ColliderShapeType.Triangle:
                    {
                        collided = CollisionDetection.CircleTriangle(localCenter.x, localCenter.y, localRadius,
                            shape.Value1, shape.Value2, shape.Value3, shape.Value4, shape.Value5, shape.Value6);
                        break;
                    }
                    default: throw new ArgumentOutOfRangeException();
                }
                if (collided) break;
            }
            
            if (collided) IsCollided.Value = true;
        }
    }
}