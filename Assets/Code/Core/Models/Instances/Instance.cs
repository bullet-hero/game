using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.Shared.Utils;
using Object = BH.SDK.Models.Objects.Object;

namespace BH.Core.Models.Instances
{
    public struct Instance : IInstanceState
    {
        public int StartFrame; // 4 bytes
        public int EndFrame; // 4 bytes
        public float StartTime; // 4 bytes
        public float EndTime; // 4 bytes
        public bool Visible; // 1 byte
        public ObjectType Type; // 1 byte
        
        public Instance(Object obj, ObjectType type, int framerate)
        {
            Visible = obj.Visible;
            StartFrame = obj.StartFrame;
            EndFrame = obj.EndFrame;
            StartTime = FrameUtils.ToTime(obj.StartFrame, framerate);
            EndTime = FrameUtils.ToTime(obj.EndFrame, framerate);
            Type = type;
        }
        public Instance(bool visible, int startFrame, int endFrame, float startTime, float endTime, ObjectType type)
        {
            Visible = visible;
            StartFrame = startFrame;
            EndFrame = endFrame;
            StartTime = startTime;
            EndTime = endTime;
            Type = type;
        }
        public Instance(bool visible, ObjectType type)
        {
            Visible = visible;
            StartFrame = 0;
            EndFrame = 0;
            StartTime = 0f;
            EndTime = 0f;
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