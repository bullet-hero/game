using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.Shared.Utils;

namespace BH.Core.Models.Instances
{
    [Serializable]
    public struct RectInstance : IInstanceState
    {
        // TODO decompose to several collections 
        
        public int startFrame; // 4 bytes
        public int endFrame; // 4 bytes
        public float startTime; // 4 bytes
        public float endTime; // 4 bytes
        
        public RectInstance(RectObject obj, int framerate)
        {
            startFrame = obj.StartFrame;
            endFrame = obj.EndFrame;
            startTime = FrameUtils.ToTime(obj.StartFrame, framerate);
            endTime = FrameUtils.ToTime(obj.EndFrame, framerate);
        }
        public RectInstance(int startFrame, int endFrame, float startTime, float endTime)
        {
            this.startFrame = startFrame;
            this.endFrame = endFrame;
            this.startTime = startTime;
            this.endTime = endTime;
        }

        public static RectInstance DefaultInframe => new();
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IInstanceState.GetStartFrame() => startFrame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IInstanceState.GetEndFrame() => endFrame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IInstanceState.GetStartTime() => startTime;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IInstanceState.GetEndTime() => endTime;
    }
}