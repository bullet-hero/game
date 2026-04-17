using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
// ReSharper disable InconsistentNaming

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public unsafe struct CurveState : IEquatable<CurveState>
    {
        // TODO replace to key0...key3 and get this with "&this"
        [FieldOffset(0)] private fixed byte _data[DataByteSize];
        [FieldOffset(Offset_PreWrapMode)] private CurveWrapMode _preWrapMode; // 1 byte
        [FieldOffset(Offset_PostWrapMode)] private CurveWrapMode _postWrapMode; // 1 byte
    
        public const int Length = CurveValue.MaxCount; // 4
        public const int ElementSize = CurveKeyState.ByteSize;
        public const int DataByteSize = Length * ElementSize;
        public const int Offset_PreWrapMode = DataByteSize;
        public const int Offset_PostWrapMode = Offset_PreWrapMode + 1;
        public const int ByteSize = Offset_PostWrapMode + 1 + 2; // 2 padding

        public CurveKeyState this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Get(index);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Set(index, value);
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
            ref var value0 = ref GetRef(0);
            if (value0.Active) return true;
            ref var value1 = ref GetRef(1);
            if (value1.Active) return true;
            ref var value2 = ref GetRef(2);
            if (value2.Active) return true;
            ref var value3 = ref GetRef(3);
            if (value3.Active) return true;
            
            return false;
        }
        public bool All()
        {
            ref var value0 = ref GetRef(0);
            if (!value0.Active) return false;
            ref var value1 = ref GetRef(1);
            if (!value1.Active) return false;
            ref var value2 = ref GetRef(2);
            if (!value2.Active) return false;
            ref var value3 = ref GetRef(3);
            if (!value3.Active) return false;
            
            return true;
        }
        
        public static readonly CurveState Default = new();
        
        public CurveState(CurveValue value)
        {
            _preWrapMode = value.PreWrapMode;
            _postWrapMode = value.PostWrapMode;
            var length = math.min(Length, value.KeyFrames.Count);
            for (var index = 0; index < length; index++)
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