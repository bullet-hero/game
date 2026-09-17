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
        
        // NOT obj.Span, AND THE DIFFERENCE IS ONE OBJECT TYPE. A placement reads its keyframes from
        // where it plays its TEMPLATE from, which its own in-point pulls back (PlacementTrimMath
        // .InstanceSpan); everything else answers its own span, unchanged. Reading the span raw here
        // slides a placement's own animation against the children it places, which is the half of
        // the offset that has no other home - a copy's shift is baked into its span at materialize
        // time, and this one cannot be.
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

        // AN INFRAME OBJECT HAS NO SPAN, and this is what it stands in with. The avatar and the
        // editor's own overlays are not on the timeline at all, yet FrameMath evaluates them through
        // the same ToLocalFrame every authored object goes through - and that rejects anything below
        // FrameRules.MinFrame. So the stand-in has to be the smallest LEGAL span rather than the
        // all-zero struct it used to be, which was legal only while the timeline started at zero.
        // Its single keyframe already sits at local MinFrame, so the local frame resolved here is
        // the same one on every frame of playback, which is the whole contract. Only the START is
        // ever read (nothing consumes GetEndFrame/GetEndTime), but the end is spelled as a real
        // one-frame span anyway so the value is not a trap for the first consumer that does.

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