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
        public float OffsetLocalTime;
        public AudioResourceId AudioResourceId;
        
        public AudioInstance(LevelTrack value, int framerate)
        {
            StartFrame = value.StartFrame;
            EndFrame = value.EndFrame;
            StartTime = FrameUtils.ToTime(value.StartFrame, framerate);
            EndTime = FrameUtils.ToTime(value.EndFrame, framerate);
            OffsetLocalTime = value.OffsetLocalTime;
            AudioResourceId = value.AudioResourceId;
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