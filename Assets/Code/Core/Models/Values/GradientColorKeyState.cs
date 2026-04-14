using System.Runtime.InteropServices;
using BHSDK.Models.Values;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct GradientColorKeyState
    {
        // size = 64 bytes, elements size = 64 bytes, padding = 0 bytes
        public const int ByteSize = 64;
        
        // TODO add is active
        public Color4State ColorHDR; // 48 bytes
        public FloatState Time; // 16 bytes
        
        public GradientColorKeyState(GradientColorKeyValue value)
        {
            ColorHDR = new Color4State(value.ColorHDR);
            Time = new FloatState(value.Time);
        }
    }
}