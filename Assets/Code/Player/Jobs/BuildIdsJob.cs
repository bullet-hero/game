using BH.Player.Models.Groups;
using Core.Models.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

using vertoker.UnityIntervalTree.Native;
using Object = BHSDK.Models.Base.Object;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct BuildIdsJob : IJob
    {
        public LevelFrameData Data;
        public IdsFrameGroup FrameIds;
        public IdsGroup Ids;
        
        [NativeDisableContainerSafetyRestriction]
        public NativeReference<int> OutputFrameCount;
        
        public void Execute()
        {
            Ids.Frame2Id.Query(Data.Frame, ref FrameIds.Ids, out var frameCount);
            
            FrameIds.Id2FrameIndex.Clear();
            
            // reserved objects by game
            FrameIds.Id2FrameIndex.Add(Object.UndefinedObjectId, Object.UndefinedFrameIndex);
            FrameIds.Id2FrameIndex.Add(Object.CameraObjectId, Object.CameraObjectId);
            
            for (var frameIndex = 0; frameIndex < frameCount; frameIndex++)
                FrameIds.Id2FrameIndex.Add(FrameIds.Ids[frameIndex], frameIndex);
            
            OutputFrameCount.Value = frameCount;
        }
    }
}