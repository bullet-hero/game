using System.Runtime.InteropServices;
using BHSDK.Models.Values;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct CurveKeyState
    {
        // size = 48 bytes, elements size = 48 bytes, padding = 0 bytes
        public const int ByteSize = 48;

        // TODO add is active
        public FloatState Time; // 16 bytes
        public FloatState Value; // 16 bytes
        public float InTangent; // 4 bytes
        public float OutTangent; // 4 bytes
        public float InWeight; // 4 bytes
        public float OutWeight; // 4 bytes

        public CurveKeyState(CurveKeyframeValue value)
        {
            Time = new FloatState(value.Time);
            Value = new FloatState(value.Value);
            InTangent = value.InTangent.Value;
            OutTangent = value.OutTangent.Value;
            InWeight = value.InWeight.Value;
            OutWeight = value.OutWeight.Value;
        }
    }
}