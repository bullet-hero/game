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

namespace BH.Core.Models.States
{
    [Serializable]
    [StructLayout(LayoutKind.Explicit, Size = ByteSize, Pack = BytePack)]
    public unsafe struct GradientState : IEquatable<GradientState>
    {
        [FormerlySerializedAs("AlphaLength")]
        [FieldOffset(0)] [SerializeField] private byte alphaLength; // 1 byte
        [FormerlySerializedAs("ColorLength")]
        [FieldOffset(1)] [SerializeField] private byte colorLength; // 1 byte
        [FormerlySerializedAs("Mode")]
        [FieldOffset(2)] [SerializeField] private GradientInterpolationMode mode; // 1 byte
        [FormerlySerializedAs("ColorSpace")]
        [FieldOffset(3)] [SerializeField] private GradientColorSpace colorSpace; // 1 byte

        [FormerlySerializedAs("Alpha0")]
        [FieldOffset(4)]  [SerializeField] private GradientAlphaKeyState alpha0;
        [FormerlySerializedAs("Color0")]
        [FieldOffset(12)] [SerializeField] private GradientColorKeyState color0;
        
        [FormerlySerializedAs("Alpha1")]
        [FieldOffset(36)] [SerializeField] private GradientAlphaKeyState alpha1;
        [FormerlySerializedAs("Color1")]
        [FieldOffset(44)] [SerializeField] private GradientColorKeyState color1;
        
        [FormerlySerializedAs("Alpha2")]
        [FieldOffset(68)] [SerializeField] private GradientAlphaKeyState alpha2;
        [FormerlySerializedAs("Color2")]
        [FieldOffset(76)] [SerializeField] private GradientColorKeyState color2;
        
        [FormerlySerializedAs("Alpha3")]
        [FieldOffset(100)] [SerializeField] private GradientAlphaKeyState alpha3;
        [FormerlySerializedAs("Color3")]
        [FieldOffset(108)] [SerializeField] private GradientColorKeyState color3;
        
        public const int ByteSize = 128;
        public const int BytePack = 64;
        public const byte MaxAlphaLength = ValueRules.MaxGradientKeys;
        public const byte MaxColorLength = ValueRules.MaxGradientKeys;
        
        private const int KeyAlphaOffset = 4;
        private const int KeyColorOffset = 12;
        private const int KeyStride = 32;
        
        public byte AlphaLength
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => alphaLength;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                Assert.IsTrue(value < MaxAlphaLength, "Alpha Length out of range");
                alphaLength = value;
            }
        }
        public byte ColorLength
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => colorLength;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                Assert.IsTrue(value < MaxColorLength, "Color Length out of range");
                colorLength = value;
            }
        }
        public GradientInterpolationMode Mode
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => mode;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => mode = value;
        }
        public GradientColorSpace ColorSpace
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => colorSpace;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => colorSpace = value;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public GradientAlphaKeyState GetAlpha(int index)
        {
            Assert.IsTrue(index >= 0 && index < AlphaLength, "Index out of range");
            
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
            Assert.IsTrue(index >= 0 && index < ColorLength, "Index out of range");
            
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
            Assert.IsTrue(index >= 0 && index < AlphaLength, "Index out of range");
            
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
            Assert.IsTrue(index >= 0 && index < ColorLength, "Index out of range");
            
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
            Assert.IsTrue(index >= 0 && index < AlphaLength, "Index out of range");
            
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
            Assert.IsTrue(index >= 0 && index < ColorLength, "Index out of range");
            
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
            this = default;
            alphaLength = (byte)math.min(MaxAlphaLength, value.AlphaKeys.Count);
            colorLength = (byte)math.min(MaxColorLength, value.ColorKeys.Count);
            mode = value.Mode;
            colorSpace = value.ColorSpace;
            
            for (var i = 0; i < alphaLength; i++)
                SetAlpha(i, new GradientAlphaKeyState(value.AlphaKeys[i]));
            for (var i = 0; i < colorLength; i++)
                SetColor(i, new GradientColorKeyState(value.ColorKeys[i]));
        }
        public GradientState(ReadOnlySpan<GradientAlphaKeyState> alphaKeys, ReadOnlySpan<GradientColorKeyState> colorKeys,
            GradientInterpolationMode mode = GradientInterpolationMode.PerceptualBlend,
            GradientColorSpace colorSpace = GradientColorSpace.Linear)
        {
            this = default;
            alphaLength = (byte)math.min(MaxAlphaLength, alphaKeys.Length);
            colorLength = (byte)math.min(MaxColorLength, colorKeys.Length);
            this.mode = mode;
            this.colorSpace = colorSpace;

            for (var i = 0; i < alphaLength; i++)
                SetAlpha(i, alphaKeys[i]);
            for (var i = 0; i < colorLength; i++)
                SetColor(i, colorKeys[i]);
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