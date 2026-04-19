using BH.Player.Models.Groups;
using BH.Shared.Utils;
using Core.Models.Groups;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct BuildAudioJob : IJobParallelFor
    {
        [ReadOnly] public LevelFrameData Data;
        [ReadOnly] public IdsFrameGroup FrameIds;
        [ReadOnly] public AudioGroup Audio;
        public AudioFrameGroup FrameAudio;
        
        public void Execute(int audioIndex)
        {
            var audioId = FrameIds.AudioIds[audioIndex];
            var audioInstance = Audio.Instances[audioId];

            var localTime = FrameUtils.ToLocalTime(Data.Time, audioInstance.StartTime);
            localTime = math.clamp(localTime, 0, audioInstance.EndTime);
            localTime = audioInstance.OffsetLocalTime + localTime;
            
            FrameAudio.LocalTimes[audioIndex] = localTime;
            FrameAudio.ResourceIds[audioIndex] = audioInstance.ResourceId;
        }
    }
}