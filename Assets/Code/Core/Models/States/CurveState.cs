using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Serialization;

// ReSharper disable InconsistentNaming

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Explicit, Size = ByteSize, Pack = BytePack)]
    public unsafe struct CurveState : IEquatable<CurveState>
    {
        [FormerlySerializedAs("Length")]
        [FieldOffset(0)] [SerializeField] private byte length; // 1 byte
        [FormerlySerializedAs("PreWrapMode")]
        [FieldOffset(1)] [SerializeField] private CurveWrapMode preWrapMode; // 1 byte
        [FormerlySerializedAs("PostWrapMode")]
        [FieldOffset(2)] [SerializeField] private CurveWrapMode postWrapMode; // 1 byte
        
        [FormerlySerializedAs("Key0")]
        [FieldOffset(4)] [SerializeField] private CurveKeyState key0;
        [FormerlySerializedAs("Key1")]
        [FieldOffset(36)] [SerializeField] private CurveKeyState key1;
        [FormerlySerializedAs("Key2")]
        [FieldOffset(68)] [SerializeField] private CurveKeyState key2;
        [FormerlySerializedAs("Key3")]
        [FieldOffset(100)] [SerializeField] private CurveKeyState key3;
        
        public const int ByteSize = 128;
        public const int BytePack = 64;
        public const byte MaxLength = ValueRules.MaxCurveKeys;

        private const int KeyOffset = 4;
        private const int KeyStride = 32;

        public byte Length
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => length;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                Assert.IsTrue(value < MaxLength, "Length out of range");
                length = value;
            }
        }
        public CurveWrapMode PreWrapMode
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => preWrapMode;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => preWrapMode = value;
        }
        public CurveWrapMode PostWrapMode
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => postWrapMode;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => postWrapMode = value;
        }
        public CurveKeyState this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Get(index);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Set(index, value);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CurveKeyState Get(int index)
        {
            Assert.IsTrue(index >= 0 && index < Length, "Index out of range");
            
            fixed (CurveState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (CurveKeyState*)(pBytes + KeyOffset + index * KeyStride);
                return *pKey;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, CurveKeyState value)
        {
            Assert.IsTrue(index >= 0 && index < Length, "Index out of range");
            
            fixed (CurveState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (CurveKeyState*)(pBytes + KeyOffset + index * KeyStride);
                *pKey = value;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref CurveKeyState GetRef(int index)
        {
            Assert.IsTrue(index >= 0 && index < Length, "Index out of range");
            
            fixed (CurveState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (CurveKeyState*)(pBytes + KeyOffset + index * KeyStride);
                return ref *pKey;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            this = default;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Any() => Length > 0;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool All() => Length == MaxLength;
        
        public static readonly CurveState Default = new();
        
        public CurveState(CurveValue value)
        {
            this = default;
            preWrapMode = value.PreWrapMode;
            postWrapMode = value.PostWrapMode;
            length = (byte)math.min(MaxLength, value.KeyFrames.Count);

            for (var i = 0; i < length; i++)
                Set(i, new CurveKeyState(value.KeyFrames[i]));
        }
        public CurveState(ReadOnlySpan<CurveKeyState> keys,
            CurveWrapMode preWrapMode = CurveWrapMode.Default,
            CurveWrapMode postWrapMode = CurveWrapMode.Default)
        {
            this = default;
            this.preWrapMode = preWrapMode;
            this.postWrapMode = postWrapMode;
            length = (byte)math.min(MaxLength, keys.Length);
            
            for (var i = 0; i < length; i++)
                Set(i, keys[i]);
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(CurveState other)
        {
            for (var i = 0; i < length; i++)
                if (!Get(i).Equals(other.Get(i))) return false;
            return true;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is CurveState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode()
        {
            return HashCode.Combine(Get(0), Get(1), Get(2), Get(3));
        }
    }
}