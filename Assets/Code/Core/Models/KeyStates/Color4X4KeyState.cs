using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Keyframes;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct Color4X4KeyState : IKeyframeState, IColor4X4State
    {
        // size = 160 bytes, elements size = 157 bytes, padding = 3 bytes
        public const int ByteSize = 160;
        
        [FormerlySerializedAs("ValueBL1")]
        public float4 valueBL1; // 16 bytes
        [FormerlySerializedAs("ValueBL2")]
        public float4 valueBL2; // 16 bytes
        [FormerlySerializedAs("ValueBR1")]
        public float4 valueBR1; // 16 bytes
        [FormerlySerializedAs("ValueBR2")]
        public float4 valueBR2; // 16 bytes
        [FormerlySerializedAs("ValueTL1")]
        public float4 valueTL1; // 16 bytes
        [FormerlySerializedAs("ValueTL2")]
        public float4 valueTL2; // 16 bytes
        [FormerlySerializedAs("ValueTR1")]
        public float4 valueTR1; // 16 bytes
        [FormerlySerializedAs("ValueTR2")]
        public float4 valueTR2; // 16 bytes
        
        [FormerlySerializedAs("AdditionalBL")]
        public int additionalBL; // 4 bytes
        [FormerlySerializedAs("AdditionalBR")]
        public int additionalBR; // 4 bytes
        [FormerlySerializedAs("AdditionalTL")]
        public int additionalTL; // 4 bytes
        [FormerlySerializedAs("AdditionalTR")]
        public int additionalTR; // 4 bytes
        [FormerlySerializedAs("Frame")]
        public int frame; // 4 bytes
        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        
        [FormerlySerializedAs("TypeBL")]
        public ColorType typeBL; // 1 byte
        [FormerlySerializedAs("TypeBR")]
        public ColorType typeBR; // 1 byte
        [FormerlySerializedAs("TypeTL")]
        public ColorType typeTL; // 1 byte
        [FormerlySerializedAs("TypeTR")]
        public ColorType typeTR; // 1 byte
        [FormerlySerializedAs("Ease")]
        public EaseType ease; // 1 byte
        

        public Color4X4KeyState(IColor4X4Key color, int framerate)
        {
            this = default;
            
            frame = color.Frame;
            time = FrameUtils.ToTime(color.Frame, framerate);
            ease = color.Ease;

            switch (color.GetModelType())
            {
                case Color4X4KeyType.Value:
                {
                    var colorKey = (Color4Key)color;
                    
                    SetColorImpl(ref typeBL, ref valueBL1, ref valueBL2, ref additionalBL, colorKey.Value);
                    SetColorImpl(ref typeBR, ref valueBR1, ref valueBR2, ref additionalBR, colorKey.Value);
                    SetColorImpl(ref typeTL, ref valueTL1, ref valueTL2, ref additionalTL, colorKey.Value);
                    SetColorImpl(ref typeTR, ref valueTR1, ref valueTR2, ref additionalTR, colorKey.Value);
                    break;
                }
                case Color4X4KeyType.Horizontal:
                {
                    var colorHorizontalKey = (ColorHorizontalKey)color;
                    
                    SetColorImpl(ref typeBL, ref valueBL1, ref valueBL2, ref additionalBL, colorHorizontalKey.Color4Left);
                    SetColorImpl(ref typeBR, ref valueBR1, ref valueBR2, ref additionalBR, colorHorizontalKey.Color4Right);
                    SetColorImpl(ref typeTL, ref valueTL1, ref valueTL2, ref additionalTL, colorHorizontalKey.Color4Left);
                    SetColorImpl(ref typeTR, ref valueTR1, ref valueTR2, ref additionalTR, colorHorizontalKey.Color4Right);
                    break;
                }
                case Color4X4KeyType.Vertical:
                {
                    var colorVerticalKey = (ColorVerticalKey)color;
                    
                    SetColorImpl(ref typeBL, ref valueBL1, ref valueBL2, ref additionalBL, colorVerticalKey.Color4Bottom);
                    SetColorImpl(ref typeBR, ref valueBR1, ref valueBR2, ref additionalBR, colorVerticalKey.Color4Bottom);
                    SetColorImpl(ref typeTL, ref valueTL1, ref valueTL2, ref additionalTL, colorVerticalKey.Color4Top);
                    SetColorImpl(ref typeTR, ref valueTR1, ref valueTR2, ref additionalTR, colorVerticalKey.Color4Top);
                    break;
                }
                case Color4X4KeyType.BariCentrical:
                {
                    var color4X4Key = (Color4X4Key)color;
                    
                    SetColorImpl(ref typeBL, ref valueBL1, ref valueBL2, ref additionalBL, color4X4Key.Color4BL);
                    SetColorImpl(ref typeBR, ref valueBR1, ref valueBR2, ref additionalBR, color4X4Key.Color4BR);
                    SetColorImpl(ref typeTL, ref valueTL1, ref valueTL2, ref additionalTL, color4X4Key.Color4TL);
                    SetColorImpl(ref typeTR, ref valueTR1, ref valueTR2, ref additionalTR, color4X4Key.Color4TR);
                    break;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public Color4X4KeyState(IColor4 color4BL, IColor4 color4BR, IColor4 color4TL, IColor4 color4TR,
            int frame, float time, EaseType ease)
        {
            this = default;
            
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            
            SetColorImpl(ref typeBL, ref valueBL1, ref valueBL2, ref additionalBL, color4BL);
            SetColorImpl(ref typeBR, ref valueBR1, ref valueBR2, ref additionalBR, color4BR);
            SetColorImpl(ref typeTL, ref valueTL1, ref valueTL2, ref additionalTL, color4TL);
            SetColorImpl(ref typeTR, ref valueTR1, ref valueTR2, ref additionalTR, color4TR);
        }

        // ReSharper disable once RedundantAssignment
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void SetColorImpl(ref ColorType type, ref float4 value1, ref float4 value2, ref int additional, IColor4 color4)
        {
            type = color4.GetModelType();
            switch (type)
            {
                case ColorType.Value:
                    var colorValue = (Color4Value)color4;
                    value1 = colorValue.ToFloat4();
                    value2 = new float4();
                    additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var colorThemeRef = (Color4ThemeRef)color4;
                    value1 = new float4();
                    value2 = new float4();
                    additional = colorThemeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var colorRandomMinMax = (Color4MinMax)color4;
                    value1 = colorRandomMinMax.MinToFloat4();
                    value2 = colorRandomMinMax.MaxToFloat4();
                    additional = 0;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public Color4X4KeyState(Color4State colorBL, Color4State colorBR, Color4State colorTL, Color4State colorTR,
            int frame, float time, EaseType ease)
        {
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            valueBL1 = colorBL.value1;
            valueBL2 = colorBL.value2;
            valueBR1 = colorBR.value1;
            valueBR2 = colorBR.value2;
            valueTL1 = colorTL.value1;
            valueTL2 = colorTL.value2;
            valueTR1 = colorTR.value1;
            valueTR2 = colorTR.value2;
            additionalBL = colorBL.additional;
            additionalBR = colorBR.additional;
            additionalTL = colorTL.additional;
            additionalTR = colorTR.additional;
            typeBL = colorBL.type;
            typeBR = colorBR.type;
            typeTL = colorTL.type;
            typeTR = colorTR.type;
        }

        public Color4X4KeyState(float4 valueBL1, float4 valueBL2, float4 valueBR1, float4 valueBR2,
            float4 valueTL1, float4 valueTL2, float4 valueTR1, float4 valueTR2,
            int additionalBL, int additionalBR, int additionalTL, int additionalTR,
            ColorType typeBL, ColorType typeBR, ColorType typeTL, ColorType typeTR,
            int frame, float time, EaseType ease)
        {
            this.valueBL1 = valueBL1;
            this.valueBL2 = valueBL2;
            this.valueBR1 = valueBR1;
            this.valueBR2 = valueBR2;
            this.valueTL1 = valueTL1;
            this.valueTL2 = valueTL2;
            this.valueTR1 = valueTR1;
            this.valueTR2 = valueTR2;
            
            this.additionalBL = additionalBL;
            this.additionalBR = additionalBR;
            this.additionalTL = additionalTL;
            this.additionalTR = additionalTR;
            
            this.typeBL = typeBL;
            this.typeBR = typeBR;
            this.typeTL = typeTL;
            this.typeTR = typeTR;
            
            this.frame = frame;
            this.time = time;
            this.ease = ease;
        }

        public static Color4X4KeyState Get(Color4State color, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = color.value1,
            valueBL2 = color.value2,
            valueBR1 = color.value1,
            valueBR2 = color.value2,
            valueTL1 = color.value1,
            valueTL2 = color.value2,
            valueTR1 = color.value1,
            valueTR2 = color.value2,
            additionalBL = color.additional,
            additionalBR = color.additional,
            additionalTL = color.additional,
            additionalTR = color.additional,
            typeBL = color.type,
            typeBR = color.type,
            typeTL = color.type,
            typeTR = color.type,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState Get(Color4State colorBL, Color4State colorBR,
            Color4State colorTL, Color4State colorTR, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = colorBL.value1,
            valueBL2 = colorBL.value2,
            valueBR1 = colorBR.value1,
            valueBR2 = colorBR.value2,
            valueTL1 = colorTL.value1,
            valueTL2 = colorTL.value2,
            valueTR1 = colorTR.value1,
            valueTR2 = colorTR.value2,
            additionalBL = colorBL.additional,
            additionalBR = colorBR.additional,
            additionalTL = colorTL.additional,
            additionalTR = colorTR.additional,
            typeBL = colorBL.type,
            typeBR = colorBR.type,
            typeTL = colorTL.type,
            typeTR = colorTR.type,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState Get(Color4State color) => new()
        {
            valueBL1 = color.value1,
            valueBL2 = color.value2,
            valueBR1 = color.value1,
            valueBR2 = color.value2,
            valueTL1 = color.value1,
            valueTL2 = color.value2,
            valueTR1 = color.value1,
            valueTR2 = color.value2,
            additionalBL = color.additional,
            additionalBR = color.additional,
            additionalTL = color.additional,
            additionalTR = color.additional,
            typeBL = color.type,
            typeBR = color.type,
            typeTL = color.type,
            typeTR = color.type,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };
        public static Color4X4KeyState Get(Color4State colorBL, Color4State colorBR,
            Color4State colorTL, Color4State colorTR) => new()
        {
            valueBL1 = colorBL.value1,
            valueBL2 = colorBL.value2,
            valueBR1 = colorBR.value1,
            valueBR2 = colorBR.value2,
            valueTL1 = colorTL.value1,
            valueTL2 = colorTL.value2,
            valueTR1 = colorTR.value1,
            valueTR2 = colorTR.value2,
            additionalBL = colorBL.additional,
            additionalBR = colorBR.additional,
            additionalTL = colorTL.additional,
            additionalTR = colorTR.additional,
            typeBL = colorBL.type,
            typeBR = colorBR.type,
            typeTL = colorTL.type,
            typeTR = colorTR.type,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };
        
        
        public static Color4X4KeyState GetDefault(float4 color, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = color,
            valueBL2 = new float4(),
            valueBR1 = color,
            valueBR2 = new float4(),
            valueTL1 = color,
            valueTL2 = new float4(),
            valueTR1 = color,
            valueTR2 = new float4(),
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.Value,
            typeBR = ColorType.Value,
            typeTL = ColorType.Value,
            typeTR = ColorType.Value,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState GetDefault(float4 colorBL, float4 colorBR,
            float4 colorTL, float4 colorTR, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = colorBL,
            valueBL2 = new float4(),
            valueBR1 = colorBR,
            valueBR2 = new float4(),
            valueTL1 = colorTL,
            valueTL2 = new float4(),
            valueTR1 = colorTR,
            valueTR2 = new float4(),
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.Value,
            typeBR = ColorType.Value,
            typeTL = ColorType.Value,
            typeTR = ColorType.Value,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState GetDefault(float4x4 colors, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = colors.c0,
            valueBL2 = new float4(),
            valueBR1 = colors.c1,
            valueBR2 = new float4(),
            valueTL1 = colors.c2,
            valueTL2 = new float4(),
            valueTR1 = colors.c3,
            valueTR2 = new float4(),
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.Value,
            typeBR = ColorType.Value,
            typeTL = ColorType.Value,
            typeTR = ColorType.Value,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState GetDefault(float4 color) => new()
        {
            valueBL1 = color,
            valueBL2 = new float4(),
            valueBR1 = color,
            valueBR2 = new float4(),
            valueTL1 = color,
            valueTL2 = new float4(),
            valueTR1 = color,
            valueTR2 = new float4(),
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.Value,
            typeBR = ColorType.Value,
            typeTL = ColorType.Value,
            typeTR = ColorType.Value,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };
        public static Color4X4KeyState GetDefault(float4 colorBL,
            float4 colorBR, float4 colorTL, float4 colorTR) => new()
        {
            valueBL1 = colorBL,
            valueBL2 = new float4(),
            valueBR1 = colorBR,
            valueBR2 = new float4(),
            valueTL1 = colorTL,
            valueTL2 = new float4(),
            valueTR1 = colorTR,
            valueTR2 = new float4(),
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.Value,
            typeBR = ColorType.Value,
            typeTL = ColorType.Value,
            typeTR = ColorType.Value,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };
        public static Color4X4KeyState GetDefault(float4x4 colors) => new()
        {
            valueBL1 = colors.c0,
            valueBL2 = new float4(),
            valueBR1 = colors.c1,
            valueBR2 = new float4(),
            valueTL1 = colors.c2,
            valueTL2 = new float4(),
            valueTR1 = colors.c3,
            valueTR2 = new float4(),
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.Value,
            typeBR = ColorType.Value,
            typeTL = ColorType.Value,
            typeTR = ColorType.Value,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        public static Color4X4KeyState GetThemeRef(int colorThemeRef, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = new float4(),
            valueBL2 = new float4(),
            valueBR1 = new float4(),
            valueBR2 = new float4(),
            valueTL1 = new float4(),
            valueTL2 = new float4(),
            valueTR1 = new float4(),
            valueTR2 = new float4(),
            additionalBL = colorThemeRef,
            additionalBR = colorThemeRef,
            additionalTL = colorThemeRef,
            additionalTR = colorThemeRef,
            typeBL = ColorType.ThemeRef,
            typeBR = ColorType.ThemeRef,
            typeTL = ColorType.ThemeRef,
            typeTR = ColorType.ThemeRef,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState GetThemeRef(int colorBLThemeRef, int colorBRThemeRef,
            int colorTLThemeRef, int colorTRThemeRef, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = new float4(),
            valueBL2 = new float4(),
            valueBR1 = new float4(),
            valueBR2 = new float4(),
            valueTL1 = new float4(),
            valueTL2 = new float4(),
            valueTR1 = new float4(),
            valueTR2 = new float4(),
            additionalBL = colorBLThemeRef,
            additionalBR = colorBRThemeRef,
            additionalTL = colorTLThemeRef,
            additionalTR = colorTRThemeRef,
            typeBL = ColorType.ThemeRef,
            typeBR = ColorType.ThemeRef,
            typeTL = ColorType.ThemeRef,
            typeTR = ColorType.ThemeRef,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState GetThemeRef(int colorThemeRef) => new()
        {
            valueBL1 = new float4(),
            valueBL2 = new float4(),
            valueBR1 = new float4(),
            valueBR2 = new float4(),
            valueTL1 = new float4(),
            valueTL2 = new float4(),
            valueTR1 = new float4(),
            valueTR2 = new float4(),
            additionalBL = colorThemeRef,
            additionalBR = colorThemeRef,
            additionalTL = colorThemeRef,
            additionalTR = colorThemeRef,
            typeBL = ColorType.ThemeRef,
            typeBR = ColorType.ThemeRef,
            typeTL = ColorType.ThemeRef,
            typeTR = ColorType.ThemeRef,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };
        public static Color4X4KeyState GetThemeRef(int colorBLThemeRef, int colorBRThemeRef,
            int colorTLThemeRef, int colorTRThemeRef) => new()
        {
            valueBL1 = new float4(),
            valueBL2 = new float4(),
            valueBR1 = new float4(),
            valueBR2 = new float4(),
            valueTL1 = new float4(),
            valueTL2 = new float4(),
            valueTR1 = new float4(),
            valueTR2 = new float4(),
            additionalBL = colorBLThemeRef,
            additionalBR = colorBRThemeRef,
            additionalTL = colorTLThemeRef,
            additionalTR = colorTRThemeRef,
            typeBL = ColorType.ThemeRef,
            typeBR = ColorType.ThemeRef,
            typeTL = ColorType.ThemeRef,
            typeTR = ColorType.ThemeRef,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        public static Color4X4KeyState GetMinMax(float4 min, float4 max, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = min,
            valueBL2 = max,
            valueBR1 = min,
            valueBR2 = max,
            valueTL1 = min,
            valueTL2 = max,
            valueTR1 = min,
            valueTR2 = max,
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.RandomMinMax,
            typeBR = ColorType.RandomMinMax,
            typeTL = ColorType.RandomMinMax,
            typeTR = ColorType.RandomMinMax,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState GetMinMax(float4 minBL, float4 maxBL, float4 minBR, float4 maxBR,
            float4 minTL, float4 maxTL, float4 minTR, float4 maxTR, int frame, float time, EaseType ease) => new()
        {
            valueBL1 = minBL,
            valueBL2 = maxBL,
            valueBR1 = minBR,
            valueBR2 = maxBR,
            valueTL1 = minTL,
            valueTL2 = maxTL,
            valueTR1 = minTR,
            valueTR2 = maxTR,
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.RandomMinMax,
            typeBR = ColorType.RandomMinMax,
            typeTL = ColorType.RandomMinMax,
            typeTR = ColorType.RandomMinMax,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4X4KeyState GetMinMax(float4 min, float4 max) => new()
        {
            valueBL1 = min,
            valueBL2 = max,
            valueBR1 = min,
            valueBR2 = max,
            valueTL1 = min,
            valueTL2 = max,
            valueTR1 = min,
            valueTR2 = max,
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.RandomMinMax,
            typeBR = ColorType.RandomMinMax,
            typeTL = ColorType.RandomMinMax,
            typeTR = ColorType.RandomMinMax,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };
        public static Color4X4KeyState GetMinMax(float4 minBL, float4 maxBL, float4 minBR, float4 maxBR,
            float4 minTL, float4 maxTL, float4 minTR, float4 maxTR) => new()
        {
            valueBL1 = minBL,
            valueBL2 = maxBL,
            valueBR1 = minBR,
            valueBR2 = maxBR,
            valueTL1 = minTL,
            valueTL2 = maxTL,
            valueTR1 = minTR,
            valueTR2 = maxTR,
            additionalBL = 0,
            additionalBR = 0,
            additionalTL = 0,
            additionalTR = 0,
            typeBL = ColorType.RandomMinMax,
            typeBR = ColorType.RandomMinMax,
            typeTL = ColorType.RandomMinMax,
            typeTR = ColorType.RandomMinMax,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValueBL1() => valueBL1;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValueBL2() => valueBL2;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValueBR1() => valueBR1;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValueBR2() => valueBR2;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValueTL1() => valueTL1;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValueTL2() => valueTL2;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValueTR1() => valueTR1;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValueTR2() => valueTR2;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateTypeBL() => typeBL;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateTypeBR() => typeBR;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateTypeTL() => typeTL;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateTypeTR() => typeTR;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditionalBL() => additionalBL;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditionalBR() => additionalBR;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditionalTL() => additionalTL;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditionalTR() => additionalTR;


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4x4 GetValues1() => new(valueBL1, valueBR1, valueTL1, valueTR1);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4x4 GetValues2() => new(valueBL2, valueBR2, valueTL2, valueTR2);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetAdditional() => new(additionalBL, additionalBR, additionalTL, additionalTR);
    }
}