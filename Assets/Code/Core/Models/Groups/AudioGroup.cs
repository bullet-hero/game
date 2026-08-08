using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Utils;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct AudioGroup : IDisposable
    {
        public NativeHashMap<AudioId, AudioInstance> Instances;
        
        public NativeHashMap<AudioId, AudioLowpassState> LowpassEffects;
        public NativeHashMap<AudioId, AudioHighpassState> HighpassEffects;
        public NativeHashMap<AudioId, AudioEchoState> EchoEffects;
        public NativeHashMap<AudioId, AudioReverbState> ReverbEffects;
        public NativeHashMap<AudioId, AudioChorusState> ChorusEffects;
        public NativeHashMap<AudioId, AudioPitchShifterState> PitchShifterEffects;
        public NativeHashMap<AudioId, AudioDistortionState> DistortionEffects;
        public NativeHashMap<AudioId, AudioFlangeState> FlangeEffects;
        public NativeHashMap<AudioId, AudioCompressorState> CompressorEffects;
        public NativeHashMap<AudioId, AudioNormalizeState> NormalizeEffects;
        public NativeHashMap<AudioId, AudioParamEQState> ParamEQEffects;
        
        public NativeListedHashMap<AudioId, FloatKeyState> VolumeStates;
        public NativeListedHashMap<AudioId, FloatKeyState> StereoPanStates;

        public void Add(LevelTrack track, int framerate)
        {
            var trackInstance = new AudioInstance(track, framerate);
            var volume = track.Effects.Volumes.Select(flt => new FloatKeyState(flt, framerate));
            var stereoPan = track.Effects.StereoPans.Select(flt => new FloatKeyState(flt, framerate));
            
            Instances.Add(track.AudioId, trackInstance);
            LowpassEffects.Add(track.AudioId, new AudioLowpassState(track.Effects.Lowpass));
            HighpassEffects.Add(track.AudioId, new AudioHighpassState(track.Effects.Highpass));
            EchoEffects.Add(track.AudioId, new AudioEchoState(track.Effects.Echo));
            ReverbEffects.Add(track.AudioId, new AudioReverbState(track.Effects.Reverb));
            ChorusEffects.Add(track.AudioId, new AudioChorusState(track.Effects.Chorus));
            PitchShifterEffects.Add(track.AudioId, new AudioPitchShifterState(track.Effects.PitchShifter));
            DistortionEffects.Add(track.AudioId, new AudioDistortionState(track.Effects.Distortion));
            FlangeEffects.Add(track.AudioId, new AudioFlangeState(track.Effects.Flange));
            CompressorEffects.Add(track.AudioId, new AudioCompressorState(track.Effects.Compressor));
            NormalizeEffects.Add(track.AudioId, new AudioNormalizeState(track.Effects.Normalize));
            ParamEQEffects.Add(track.AudioId, new AudioParamEQState(track.Effects.ParamEQ));
            
            VolumeStates.AddRange(track.AudioId, volume, track.Effects.Volumes.Count);
            StereoPanStates.AddRange(track.AudioId, stereoPan, track.Effects.StereoPans.Count);
        }
        public void Remove(AudioId audioId)
        {
            Instances.Remove(audioId);
            
            LowpassEffects.Remove(audioId);
            HighpassEffects.Remove(audioId);
            EchoEffects.Remove(audioId);
            ReverbEffects.Remove(audioId);
            ChorusEffects.Remove(audioId);
            PitchShifterEffects.Remove(audioId);
            DistortionEffects.Remove(audioId);
            FlangeEffects.Remove(audioId);
            CompressorEffects.Remove(audioId);
            NormalizeEffects.Remove(audioId);
            ParamEQEffects.Remove(audioId);
            
            VolumeStates.Remove(audioId);
            StereoPanStates.Remove(audioId);
        }
        public void Clear()
        {
            Instances.Clear();
            
            LowpassEffects.Clear();
            HighpassEffects.Clear();
            EchoEffects.Clear();
            ReverbEffects.Clear();
            ChorusEffects.Clear();
            PitchShifterEffects.Clear();
            DistortionEffects.Clear();
            FlangeEffects.Clear();
            CompressorEffects.Clear();
            NormalizeEffects.Clear();
            ParamEQEffects.Clear();
            
            VolumeStates.Clear();
            StereoPanStates.Clear();
        }
        
        public void SetFrameRange(AudioId audioId, in FrameSpan span, int framerate)
        {
            var instance = Instances[audioId];
            instance.StartFrame = span.StartFrame;
            instance.EndFrame = span.EndFrame;
            instance.StartTime = FrameUtils.ToTime(span.StartFrame, framerate);
            instance.EndTime = FrameUtils.ToTime(span.EndFrame, framerate);
            Instances[audioId] = instance;
        }
        
        public AudioGroup(int audioCapacity, int keyframesCapacity)
        {
            Instances = new NativeHashMap<AudioId, AudioInstance>(audioCapacity, Allocator.Persistent);
            
            LowpassEffects = new NativeHashMap<AudioId, AudioLowpassState>(audioCapacity, Allocator.Persistent);
            HighpassEffects = new NativeHashMap<AudioId, AudioHighpassState>(audioCapacity, Allocator.Persistent);
            EchoEffects = new NativeHashMap<AudioId, AudioEchoState>(audioCapacity, Allocator.Persistent);
            ReverbEffects = new NativeHashMap<AudioId, AudioReverbState>(audioCapacity, Allocator.Persistent);
            ChorusEffects = new NativeHashMap<AudioId, AudioChorusState>(audioCapacity, Allocator.Persistent);
            PitchShifterEffects = new NativeHashMap<AudioId, AudioPitchShifterState>(audioCapacity, Allocator.Persistent);
            DistortionEffects = new NativeHashMap<AudioId, AudioDistortionState>(audioCapacity, Allocator.Persistent);
            FlangeEffects = new NativeHashMap<AudioId, AudioFlangeState>(audioCapacity, Allocator.Persistent);
            CompressorEffects = new NativeHashMap<AudioId, AudioCompressorState>(audioCapacity, Allocator.Persistent);
            NormalizeEffects = new NativeHashMap<AudioId, AudioNormalizeState>(audioCapacity, Allocator.Persistent);
            ParamEQEffects = new NativeHashMap<AudioId, AudioParamEQState>(audioCapacity, Allocator.Persistent);
            
            VolumeStates = new NativeListedHashMap<AudioId, FloatKeyState>(audioCapacity, keyframesCapacity, Allocator.Persistent);
            StereoPanStates = new NativeListedHashMap<AudioId, FloatKeyState>(audioCapacity, keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Instances.Dispose();
            
            LowpassEffects.Dispose();
            HighpassEffects.Dispose();
            EchoEffects.Dispose();
            ReverbEffects.Dispose();
            ChorusEffects.Dispose();
            PitchShifterEffects.Dispose();
            DistortionEffects.Dispose();
            FlangeEffects.Dispose();
            CompressorEffects.Dispose();
            NormalizeEffects.Dispose();
            ParamEQEffects.Dispose();
            
            VolumeStates.Dispose();
            StereoPanStates.Dispose();
        }
    }
}