using System.Runtime.CompilerServices;
using BH.SDK.Models.Enum;
using BH.Shared.Utils;
using Core.Models.Interfaces;
using Core.Models.Values;
using Unity.Collections;
using Object = BH.SDK.Models.Objects.Object;

namespace Core.Models.Instances
{
    public readonly struct Instance : IInstanceState
    {
        public readonly AlignmentState Pivot; // 24 bytes
        public readonly int StartFrame; // 4 bytes
        public readonly int EndFrame; // 4 bytes
        public readonly float StartTime; // 4 bytes
        public readonly float EndTime; // 4 bytes
        public readonly int Layer; // 4 bytes
        public readonly bool Visible; // 1 byte
        public readonly ObjectType Type; // 1 byte
        
        public Instance(Object obj, ObjectType objType, int framerate)
        {
            Visible = obj.Visible;
            StartFrame = obj.StartFrame;
            EndFrame = obj.EndFrame;
            StartTime = FrameUtils.ToTime(obj.StartFrame, framerate);
            EndTime = FrameUtils.ToTime(obj.EndFrame, framerate);
            Layer = obj.Layer;
            Pivot = new AlignmentState(obj.Pivot);
            Type = objType;
        }
        public Instance(bool visible, int startFrame, int endFrame, float startTime, float endTime,
            int layer, AlignmentState pivot, ObjectType type)
        {
            Visible = visible;
            StartFrame = startFrame;
            EndFrame = endFrame;
            StartTime = startTime;
            EndTime = endTime;
            Layer = layer;
            Pivot = pivot;
            Type = type;
        }
        public Instance(bool visible, int layer, AlignmentState pivot, ObjectType type)
        {
            Visible = visible;
            StartFrame = 0;
            EndFrame = 0;
            StartTime = 0f;
            EndTime = 0f;
            Layer = layer;
            Pivot = pivot;
            Type = type;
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