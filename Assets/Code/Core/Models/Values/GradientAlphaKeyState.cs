using System.Runtime.InteropServices;
using BHSDK.Models.Values;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct GradientAlphaKeyState
    {
        // size = 32 bytes, elements size = 32 bytes, padding = 0 bytes
        public const int ByteSize = 32;
        
        // TODO add is active
        public FloatState Alpha; // 16 bytes
        public FloatState Time; // 16 bytes
        
        public GradientAlphaKeyState(GradientAlphaKeyValue value)
        {
            Alpha = new FloatState(value.Alpha);
            Time = new FloatState(value.Time);
        }
    }
}