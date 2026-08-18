using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Models.Audio;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using Shared.Unity.Collections;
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
        [ReadOnly] public uint Seed;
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

            // NOT a clip position - this is how far INTO the clip the track has travelled from its
            // own starting edge, which is the clip's start when playing forwards and the clip's END
            // when playing backwards. Only AudioProvider can finish the conversion, because only it
            // knows clip.length; a job has the level's data, never the resource's. Span stays a
            // window on the LEVEL timeline, Speed only decides how fast the clip is consumed inside
            // it, OffsetTime how much of it is skipped at that starting edge - and both of those are
            // edge-relative, so they mean the same thing in either direction.
            localTime = audioInstance.OffsetTime + localTime * math.abs(audioInstance.Speed);
            // Debug.Log($"Local time: {localTime}, id: {audioId}, index: {audioIndex}," +
                      // $"time: {Data.Time}, start: {audioInstance.startTime}, end: {audioInstance.endTime}");
            
            var src = RandomSource.ForTrack(Seed, audioInstance.AudioLayer, audioInstance.StartFrame);

            var volumeSlice = Audio.VolumeStates.GetSlice(audioId);
            var stereoPanSlice = Audio.StereoPanStates.GetSlice(audioId);
            // The track's own fader and its keyframed volume MULTIPLY - see LevelTrack.Volume. The
            // fader is what the whole track sits behind, the keyframes are what fades it in and out
            // inside that, so an author can quieten a track without rewriting every key on it. Both
            // live in [0,1], so their product does too and nothing has to clamp afterwards.
            var volume = FrameMath.GetGlobalFloat(Data.Frame, Data.Time, ref audioInstance,
                ref volumeSlice, src, RandomTracks.Audio_Volume, AudioRules.VolumeDefault)
                         * audioInstance.Volume;
            var stereoPan = FrameMath.GetGlobalFloat(Data.Frame, Data.Time, ref audioInstance,
                ref stereoPanSlice, src, RandomTracks.Audio_StereoPan, AudioRules.StereoPanDefault);
            
            FrameAudio.AudioLocalTimes[audioIndex] = localTime;
            FrameAudio.Speeds[audioIndex] = audioInstance.Speed;
            FrameAudio.AudioResourceIds[audioIndex] = audioInstance.AudioResourceId;
            FrameAudio.Volumes[audioIndex] = volume;
            FrameAudio.StereoPans[audioIndex] = stereoPan;

            if (audioInstance.ActiveEffects)
            {
                var properties = new AudioProperties();
                var mask = FixedBitArray64.ConstNone;
            
                AudioMath.GetAudioLowpass(ref Audio.LowpassEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioHighpass(ref Audio.HighpassEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioEcho(ref Audio.EchoEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioReverb(ref Audio.ReverbEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioChorus(ref Audio.ChorusEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioPitchShifter(ref Audio.PitchShifterEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioDistortion(ref Audio.DistortionEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioFlange(ref Audio.FlangeEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioCompressor(ref Audio.CompressorEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioNormalize(ref Audio.NormalizeEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                AudioMath.GetAudioParamEQ(ref Audio.ParamEQEffects.GetUnsafeRefValue(audioId), ref properties, ref mask);
                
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