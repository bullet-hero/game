using BH.Player.Models.Groups;
using BH.Player.Utils;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Utils;
using BHSDK.Models;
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
        [ReadOnly] public FastNoise Noise;
        public AudioFrameGroup FrameAudio;
        
        public void Execute(int audioIndex)
        {
            var audioId = FrameIds.AudioIds[audioIndex];
            var audioInstance = Audio.Instances[audioId];

            var localTime = FrameUtils.ToLocalTime(Data.Time, audioInstance.StartTime);
            localTime = math.clamp(localTime, 0, audioInstance.EndTime);
            localTime = audioInstance.OffsetLocalTime + localTime;
            
            var volumeSlice = Audio.VolumeStates.GetSlice(audioId);
            var stereoPanSlice = Audio.StereoPanStates.GetSlice(audioId);
            var volume = FrameMath.GetGlobalFloat(Data.Frame, Data.Time, ref audioInstance,
                ref volumeSlice, ref Noise, AudioStatic.VolumeDefault);
            var stereoPan = FrameMath.GetGlobalFloat(Data.Frame, Data.Time, ref audioInstance,
                ref stereoPanSlice, ref Noise, AudioStatic.StereoPanDefault);
            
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