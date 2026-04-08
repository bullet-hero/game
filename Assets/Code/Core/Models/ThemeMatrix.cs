using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Shared;
using BHSDK.Models.Objects;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
// ReSharper disable InconsistentNaming

namespace Core.Models
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public unsafe struct ThemeMatrix
    {
        [FieldOffset(0)] private fixed byte _data[ByteSize];
    
        public const int Length = Theme.Count;
        public const int ByteSize = Length * color.size;
        
        public float4 this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Get(index);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Set(index, value);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 Get(int index)
        {
            Debug.Assert(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                return *(float4*)(ptr + index * color.size);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, float4 value)
        {
            Debug.Assert(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                *(float4*)(ptr + index * color.size) = value;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref float4 GetRef(int index)
        {
            Debug.Assert(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                return ref *(float4*)(ptr + index * color.size);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(float4 color)
        {
            for (var index = 0; index < Length; index++)
                Set(index, color);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(Theme theme)
        {
            for (var index = 0; index < Length; index++)
            {
                var value = theme.Matrix[index];
                Set(index, new float4(value.R, value.G, value.B, value.A));
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(ReadOnlySpan<float4> data)
        {
            Debug.Assert(data.Length == Length, "data length doesn't match with length of ThemeMatrix");
            for (var index = 0; index < Length; index++)
                Set(index, data[index]);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(Span<float4> data)
        {
            Debug.Assert(data.Length == Length, "data length doesn't match with length of ThemeMatrix");
            for (var index = 0; index < Length; index++)
                Set(index, data[index]);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(ThemeMatrix matrix)
        {
            fixed (byte* ptr = _data)
                UnsafeUtility.MemCpy(ptr, matrix._data, ByteSize);
        }

        public static readonly ThemeMatrix Default = new(color.white);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix lerp(ThemeMatrix start, ThemeMatrix end, float t) { return start + t * (end - start); }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator + (ThemeMatrix lhs, ThemeMatrix rhs)
        {
            Span<float4> data = stackalloc float4[Length];
            for (var index = 0; index < Length; index++)
                data[index] = lhs.Get(index) + rhs.Get(index);
            
            return new ThemeMatrix(data);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator - (ThemeMatrix lhs, ThemeMatrix rhs)
        {
            Span<float4> data = stackalloc float4[Length];
            for (var index = 0; index < Length; index++)
                data[index] = lhs.Get(index) - rhs.Get(index);
            
            return new ThemeMatrix(data);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator * (ThemeMatrix lhs, ThemeMatrix rhs)
        {
            Span<float4> data = stackalloc float4[Length];
            for (var index = 0; index < Length; index++)
                data[index] = lhs.Get(index) * rhs.Get(index);
            
            return new ThemeMatrix(data);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator / (ThemeMatrix lhs, ThemeMatrix rhs)
        {
            Span<float4> data = stackalloc float4[Length];
            for (var index = 0; index < Length; index++)
                data[index] = lhs.Get(index) / rhs.Get(index);
            
            return new ThemeMatrix(data);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator * (ThemeMatrix lhs, float rhs)
        {
            Span<float4> data = stackalloc float4[Length];
            for (var index = 0; index < Length; index++)
                data[index] = lhs.Get(index) * rhs;
            
            return new ThemeMatrix(data);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator * (float lhs, ThemeMatrix rhs)
        {
            Span<float4> data = stackalloc float4[Length];
            for (var index = 0; index < Length; index++)
                data[index] = lhs * rhs.Get(index);
            
            return new ThemeMatrix(data);
        }
    }
}