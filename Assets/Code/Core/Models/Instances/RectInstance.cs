using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Utils;
using BH.SDK.Models.Objects;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.Instances
{
    [Serializable]
    public struct RectInstance : IInstanceState
    {
        public int startFrame;
        public int endFrame;
        public float startTime;
        public float endTime;
        
        // A placement reads its keyframes from where it plays its TEMPLATE from
        // (PlacementTrimMath.InstanceSpan), everything else from its own span. The raw span would slide a
        // placement's animation against its children.
        public RectInstance(RectObject obj, int framerate)
        {
            var span = PlacementTrimMath.InstanceSpan(obj);
            startFrame = span.StartFrame;
            endFrame = span.EndFrame;
            startTime = FrameUtils.ToTime(span.StartFrame, framerate);
            endTime = FrameUtils.ToTime(span.EndFrame, framerate);
        }
        public RectInstance(int startFrame, int endFrame, float startTime, float endTime)
        {
            this.startFrame = startFrame;
            this.endFrame = endFrame;
            this.startTime = startTime;
            this.endTime = endTime;
        }

        // An inframe object has no span, yet FrameMath evaluates it through ToLocalFrame, which rejects
        // anything below MinFrame: the stand-in is the smallest LEGAL span. Only the start is read; the end
        // is a real one-frame span anyway, so it is no trap for the first consumer that reads it.

        /// <summary> The span an object that is not on the timeline stands in with - one frame, at
        /// the origin. </summary>
        public static RectInstance DefaultInframe =>
            new(FrameRules.MinFrame, FrameRules.EndBoundaryOf(1), FrameRules.MinTime, FrameRules.MinTime);
        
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