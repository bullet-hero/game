using BH.Player.Models.Groups;
using BH.Player.Utils;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Utils;
using BHSDK.Rules;
using BHSDK.Utils;
using Core.Models.Groups;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using FrameUtils = BH.Shared.Utils.FrameUtils;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildAudioJob : IJobParallelFor
    {
        [ReadOnly] public LevelPlayer.FrameData Data;
        [ReadOnly] public IdsFrameGroup FrameIds;
        [ReadOnly] public AudioGroup Audio;
        [ReadOnly] public FastNoise Noise;
        public AudioFrameGroup FrameAudio;
        
        public void Execute(int audioIndex)
        {
            var audioId = FrameIds.AudioIds[audioIndex];
            var audioInstance = Audio.Instances[audioId];

            var localTime = FrameUtils.ToLocalTime(Data.Time, audioInstance.StartTime);
            var localEndTime = FrameUtils.ToLocalTime(audioInstance.EndTime, audioInstance.StartTime);
            localTime = math.clamp(localTime, 0, localEndTime);
            localTime = audioInstance.OffsetLocalTime + localTime;
            // Debug.Log($"Local time: {localTime}, id: {audioId}, index: {audioIndex}," +
                      // $"time: {Data.Time}, start: {audioInstance.StartTime}, end: {audioInstance.EndTime}");
            
            var volumeSlice = Audio.VolumeStates.GetSlice(audioId);
            var stereoPanSlice = Audio.StereoPanStates.GetSlice(audioId);
            var volume = FrameMath.GetGlobalFloat(Data.Frame, Data.Time, ref audioInstance,
                ref volumeSlice, ref Noise, AudioRules.VolumeDefault);
            var stereoPan = FrameMath.GetGlobalFloat(Data.Frame, Data.Time, ref audioInstance,
                ref stereoPanSlice, ref Noise, AudioRules.StereoPanDefault);
            
            FrameAudio.AudioLocalTimes[audioIndex] = localTime;
            FrameAudio.AudioResourceIds[audioIndex] = audioInstance.AudioResourceId;
            FrameAudio.Volumes[audioIndex] = volume;
            FrameAudio.StereoPans[audioIndex] = stereoPan;

            if (Audio.EffectInstances.TryGetValue(audioId, out var effectInstance))
            {
                AudioMath.GetAudio(ref effectInstance, out var properties, out var mask);
                FrameAudio.AudioProperties[audioIndex] = properties;
                FrameAudio.AudioMasks[audioIndex] = mask;
            }
            else
            {
                FrameAudio.AudioMasks[audioIndex] = FixedBitArray64.ConstNone;
            }
        }
    }
}