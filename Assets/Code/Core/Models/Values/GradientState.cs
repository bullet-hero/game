using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Values;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public unsafe struct GradientState : IEquatable<GradientState>
    {
        [FieldOffset(0)] private fixed byte _alpha[AlphaByteSize];
        [FieldOffset(AlphaByteSize)] private fixed byte _color[ColorByteSize];
    
        public const int AlphaLength = GradientValue.MaxCount;
        public const int AlphaSize = GradientAlphaKeyState.ByteSize;
        public const int AlphaByteSize = AlphaLength * AlphaSize;
        
        public const int ColorLength = GradientValue.MaxCount;
        public const int ColorSize = GradientColorKeyState.ByteSize;
        public const int ColorByteSize = ColorLength * ColorSize;
        
        public const int ByteSize = AlphaByteSize + ColorByteSize;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public GradientAlphaKeyState GetAlpha(int index)
        {
            Debug.Assert(index is >= 0 and < AlphaLength, "Index out of range");
            fixed (byte* ptr = _alpha)
                return *(GradientAlphaKeyState*)(ptr + index * AlphaSize);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public GradientColorKeyState GetColor(int index)
        {
            Debug.Assert(index is >= 0 and < ColorLength, "Index out of range");
            fixed (byte* ptr = _color)
                return *(GradientColorKeyState*)(ptr + index * ColorSize);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAlpha(int index, GradientAlphaKeyState value)
        {
            Debug.Assert(index is >= 0 and < AlphaLength, "Index out of range");
            fixed (byte* ptr = _alpha)
                *(GradientAlphaKeyState*)(ptr + index * AlphaSize) = value;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetColor(int index, GradientColorKeyState value)
        {
            Debug.Assert(index is >= 0 and < ColorLength, "Index out of range");
            fixed (byte* ptr = _color)
                *(GradientColorKeyState*)(ptr + index * ColorSize) = value;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref GradientAlphaKeyState GetRefAlpha(int index)
        {
            Debug.Assert(index is >= 0 and < AlphaLength, "Index out of range");
            fixed (byte* ptr = _alpha)
                return ref *(GradientAlphaKeyState*)(ptr + index * AlphaSize);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref GradientColorKeyState GetRefColor(int index)
        {
            Debug.Assert(index is >= 0 and < ColorLength, "Index out of range");
            fixed (byte* ptr = _color)
                return ref *(GradientColorKeyState*)(ptr + index * ColorSize);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Span<GradientAlphaKeyState> AsSpanAlpha()
        {
            fixed (byte* ptr = _alpha)
                return new Span<GradientAlphaKeyState>(ptr, AlphaLength);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Span<GradientColorKeyState> AsSpanColor()
        {
            fixed (byte* ptr = _color)
                return new Span<GradientColorKeyState>(ptr, ColorLength);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ReadOnlySpan<CurveKeyState> AsReadOnlySpanAlpha()
        {
            fixed (byte* ptr = _alpha)
                return new ReadOnlySpan<CurveKeyState>(ptr, AlphaLength);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ReadOnlySpan<CurveKeyState> AsReadOnlySpanColor()
        {
            fixed (byte* ptr = _color)
                return new ReadOnlySpan<CurveKeyState>(ptr, ColorLength);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            ClearAlpha();
            ClearColor();
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ClearAlpha()
        {
            fixed (byte* ptr = _alpha)
                UnsafeUtility.MemClear(ptr, AlphaByteSize);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ClearColor()
        {
            fixed (byte* ptr = _color)
                UnsafeUtility.MemClear(ptr, ColorByteSize);
        }

        public bool Any()
        {
            return GetAlpha(0).Active || GetColor(0).Active ||
                   GetAlpha(1).Active || GetColor(1).Active ||
                   GetAlpha(2).Active || GetColor(2).Active ||
                   GetAlpha(3).Active || GetColor(3).Active;
        }
        public bool All()
        {
            return GetAlpha(0).Active && GetColor(0).Active &&
                   GetAlpha(1).Active && GetColor(1).Active &&
                   GetAlpha(2).Active && GetColor(2).Active &&
                   GetAlpha(3).Active && GetColor(3).Active;
        }
        
        public static readonly GradientState Default = new();
        
        public GradientState(GradientValue value)
        {
            for (var index = 0; index < AlphaLength; index++)
                SetAlpha(index, new GradientAlphaKeyState(value.AlphaKeys[index]));
            for (var index = 0; index < ColorLength; index++)
                SetColor(index, new GradientColorKeyState(value.ColorKeys[index]));
        }

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(GradientState other)
        {
            for (var i = 0; i < AlphaLength; i++)
                if (!GetAlpha(i).Equals(other.GetAlpha(i))) return false;
            for (var i = 0; i < ColorLength; i++)
                if (!GetColor(i).Equals(other.GetColor(i))) return false;
            return true;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is GradientState other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode()
        {
            return HashCode.Combine(GetAlpha(0), GetAlpha(1), GetAlpha(2), GetAlpha(3),
                GetColor(0), GetColor(1), GetColor(2), GetColor(3));
        }
    }
}