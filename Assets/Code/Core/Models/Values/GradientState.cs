using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Values;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Models.Values
{
    [StructLayout(LayoutKind.Explicit, Size = ByteSize, Pack = BytePack)]
    public unsafe struct GradientState : IEquatable<GradientState>
    {
        [FieldOffset(0)] private byte _alphaLength; // 1 byte
        [FieldOffset(1)] private byte _colorLength; // 1 byte
        [FieldOffset(2)] private GradientInterpolationMode _mode; // 1 byte
        [FieldOffset(3)] private GradientColorSpace _colorSpace; // 1 byte

        [FieldOffset(4)]  private GradientAlphaKeyState _alpha0;
        [FieldOffset(12)] private GradientColorKeyState _color0;
        
        [FieldOffset(36)] private GradientAlphaKeyState _alpha1;
        [FieldOffset(44)] private GradientColorKeyState _color1;
        
        [FieldOffset(68)] private GradientAlphaKeyState _alpha2;
        [FieldOffset(76)] private GradientColorKeyState _color2;
        
        [FieldOffset(100)] private GradientAlphaKeyState _alpha3;
        [FieldOffset(108)] private GradientColorKeyState _color3;
        
        public const int ByteSize = 128;
        public const int BytePack = 64;
        public const byte MaxAlphaLength = GradientValue.MaxCount;
        public const byte MaxColorLength = GradientValue.MaxCount;
        
        private const int KeyAlphaOffset = 4;
        private const int KeyColorOffset = 12;
        private const int KeyStride = 32;
        
        public byte AlphaLength
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _alphaLength;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                Debug.Assert(value < MaxAlphaLength, "Alpha Length out of range");
                _alphaLength = value;
            }
        }
        public byte ColorLength
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _colorLength;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                Debug.Assert(value < MaxColorLength, "Color Length out of range");
                _colorLength = value;
            }
        }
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
        public GradientAlphaKeyState GetAlpha(int index)
        {
            Debug.Assert(index >= 0 && index < AlphaLength, "Index out of range");
            
            fixed (GradientState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (GradientAlphaKeyState*)(pBytes + KeyAlphaOffset + index * KeyStride);
                return *pKey;
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public GradientColorKeyState GetColor(int index)
        {
            Debug.Assert(index >= 0 && index < ColorLength, "Index out of range");
            
            fixed (GradientState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (GradientColorKeyState*)(pBytes + KeyColorOffset + index * KeyStride);
                return *pKey;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAlpha(int index, GradientAlphaKeyState value)
        {
            Debug.Assert(index >= 0 && index < AlphaLength, "Index out of range");
            
            fixed (GradientState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (GradientAlphaKeyState*)(pBytes + KeyAlphaOffset + index * KeyStride);
                *pKey = value;
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetColor(int index, GradientColorKeyState value)
        {
            Debug.Assert(index >= 0 && index < ColorLength, "Index out of range");
            
            fixed (GradientState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (GradientColorKeyState*)(pBytes + KeyColorOffset + index * KeyStride);
                *pKey = value;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref GradientAlphaKeyState GetRefAlpha(int index)
        {
            Debug.Assert(index >= 0 && index < AlphaLength, "Index out of range");
            
            fixed (GradientState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (GradientAlphaKeyState*)(pBytes + KeyAlphaOffset + index * KeyStride);
                return ref *pKey;
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref GradientColorKeyState GetRefColor(int index)
        {
            Debug.Assert(index >= 0 && index < ColorLength, "Index out of range");
            
            fixed (GradientState* pThis = &this)
            {
                var pBytes = (byte*)pThis;
                var pKey = (GradientColorKeyState*)(pBytes + KeyColorOffset + index * KeyStride);
                return ref *pKey;
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clear()
        {
            this = default;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Any() => AlphaLength > 0 || ColorLength > 0;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool All() => AlphaLength == MaxAlphaLength || ColorLength > MaxColorLength;
        
        public static readonly GradientState Default = new();
        
        public GradientState(GradientValue value)
        {
            _alphaLength = (byte)math.min(MaxAlphaLength, value.AlphaKeys.Count);
            _colorLength = (byte)math.min(MaxColorLength, value.ColorKeys.Count);
            _mode = value.Mode;
            _colorSpace = value.ColorSpace;
            
            switch (_alphaLength)
            {
                case 4:
                    _alpha0 = new GradientAlphaKeyState(value.AlphaKeys[0]);
                    _alpha1 = new GradientAlphaKeyState(value.AlphaKeys[1]);
                    _alpha2 = new GradientAlphaKeyState(value.AlphaKeys[2]);
                    _alpha3 = new GradientAlphaKeyState(value.AlphaKeys[3]);
                    break;
                case 3:
                    _alpha0 = new GradientAlphaKeyState(value.AlphaKeys[0]);
                    _alpha1 = new GradientAlphaKeyState(value.AlphaKeys[1]);
                    _alpha2 = new GradientAlphaKeyState(value.AlphaKeys[2]);
                    _alpha3 = default;
                    break;
                case 2:
                    _alpha0 = new GradientAlphaKeyState(value.AlphaKeys[0]);
                    _alpha1 = new GradientAlphaKeyState(value.AlphaKeys[1]);
                    _alpha2 = default;
                    _alpha3 = default;
                    break;
                case 1:
                    _alpha0 = new GradientAlphaKeyState(value.AlphaKeys[0]);
                    _alpha1 = default;
                    _alpha2 = default;
                    _alpha3 = default;
                    break;
                default:
                    _alpha0 = default;
                    _alpha1 = default;
                    _alpha2 = default;
                    _alpha3 = default;
                    break;
            }
            
            switch (_colorLength)
            {
                case 4:
                    _color0 = new GradientColorKeyState(value.ColorKeys[0]);
                    _color1 = new GradientColorKeyState(value.ColorKeys[1]);
                    _color2 = new GradientColorKeyState(value.ColorKeys[2]);
                    _color3 = new GradientColorKeyState(value.ColorKeys[3]);
                    break;
                case 3:
                    _color0 = new GradientColorKeyState(value.ColorKeys[0]);
                    _color1 = new GradientColorKeyState(value.ColorKeys[1]);
                    _color2 = new GradientColorKeyState(value.ColorKeys[2]);
                    _color3 = default;
                    break;
                case 2:
                    _color0 = new GradientColorKeyState(value.ColorKeys[0]);
                    _color1 = new GradientColorKeyState(value.ColorKeys[1]);
                    _color2 = default;
                    _color3 = default;
                    break;
                case 1:
                    _color0 = new GradientColorKeyState(value.ColorKeys[0]);
                    _color1 = default;
                    _color2 = default;
                    _color3 = default;
                    break;
                default:
                    _color0 = default;
                    _color1 = default;
                    _color2 = default;
                    _color3 = default;
                    break;
            }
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