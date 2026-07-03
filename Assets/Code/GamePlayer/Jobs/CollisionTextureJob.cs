using System.Threading;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using vertoker.CollisionDetection2D;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct CollisionTextureJob : IJobParallelFor
    {
        [ReadOnly] public PlayerCollisionData PlayerData;
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public ColliderGroup Colliders;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        [ReadOnly] public TextureInstancesFrameGroup TextureInstancesFrame;
        
        [NativeDisableParallelForRestriction] public NativeReference<int> ShouldStop;
        [NativeDisableParallelForRestriction] public NativeReference<float2> CollisionPoint;
        
        public void Execute(int textureIndex)
        {
            if (Interlocked.CompareExchange(ref ShouldStop.GetUnsafeRef(), 0, 0) == 1) return;
            // if (ShouldStop.value == 1) return;
            
            var colliderId = TextureInstancesFrame.ColliderIds[textureIndex];
            if (!colliderId.IsValid()) return;
            
            var instanceIndex = IdsFrame.TextureIndex2Index[textureIndex];
            var transform = InstancesFrame.GlobalTransforms[instanceIndex];
            
            var aabb = transform.GetAABB();
            if (!aabb.Overlaps(PlayerData.AABB)) return;

            var compositeShape = Colliders.CompositeShapes.GetSlice(colliderId);

            math.sincos(transform.rotation, out var sin, out var cos);
            var collided = false;
            foreach (var triangle in compositeShape)
            {
                // TODO maybe incorrect collider processing, need to test it after add GameEditor, not important bug
                var globalTriangle = transform.LocalToGlobalFast(triangle, sin, cos);
                
                collided = CollisionDetection.CircleTriangle(
                    PlayerData.Position.x, PlayerData.Position.y, PlayerData.Radius,
                    globalTriangle.point1.x, globalTriangle.point1.y,
                    globalTriangle.point2.x, globalTriangle.point2.y,
                    globalTriangle.point3.x, globalTriangle.point3.y);
                
                if (collided)
                {
                    CollisionPoint.Value = TriangleUtils.GetClosestPointOnTriangle(PlayerData.Position,
                        globalTriangle.point1, globalTriangle.point2, globalTriangle.point3);
                    break;
                }
            }

            if (collided)
            {
                Interlocked.CompareExchange(ref ShouldStop.GetUnsafeRef(), 1, 0);
                // ShouldStop.value = 1;
            }
        }
    }
}