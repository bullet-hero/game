using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Values;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

// ReSharper disable InconsistentNaming

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize, Pack = BytePack)]
    public unsafe struct CurveState : IEquatable<CurveState>
    {
        [FieldOffset(0)] private byte _length; // 1 byte
        [FieldOffset(1)] private CurveWrapMode _preWrapMode; // 1 byte
        [FieldOffset(2)] private CurveWrapMode _postWrapMode; // 1 byte
        [FieldOffset(4)] private CurveKeyState _key0;
        [FieldOffset(36)] private CurveKeyState _key1;
        [FieldOffset(68)] private CurveKeyState _key2;
        [FieldOffset(100)] private CurveKeyState _key3;
        
        public const int ByteSize = 128;
        public const int BytePack = 64;
        public const byte MaxLength = CurveValue.MaxCount;

        private const int KeyOffset = 4;
        private const int KeyStride = 32;

        public byte Length
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _length;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                Debug.Assert(value < MaxLength, "Length out of range");
                _length = value;
            }
        }
        public CurveWrapMode PreWrapMode
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _preWrapMode;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _preWrapMode = value;
        }
        public CurveWrapMode PostWrapMode
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _postWrapMode;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _postWrapMode = value;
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
            Debug.Assert(index >= 0 && index < Length, "Index out of range");
            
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
            Debug.Assert(index >= 0 && index < Length, "Index out of range");
            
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
            Debug.Assert(index >= 0 && index < Length, "Index out of range");
            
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
            _preWrapMode = value.PreWrapMode;
            _postWrapMode = value.PostWrapMode;
            _length = (byte)math.min(MaxLength, value.KeyFrames.Count);

            switch (_length)
            {
                case 4:
                    _key0 = new CurveKeyState(value.KeyFrames[0]);
                    _key1 = new CurveKeyState(value.KeyFrames[1]);
                    _key2 = new CurveKeyState(value.KeyFrames[2]);
                    _key3 = new CurveKeyState(value.KeyFrames[3]);
                    break;
                case 3:
                    _key0 = new CurveKeyState(value.KeyFrames[0]);
                    _key1 = new CurveKeyState(value.KeyFrames[1]);
                    _key2 = new CurveKeyState(value.KeyFrames[2]);
                    _key3 = default;
                    break;
                case 2:
                    _key0 = new CurveKeyState(value.KeyFrames[0]);
                    _key1 = new CurveKeyState(value.KeyFrames[1]);
                    _key2 = default;
                    _key3 = default;
                    break;
                case 1:
                    _key0 = new CurveKeyState(value.KeyFrames[0]);
                    _key1 = default;
                    _key2 = default;
                    _key3 = default;
                    break;
                default:
                    _key0 = default;
                    _key1 = default;
                    _key2 = default;
                    _key3 = default;
                    break;
            }
        }

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(CurveState other)
        {
            for (var i = 0; i < _length; i++)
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