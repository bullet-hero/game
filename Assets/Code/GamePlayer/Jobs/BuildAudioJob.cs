using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using FrameUtils = BH.Shared.Utils.FrameUtils;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildAudioJob : IJobParallelFor
    {
        [ReadOnly] public FrameData Data;
        [ReadOnly] public FastNoise Noise;
        [ReadOnly] public NativeArray<AudioId> AudioIds;
        [ReadOnly] public AudioGroup Audio;
        
        public AudioFrameGroup FrameAudio;
        
        public void Execute(int audioIndex)
        {
            var audioId = AudioIds[audioIndex];
            var audioInstance = Audio.Instances[audioId];

            var localTime = FrameUtils.ToLocalTime(Data.Time, audioInstance.StartTime);
            var localEndTime = FrameUtils.ToLocalTime(audioInstance.EndTime, audioInstance.StartTime);
            localTime = math.clamp(localTime, 0, localEndTime);
            localTime = audioInstance.OffsetLocalTime + localTime;
            // Debug.Log($"Local time: {localTime}, id: {audioId}, index: {audioIndex}," +
                      // $"time: {Data.Time}, start: {audioInstance.startTime}, end: {audioInstance.endTime}");
            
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