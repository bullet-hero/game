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
        public AudioResourceId AudioResourceId;
        public bool ActiveEffects;
        
        public AudioInstance(LevelTrack value, int framerate)
        {
            StartFrame = value.Span.StartFrame;
            EndFrame = value.Span.EndFrame;
            StartTime = FrameUtils.ToTime(value.Span.StartFrame, framerate);
            EndTime = FrameUtils.ToTime(value.Span.EndFrame, framerate);
            OffsetTime = value.OffsetTime;
            AudioResourceId = value.AudioResourceId;
            ActiveEffects = value.Effects.Active;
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