using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize)]
    public unsafe struct GradientState : IEquatable<GradientState>
    {
        // TODO replace to color0...color3 and alpha0...alpha3 and get this with "&this"
        [FieldOffset(0)] private fixed byte _color[ColorByteSize];
        [FieldOffset(ColorByteSize)] private fixed byte _alpha[AlphaByteSize];
        [FieldOffset(Offset_Mode)] private GradientInterpolationMode _mode; // 1 byte
        [FieldOffset(Offset_ColorSpace)] private GradientColorSpace _colorSpace; // 1 byte
        
        public const int ColorLength = GradientValue.MaxCount;
        public const int ColorSize = GradientColorKeyState.ByteSize;
        public const int ColorByteSize = ColorLength * ColorSize;
    
        public const int AlphaLength = GradientValue.MaxCount;
        public const int AlphaSize = GradientAlphaKeyState.ByteSize;
        public const int AlphaByteSize = AlphaLength * AlphaSize;

        public const int Offset_Mode = ColorByteSize + AlphaByteSize;
        public const int Offset_ColorSpace = Offset_Mode + 1;
        
        public const int ByteSize = Offset_ColorSpace + 1 + 2; // 2 padding
        
        public GradientInterpolationMode Mode
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _mode;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _mode = value;
        }
        public GradientColorSpace ColorSpace
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _colorSpace;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _colorSpace = value;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public GradientColorKeyState GetColor(int index)
        {
            Debug.Assert(index is >= 0 and < ColorLength, "Index out of range");
            fixed (byte* ptr = _color)
                return *(GradientColorKeyState*)(ptr + index * ColorSize);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public GradientAlphaKeyState GetAlpha(int index)
        {
            Debug.Assert(index is >= 0 and < AlphaLength, "Index out of range");
            fixed (byte* ptr = _alpha)
                return *(GradientAlphaKeyState*)(ptr + index * AlphaSize);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetColor(int index, GradientColorKeyState value)
        {
            Debug.Assert(index is >= 0 and < ColorLength, "Index out of range");
            fixed (byte* ptr = _color)
                *(GradientColorKeyState*)(ptr + index * ColorSize) = value;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAlpha(int index, GradientAlphaKeyState value)
        {
            Debug.Assert(index is >= 0 and < AlphaLength, "Index out of range");
            fixed (byte* ptr = _alpha)
                *(GradientAlphaKeyState*)(ptr + index * AlphaSize) = value;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref GradientColorKeyState GetRefColor(int index)
        {
            Debug.Assert(index is >= 0 and < ColorLength, "Index out of range");
            fixed (byte* ptr = _color)
                return ref *(GradientColorKeyState*)(ptr + index * ColorSize);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref GradientAlphaKeyState GetRefAlpha(int index)
        {
            Debug.Assert(index is >= 0 and < AlphaLength, "Index out of range");
            fixed (byte* ptr = _alpha)
                return ref *(GradientAlphaKeyState*)(ptr + index * AlphaSize);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Span<GradientColorKeyState> AsSpanColor()
        {
            fixed (byte* ptr = _color)
                return new Span<GradientColorKeyState>(ptr, ColorLength);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Span<GradientAlphaKeyState> AsSpanAlpha()
        {
            fixed (byte* ptr = _alpha)
                return new Span<GradientAlphaKeyState>(ptr, AlphaLength);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ReadOnlySpan<CurveKeyState> AsReadOnlySpanColor()
        {
            fixed (byte* ptr = _color)
                return new ReadOnlySpan<CurveKeyState>(ptr, ColorLength);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ReadOnlySpan<CurveKeyState> AsReadOnlySpanAlpha()
        {
            fixed (byte* ptr = _alpha)
                return new ReadOnlySpan<CurveKeyState>(ptr, AlphaLength);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            ClearColor();
            ClearAlpha();
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ClearColor()
        {
            fixed (byte* ptr = _color)
                UnsafeUtility.MemClear(ptr, ColorByteSize);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ClearAlpha()
        {
            fixed (byte* ptr = _alpha)
                UnsafeUtility.MemClear(ptr, AlphaByteSize);
        }

        public bool Any()
        {
            ref var color0 = ref GetRefColor(0);
            if (color0.Active) return true;
            ref var alpha0 = ref GetRefAlpha(0);
            if (alpha0.Active) return true;
            
            ref var color1 = ref GetRefColor(1);
            if (color1.Active) return true;
            ref var alpha1 = ref GetRefAlpha(1);
            if (alpha1.Active) return true;
            
            ref var color2 = ref GetRefColor(2);
            if (color2.Active) return true;
            ref var alpha2 = ref GetRefAlpha(2);
            if (alpha2.Active) return true;
            
            ref var color3 = ref GetRefColor(3);
            if (color3.Active) return true;
            ref var alpha3 = ref GetRefAlpha(3);
            if (alpha3.Active) return true;

            return false;
        }
        public bool All()
        {
            ref var color0 = ref GetRefColor(0);
            if (!color0.Active) return false;
            ref var alpha0 = ref GetRefAlpha(0);
            if (!alpha0.Active) return false;
            
            ref var color1 = ref GetRefColor(1);
            if (!color1.Active) return false;
            ref var alpha1 = ref GetRefAlpha(1);
            if (!alpha1.Active) return false;
            
            ref var color2 = ref GetRefColor(2);
            if (!color2.Active) return false;
            ref var alpha2 = ref GetRefAlpha(2);
            if (!alpha2.Active) return false;
            
            ref var color3 = ref GetRefColor(3);
            if (!color3.Active) return false;
            ref var alpha3 = ref GetRefAlpha(3);
            if (!alpha3.Active) return false;

            return true;
        }
        
        public static readonly GradientState Default = new();
        
        public GradientState(GradientValue value)
        {
            _mode = value.Mode;
            _colorSpace = value.ColorSpace;
            var colorLength = math.min(ColorLength, value.ColorKeys.Count);
            var alphaLength = math.min(ColorLength, value.AlphaKeys.Count);
            for (var index = 0; index < colorLength; index++)
                SetColor(index, new GradientColorKeyState(value.ColorKeys[index]));
            for (var index = 0; index < alphaLength; index++)
                SetAlpha(index, new GradientAlphaKeyState(value.AlphaKeys[index]));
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