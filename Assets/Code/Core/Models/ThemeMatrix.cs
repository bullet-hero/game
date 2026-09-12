using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK;
using BH.SDK.Models.Data;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Assertions;

// ReSharper disable InconsistentNaming

namespace BH.Core.Models
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public unsafe struct ThemeMatrix
    {
        [FieldOffset(0)] private fixed byte _data[ByteSize];
    
        public const int Length = ValueRules.ThemeCount;
        public const int ElementSize = color.ByteSize;
        public const int ByteSize = Length * ElementSize;
        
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
            Assert.IsTrue(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                return *(float4*)(ptr + index * ElementSize);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, float4 value)
        {
            Assert.IsTrue(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                *(float4*)(ptr + index * ElementSize) = value;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        // [UnscopedRef]
        public ref float4 GetRef(int index)
        {
            Assert.IsTrue(index is >= 0 and < Length, "Index out of range");
            fixed (byte* ptr = _data)
                return ref *(float4*)(ptr + index * ElementSize);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Span<float4> AsSpan()
        {
            fixed (byte* ptr = _data)
                return new Span<float4>(ptr, Length);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ReadOnlySpan<float4> AsReadOnlySpan()
        {
            fixed (byte* ptr = _data)
                return new ReadOnlySpan<float4>(ptr, Length);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            fixed (byte* ptr = _data)
                UnsafeUtility.MemClear(ptr, ByteSize);
        }

        public static readonly ThemeMatrix Default = new(color.white);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(float4 color)
        {
            for (var index = 0; index < Length; index++)
                Set(index, color);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(ThemeData theme)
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
            Assert.IsTrue(data.Length == Length, "data length doesn't match with length of ThemeMatrix");
            for (var index = 0; index < Length; index++)
                Set(index, data[index]);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(Span<float4> data)
        {
            Assert.IsTrue(data.Length == Length, "data length doesn't match with length of ThemeMatrix");
            for (var index = 0; index < Length; index++)
                Set(index, data[index]);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ThemeMatrix(ThemeMatrix matrix)
        {
            fixed (byte* ptr = _data)
                UnsafeUtility.MemCpy(ptr, matrix._data, ByteSize);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix lerp(ThemeMatrix start, ThemeMatrix end, float t)
        {
            var result = new ThemeMatrix();
            for (var index = 0; index < Length; index++)
            {
                var startValue = start.Get(index);
                var endValue = end.Get(index);
                result[index] = startValue + t * (endValue - startValue);
            }
            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator + (ThemeMatrix lhs, ThemeMatrix rhs)
        {
            var result = new ThemeMatrix();
            for (var index = 0; index < Length; index++)
                result[index] = lhs.Get(index) + rhs.Get(index);
            return result;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator - (ThemeMatrix lhs, ThemeMatrix rhs)
        {
            var result = new ThemeMatrix();
            for (var index = 0; index < Length; index++)
                result[index] = lhs.Get(index) - rhs.Get(index);
            return result;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator * (ThemeMatrix lhs, ThemeMatrix rhs)
        {
            var result = new ThemeMatrix();
            for (var index = 0; index < Length; index++)
                result[index] = lhs.Get(index) * rhs.Get(index);
            return result;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator / (ThemeMatrix lhs, ThemeMatrix rhs)
        {
            var result = new ThemeMatrix();
            for (var index = 0; index < Length; index++)
                result[index] = lhs.Get(index) / rhs.Get(index);
            return result;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator * (ThemeMatrix lhs, float rhs)
        {
            var result = new ThemeMatrix();
            for (var index = 0; index < Length; index++)
                result[index] = lhs.Get(index) * rhs;
            return result;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ThemeMatrix operator * (float lhs, ThemeMatrix rhs)
        {
            var result = new ThemeMatrix();
            for (var index = 0; index < Length; index++)
                result[index] = lhs * rhs.Get(index);
            return result;
        }
    }
}