using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct CurveKeyState : IEquatable<CurveKeyState>
    {
        // size = 28 bytes, elements size = 27 bytes, padding = 1 bytes
        public const int ByteSize = 28;
        
        public float Value; // 4 bytes
        public float Time; // 4 bytes
        public float InTangent; // 4 bytes
        public float OutTangent; // 4 bytes
        public float InWeight; // 4 bytes
        public float OutWeight; // 4 bytes
        
        public CurveWeightedMode WeightedMode; // 1 byte
        public CurveTangentMode TangentMode; // 1 byte
        public bool Active; // 1 byte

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
            Active = true;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(CurveKeyState other)
        {
            if (!Active) return Active == other.Active;
            return Active == other.Active 
                   && Value.Equals(other.Value) 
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
            var parameters = HashCode.Combine(WeightedMode, TangentMode, InTangent, OutTangent, InWeight, OutWeight);
            return HashCode.Combine(Active, Value, Time, parameters);
        }
    }
}