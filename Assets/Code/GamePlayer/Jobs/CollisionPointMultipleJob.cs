using System.Threading;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct CollisionPointMultipleJob : IJobParallelFor
    {
        [ReadOnly] public float2 PositionData;
        
        [ReadOnly] public NativeArray<ObjectId> Ids;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        
        [NativeDisableParallelForRestriction] public NativeArray<CollisionResult> CollisionResults;
        [NativeDisableParallelForRestriction] public NativeReference<int> ResultsCount;
        
        public void Execute(int index)
        {
            var objectId = Ids[index];
            if (!objectId.IsValid()) return; // no inframe and reserved
            
            var transform = GlobalTransforms[index];
            var aabb = transform.GetAABB();
            if (!aabb.Contains(PositionData)) return;
            
            var result = new CollisionResult(objectId, transform.GetCenterPoint());

            var lastCount = Interlocked.Increment(ref ResultsCount.GetUnsafeRef()) - 1;
            if (lastCount < CollisionResults.Length)
            {
                CollisionResults[lastCount] = result;
            }
        }
    }
}