using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared.Utils;

namespace BH.Core.Models.Instances
{
    public struct AudioInstance : IInstanceState
    {
        public int StartFrame;
        public int EndFrame;
        public float StartTime;
        public float EndTime;
        public float OffsetTime;

        /// <summary> Seconds of clip consumed per second of level time - see LevelTrack.Speed. </summary>
        public float Speed;

        /// <summary> The track's own constant level - see LevelTrack.Volume. Multiplied into the
        /// keyframed volume by BuildAudioJob rather than replacing it. </summary>
        public float Volume;

        public AudioResourceId AudioResourceId;
        public bool ActiveEffects;

        /// <summary> Authored audio layer - carried only so this track's random values can be keyed
        /// by it, exactly like an object's Layer keys its own (see RandomSource). </summary>
        public int AudioLayer;

        public AudioInstance(LevelTrack value, int framerate)
        {
            StartFrame = value.Span.StartFrame;
            EndFrame = value.Span.EndFrame;
            StartTime = FrameUtils.ToTime(value.Span.StartFrame, framerate);
            EndTime = FrameUtils.ToTime(value.Span.EndFrame, framerate);
            OffsetTime = value.OffsetTime;
            Speed = value.Speed;
            Volume = value.Volume;
            AudioResourceId = value.AudioResourceId;
            ActiveEffects = value.Effects.Active;
            AudioLayer = value.AudioLayer;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IInstanceState.GetStartFrame() => StartFrame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IInstanceState.GetEndFrame() => EndFrame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IInstanceState.GetStartTime() => StartTime;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IInstanceState.GetEndTime() => EndTime;
    }
}