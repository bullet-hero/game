using System;
using System.Runtime.CompilerServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.Shared;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct Color4X4State : IColor4X4State, IEquatable<Color4X4State>
    {
        [FormerlySerializedAs("ValueBL1")]
        public float4 valueBL1;
        [FormerlySerializedAs("ValueBL2")]
        public float4 valueBL2;
        [FormerlySerializedAs("ValueBR1")]
        public float4 valueBR1;
        [FormerlySerializedAs("ValueBR2")]
        public float4 valueBR2;
        [FormerlySerializedAs("ValueTL1")]
        public float4 valueTL1;
        [FormerlySerializedAs("ValueTL2")]
        public float4 valueTL2;
        [FormerlySerializedAs("ValueTR1")]
        public float4 valueTR1;
        [FormerlySerializedAs("ValueTR2")]
        public float4 valueTR2;
        
        [FormerlySerializedAs("AdditionalBL")]
        public int additionalBL;
        [FormerlySerializedAs("AdditionalBR")]
        public int additionalBR;
        [FormerlySerializedAs("AdditionalTL")]
        public int additionalTL;
        [FormerlySerializedAs("AdditionalTR")]
        public int additionalTR;
        
        [FormerlySerializedAs("TypeBL")]
        public ColorType typeBL;
        [FormerlySerializedAs("TypeBR")]
        public ColorType typeBR;
        [FormerlySerializedAs("TypeTL")]
        public ColorType typeTL;
        [FormerlySerializedAs("TypeTR")]
        public ColorType typeTR;

        public static readonly Color4X4State Default = GetValue(color.white);
        
        public Color4X4State(IColor4 color4BL, IColor4 color4BR, IColor4 color4TL, IColor4 color4TR)
        {
            typeBL = color4BL.GetModelType();
            typeBR = color4BR.GetModelType();
            typeTL = color4TL.GetModelType();
            typeTR = color4TR.GetModelType();
            
            switch (typeBL)
            {
                case ColorType.Value:
                    var colorValue = (Color4Value)color4BL;
                    valueBL1 = colorValue.ToFloat4();
                    valueBL2 = new float4();
                    additionalBL = 0;
                    break;
                case ColorType.ThemeRef:
                    var colorThemeRef = (Color4ThemeRef)color4BL;
                    valueBL1 = new float4();
                    valueBL2 = new float4();
                    additionalBL = colorThemeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var colorRandomMinMax = (Color4MinMax)color4BL;
                    valueBL1 = colorRandomMinMax.MinToFloat4();
                    valueBL2 = colorRandomMinMax.MaxToFloat4();
                    additionalBL = 0;
                    break;
                case ColorType.RandomMinMaxUniform:
                    var colorRandomMinMaxUniform = (Color4MinMaxUniform)color4BL;
                    valueBL1 = colorRandomMinMaxUniform.MinToFloat4();
                    valueBL2 = colorRandomMinMaxUniform.MaxToFloat4();
                    additionalBL = 0;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
            
            switch (typeBR)
            {
                case ColorType.Value:
                    var colorValue = (Color4Value)color4BR;
                    valueBR1 = colorValue.ToFloat4();
                    valueBR2 = new float4();
                    additionalBR = 0;
                    break;
                case ColorType.ThemeRef:
                    var colorThemeRef = (Color4ThemeRef)color4BR;
                    valueBR1 = new float4();
                    valueBR2 = new float4();
                    additionalBR = colorThemeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var colorRandomMinMax = (Color4MinMax)color4BR;
                    valueBR1 = colorRandomMinMax.MinToFloat4();
                    valueBR2 = colorRandomMinMax.MaxToFloat4();
                    additionalBR = 0;
                    break;
                case ColorType.RandomMinMaxUniform:
                    var colorRandomMinMaxUniform = (Color4MinMaxUniform)color4BR;
                    valueBR1 = colorRandomMinMaxUniform.MinToFloat4();
                    valueBR2 = colorRandomMinMaxUniform.MaxToFloat4();
                    additionalBR = 0;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
            
            switch (typeTL)
            {
                case ColorType.Value:
                    var colorValue = (Color4Value)color4TL;
                    valueTL1 = colorValue.ToFloat4();
                    valueTL2 = new float4();
                    additionalTL = 0;
                    break;
                case ColorType.ThemeRef:
                    var colorThemeRef = (Color4ThemeRef)color4TL;
                    valueTL1 = new float4();
                    valueTL2 = new float4();
                    additionalTL = colorThemeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var colorRandomMinMax = (Color4MinMax)color4TL;
                    valueTL1 = colorRandomMinMax.MinToFloat4();
                    valueTL2 = colorRandomMinMax.MaxToFloat4();
                    additionalTL = 0;
                    break;
                case ColorType.RandomMinMaxUniform:
                    var colorRandomMinMaxUniform = (Color4MinMaxUniform)color4TL;
                    valueTL1 = colorRandomMinMaxUniform.MinToFloat4();
                    valueTL2 = colorRandomMinMaxUniform.MaxToFloat4();
                    additionalTL = 0;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
            
            switch (typeTR)
            {
                case ColorType.Value:
                    var colorValue = (Color4Value)color4TR;
                    valueTR1 = colorValue.ToFloat4();
                    valueTR2 = new float4();
                    additionalTR = 0;
                    break;
                case ColorType.ThemeRef:
                    var colorThemeRef = (Color4ThemeRef)color4TR;
                    valueTR1 = new float4();
                    valueTR2 = new float4();
                    additionalTR = colorThemeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var colorRandomMinMax = (Color4MinMax)color4TR;
                    valueTR1 = colorRandomMinMax.MinToFloat4();
                    valueTR2 = colorRandomMinMax.MaxToFloat4();
                    additionalTR = 0;
                    break;
                case ColorType.RandomMinMaxUniform:
                    var colorRandomMinMaxUniform = (Color4MinMaxUniform)color4TR;
                    valueTR1 = colorRandomMinMaxUniform.MinToFloat4();
                    valueTR2 = colorRandomMinMaxUniform.MaxToFloat4();
                    additionalTR = 0;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public Color4X4State(Color4State colorBL, Color4State colorBR, Color4State colorTL, Color4State colorTR)
        {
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
        public Color4X4State(float4 valueBL1, float4 valueBL2, float4 valueBR1, float4 valueBR2,
            float4 valueTL1, float4 valueTL2, float4 valueTR1, float4 valueTR2,
            int additionalBL, int additionalBR, int additionalTL, int additionalTR,
            ColorType typeBL, ColorType typeBR, ColorType typeTL, ColorType typeTR)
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
        }

        public static Color4X4State GetValue(float4 color) => new()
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
        };
        public static Color4X4State GetValue(float4 colorBL, float4 colorBR, float4 colorTL, float4 colorTR) => new()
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
        };
        
        public static Color4X4State GetThemeRef(int colorThemeRef) => new()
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
            typeBL = ColorType.Value,
            typeBR = ColorType.Value,
            typeTL = ColorType.Value,
            typeTR = ColorType.Value,
        };
        public static Color4X4State GetThemeRef(int colorBLThemeRef, int colorBRThemeRef,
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
        };
        
        public static Color4X4State GetRandomMinMax(float4 min, float4 max) => new()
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
        };
        public static Color4X4State GetRandomMinMax(float4 minBL, float4 maxBL,
            float4 minBR, float4 maxBR, float4 minTL, float4 maxTL, float4 minTR, float4 maxTR) => new()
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
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateTypeBL() => typeBL;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateTypeBR() => typeBR;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateTypeTL() => typeTL;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateTypeTR() => typeTR;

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

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Color4X4State other) => StateValuesEquatable.EqualsColor4X4(ref this, ref other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is Color4X4State other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => StateValuesEquatable.GetHashCodeColor4X4(ref this);
    }
}