using System.Threading;
using BH.Core.Models.Groups;
using BH.Core.Models.Ids;
using BH.Core.Models.States;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK.Rules;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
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
    public struct CollisionPointMultipleJob : IJobParallelFor
    {
        [ReadOnly] public float2 PositionData;
        
        [ReadOnly] public NativeArray<int> Ids;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        
        [NativeDisableParallelForRestriction] public NativeArray<CollisionResult> CollisionResults;
        [NativeDisableParallelForRestriction] public NativeReference<int> ResultsCount;
        
        public void Execute(int index)
        {
            var objectId = Ids[index];
            if (objectId == IdRules.NullObjectId)
            {
                // for preserved objects
                return;
            }
            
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