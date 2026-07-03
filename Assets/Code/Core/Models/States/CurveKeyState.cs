using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Values;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Explicit, Size = ByteSize, Pack = BytePack)]
    public struct CurveKeyState : IEquatable<CurveKeyState>
    {
        // size = 28 bytes, elements size = 26 bytes, padding = 2 bytes
        public const int ByteSize = 28;
        public const int BytePack = 4;
        
        [FormerlySerializedAs("Value")]
        [FieldOffset(0)] public float value; // 4 bytes
        [FormerlySerializedAs("Time")]
        [FieldOffset(4)] public float time; // 4 bytes
        [FormerlySerializedAs("WeightedMode")]
        [FieldOffset(8)] public CurveWeightedMode weightedMode; // 1 byte
        [FormerlySerializedAs("TangentMode")]
        [FieldOffset(9)] public CurveTangentMode tangentMode; // 1 byte
        
        [FormerlySerializedAs("InTangent")]
        [FieldOffset(12)] public float inTangent; // 4 bytes
        [FormerlySerializedAs("OutTangent")]
        [FieldOffset(16)] public float outTangent; // 4 bytes
        [FormerlySerializedAs("InWeight")]
        [FieldOffset(20)] public float inWeight; // 4 bytes
        [FormerlySerializedAs("OutWeight")]
        [FieldOffset(24)] public float outWeight; // 4 bytes

        public static CurveKeyState Default = new()
        {
            value = 0f,
            time = 0f,
            weightedMode = CurveWeightedMode.None,
            tangentMode = CurveTangentMode.Free,
            
            inTangent = 0f,
            outTangent = 0f,
            inWeight = 0f,
            outWeight = 0f,
        };
        
        public CurveKeyState(CurveKeyframeValue value)
        {
            this.value = value.Value;
            time = value.Time;
            inTangent = value.InTangent;
            outTangent = value.OutTangent;
            inWeight = value.InWeight;
            outWeight = value.OutWeight;
            
            weightedMode = value.WeightedMode;
            tangentMode = value.TangentMode;
        }
        public CurveKeyState(float value, float time,
            CurveWeightedMode weightedMode, CurveTangentMode tangentMode,
            float inTangent, float outTangent, float inWeight, float outWeight)
        {
            this.value = value;
            this.time = time;
            this.weightedMode = weightedMode;
            this.tangentMode = tangentMode;
            this.inTangent = inTangent;
            this.outTangent = outTangent;
            this.inWeight = inWeight;
            this.outWeight = outWeight;
        }
        public CurveKeyState(float value, float time,
            CurveWeightedMode weightedMode, CurveTangentMode tangentMode)
        {
            this.value = value;
            this.time = time;
            this.weightedMode = weightedMode;
            this.tangentMode = tangentMode;
            inTangent = 0f;
            outTangent = 0f;
            inWeight = 0f;
            outWeight = 0f;
        }
        public CurveKeyState(float value, float time)
        {
            this.value = value;
            this.time = time;
            weightedMode = CurveWeightedMode.None;
            tangentMode = CurveTangentMode.Free;
            inTangent = 0f;
            outTangent = 0f;
            inWeight = 0f;
            outWeight = 0f;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(CurveKeyState other)
        {
            return value.Equals(other.value) 
                   && time.Equals(other.time) 
                   && weightedMode.Equals(other.weightedMode) 
                   && tangentMode.Equals(other.tangentMode) 
                   && inTangent.Equals(other.inTangent) 
                   && outTangent.Equals(other.outTangent) 
                   && inWeight.Equals(other.inWeight) 
                   && outWeight.Equals(other.outWeight);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is CurveKeyState other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode()
        {
            return HashCode.Combine(value, time, weightedMode, tangentMode, inTangent, outTangent, inWeight, outWeight);
        }
    }
}