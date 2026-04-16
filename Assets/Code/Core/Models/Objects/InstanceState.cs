using System.Runtime.InteropServices;
using BH.Shared.Utils;
using BHSDK.Models.Enum;
using Core.Models.Interfaces;
using Core.Models.Values;
using Unity.Collections;
using Object = BHSDK.Models.Base.Object;

namespace Core.Models.Objects
{
    public struct InstanceState : IInstanceState
    {
        #if DEBUG
        public FixedString64Bytes DebugName; // 64 bytes
        #endif
        
        public readonly AlignmentState Pivot; // 24 bytes
        public readonly int StartFrame; // 4 bytes
        public readonly int EndFrame; // 4 bytes
        public readonly float StartTime; // 4 bytes
        public readonly float EndTime; // 4 bytes
        public readonly int Layer; // 4 bytes
        public readonly bool Visible; // 1 byte
        public readonly ObjectType Type; // 1 byte
        
        public InstanceState(Object obj, ObjectType objType, int framerate)
        {
            Visible = obj.Visible;
            StartFrame = obj.StartFrame;
            EndFrame = obj.EndFrame;
            StartTime = FrameUtils.ToTime(obj.StartFrame, framerate);
            EndTime = FrameUtils.ToTime(obj.EndFrame, framerate);
            Layer = obj.Layer;
            Pivot = new AlignmentState(obj.Pivot);
            Type = objType;
            
            #if DEBUG
            DebugName = new FixedString64Bytes(obj.Name);
            #endif
        }
    }
}