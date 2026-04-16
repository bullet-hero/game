using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Values;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public unsafe struct CurveState : IEquatable<CurveState>
    {
        [FieldOffset(0)] private fixed byte _data[ByteSize];
    
        public const int Length = CurveValue.MaxCount; // 4
        public const int ElementSize = CurveKeyState.ByteSize;
        public const int ByteSize = Length * ElementSize;
        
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
            Debug.Assert(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                return *(CurveKeyState*)(ptr + index * ElementSize);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, CurveKeyState value)
        {
            Debug.Assert(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                *(CurveKeyState*)(ptr + index * ElementSize) = value;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref CurveKeyState GetRef(int index)
        {
            Debug.Assert(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                return ref *(CurveKeyState*)(ptr + index * ElementSize);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Span<CurveKeyState> AsSpan()
        {
            fixed (byte* ptr = _data)
                return new Span<CurveKeyState>(ptr, Length);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ReadOnlySpan<CurveKeyState> AsReadOnlySpan()
        {
            fixed (byte* ptr = _data)
                return new ReadOnlySpan<CurveKeyState>(ptr, Length);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            fixed (byte* ptr = _data)
                UnsafeUtility.MemClear(ptr, ByteSize);
        }

        public bool Any()
        {
            return Get(0).Active ||
                   Get(1).Active ||
                   Get(2).Active ||
                   Get(3).Active;
        }
        public bool All()
        {
            return Get(0).Active &&
                   Get(1).Active &&
                   Get(2).Active &&
                   Get(3).Active;
        }
        
        public static readonly CurveState Default = new();
        
        public CurveState(CurveValue value)
        {
            for (var index = 0; index < Length; index++)
                Set(index, new CurveKeyState(value.KeyFrames[index]));
        }

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(CurveState other)
        {
            for (var i = 0; i < Length; i++)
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