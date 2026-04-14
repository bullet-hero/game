using System.Runtime.InteropServices;
using BHSDK.Models.Enum;
using Core.Models.Interfaces;
using Core.Models.Values;
using Unity.Collections;
using Object = BHSDK.Models.Base.Object;

namespace Core.Models.Objects
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct InstanceState : IInstanceState
    {
        #if DEBUG
        // size = 96 bytes, elements size = 93 bytes, padding = 3 bytes
        public const int ByteSize = 96;
        #else
        // size = 32 bytes, elements size = 29 bytes, padding = 3 bytes
        public const int ByteSize = 32;
        #endif
        
        #if DEBUG
        public FixedString64Bytes DebugName; // 64 bytes
        #endif
        
        public AlignmentState Pivot; // 24 bytes
        public readonly int Layer; // 4 bytes
        public readonly bool Visible; // 1 byte
        public readonly ObjectType Type; // 1 byte
        
        public InstanceState(Object obj, ObjectType objType)
        {
            Visible = obj.Visible;
            Layer = obj.Layer;
            Pivot = new AlignmentState(obj.Pivot);
            Type = objType;
            
            #if DEBUG
            DebugName = new FixedString64Bytes(obj.Name);
            #endif
        }
    }
}