using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize, Pack = BytePack)]
    public struct CurveKeyState : IEquatable<CurveKeyState>
    {
        // size = 28 bytes, elements size = 26 bytes, padding = 2 bytes
        public const int ByteSize = 28;
        public const int BytePack = 4;
        
        [FieldOffset(0)] public float Value; // 4 bytes
        [FieldOffset(4)] public float Time; // 4 bytes
        [FieldOffset(8)] public CurveWeightedMode WeightedMode; // 1 byte
        [FieldOffset(9)] public CurveTangentMode TangentMode; // 1 byte
        
        [FieldOffset(12)] public float InTangent; // 4 bytes
        [FieldOffset(16)] public float OutTangent; // 4 bytes
        [FieldOffset(20)] public float InWeight; // 4 bytes
        [FieldOffset(24)] public float OutWeight; // 4 bytes
        
        public CurveKeyState(CurveKeyframeValue value)
        {
            Value = value.Value.Value;
            Time = value.Time.Value;
            InTangent = value.InTangent.Value;
            OutTangent = value.OutTangent.Value;
            InWeight = value.InWeight.Value;
            OutWeight = value.OutWeight.Value;
            
            WeightedMode = value.WeightedMode;
            TangentMode = value.TangentMode;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(CurveKeyState other)
        {
            return Value.Equals(other.Value) 
                   && Time.Equals(other.Time) 
                   && WeightedMode.Equals(other.WeightedMode) 
                   && TangentMode.Equals(other.TangentMode) 
                   && InTangent.Equals(other.InTangent) 
                   && OutTangent.Equals(other.OutTangent) 
                   && InWeight.Equals(other.InWeight) 
                   && OutWeight.Equals(other.OutWeight);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is CurveKeyState other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode()
        {
            return HashCode.Combine(Value, Time, WeightedMode, TangentMode, InTangent, OutTangent, InWeight, OutWeight);
        }
    }
}