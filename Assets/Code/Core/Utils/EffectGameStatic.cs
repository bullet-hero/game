using System;
using Core.Models;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace Core.Utils
{
    public static class EffectGameStatic
    {
        // -----------------------------------------------------------------------------
        // Shader IDs
        // -----------------------------------------------------------------------------

        // Core
        public static readonly int Loop = Shader.PropertyToID(nameof(Loop));
        public static readonly int ParticleCount = Shader.PropertyToID(nameof(ParticleCount));
        public static readonly int LifetimeBounds = Shader.PropertyToID(nameof(LifetimeBounds));
        public static readonly int Pivot = Shader.PropertyToID(nameof(Pivot));
        public static readonly int GravityConstraint = Shader.PropertyToID(nameof(GravityConstraint));
        public static readonly int ParticleTexture = Shader.PropertyToID(nameof(ParticleTexture));
        
        // Forces
        public static readonly int StartGravityMin = Shader.PropertyToID(nameof(StartGravityMin));
        public static readonly int StartGravityMax = Shader.PropertyToID(nameof(StartGravityMax));
        public static readonly int StartVelocityMin = Shader.PropertyToID(nameof(StartVelocityMin));
        public static readonly int StartVelocityMax = Shader.PropertyToID(nameof(StartVelocityMax));
        public static readonly int StartAngularVelocityMin = Shader.PropertyToID(nameof(StartAngularVelocityMin));
        public static readonly int StartAngularVelocityMax = Shader.PropertyToID(nameof(StartAngularVelocityMax));
        public static readonly int OrbitalVelocity = Shader.PropertyToID(nameof(OrbitalVelocity));
        public static readonly int LinearVelocity = Shader.PropertyToID(nameof(LinearVelocity));
        public static readonly int OrbitalCenterOffset = Shader.PropertyToID(nameof(OrbitalCenterOffset));
        public static readonly int VelocitySpeed = Shader.PropertyToID(nameof(VelocitySpeed));
        public static readonly int LinearForce = Shader.PropertyToID(nameof(LinearForce));
        
        // Shape
        public static readonly int ShapeType = Shader.PropertyToID(nameof(ShapeType));
        public static readonly int CircleRadius = Shader.PropertyToID(nameof(CircleRadius));
        public static readonly int ShapeArc = Shader.PropertyToID(nameof(ShapeArc));
        public static readonly int CircleThickness = Shader.PropertyToID(nameof(CircleThickness));
        public static readonly int LineStart = Shader.PropertyToID(nameof(LineStart));
        public static readonly int LineEnd = Shader.PropertyToID(nameof(LineEnd));
        public static readonly int BoxSize = Shader.PropertyToID(nameof(BoxSize));
        public static readonly int ConeBaseRadius = Shader.PropertyToID(nameof(ConeBaseRadius));
        public static readonly int ConeTopRadius = Shader.PropertyToID(nameof(ConeTopRadius));
        public static readonly int ConeHeight = Shader.PropertyToID(nameof(ConeHeight));
        public static readonly int TorusRadiusMinor = Shader.PropertyToID(nameof(TorusRadiusMinor));
        public static readonly int TorusRadiusMajor = Shader.PropertyToID(nameof(TorusRadiusMajor));
        public static readonly int ShapeSpreadType = Shader.PropertyToID(nameof(ShapeSpreadType));
        public static readonly int ShapeSpread = Shader.PropertyToID(nameof(ShapeSpread));
        public static readonly int ShapeSpreadSpeed = Shader.PropertyToID(nameof(ShapeSpreadSpeed));
        
        // Colors
        public static readonly int ColorA = Shader.PropertyToID(nameof(ColorA));
        public static readonly int ColorB = Shader.PropertyToID(nameof(ColorB));
        public static readonly int ColorType = Shader.PropertyToID(nameof(ColorType));
        public static readonly int Gradient = Shader.PropertyToID(nameof(Gradient));
        public static readonly int ColorBySpeedRange = Shader.PropertyToID(nameof(ColorBySpeedRange));
        
        // Scales
        public static readonly int ScaleA = Shader.PropertyToID(nameof(ScaleA));
        public static readonly int ScaleB = Shader.PropertyToID(nameof(ScaleB));
        public static readonly int ScaleType = Shader.PropertyToID(nameof(ScaleType));
        public static readonly int ScaleCurveX = Shader.PropertyToID(nameof(ScaleCurveX));
        public static readonly int ScaleCurveY = Shader.PropertyToID(nameof(ScaleCurveY));
        public static readonly int ScaleBySpeedRange = Shader.PropertyToID(nameof(ScaleBySpeedRange));
        
        // Angles
        public static readonly int AngleA = Shader.PropertyToID(nameof(AngleA));
        public static readonly int AngleB = Shader.PropertyToID(nameof(AngleB));
        public static readonly int AngleType = Shader.PropertyToID(nameof(AngleType));
        public static readonly int AngleCurve = Shader.PropertyToID(nameof(AngleCurve));
        public static readonly int AngleBySpeedRange = Shader.PropertyToID(nameof(AngleBySpeedRange));
        
        // -----------------------------------------------------------------------------
        // Indexes
        // -----------------------------------------------------------------------------
        
        public const int Index_Loop =            0;
        public const int Index_ParticleCount =   1;
        public const int Index_LifetimeBounds =  2;
        public const int Index_Pivot =           3;
        public const int Index_ParticleTexture = 4;
        
        public const int Index_StartGravityMin =         5;
        public const int Index_StartGravityMax =         6;
        public const int Index_StartVelocityMin =        7;
        public const int Index_StartVelocityMax =        8;
        public const int Index_StartAngularVelocityMin = 9;
        public const int Index_StartAngularVelocityMax = 10;
        public const int Index_OrbitalVelocity =         11;
        public const int Index_LinearVelocity =          12;
        public const int Index_OrbitalCenterOffset =     13;
        public const int Index_VelocitySpeed =           14;
        public const int Index_LinearForce =             15;
        
        public const int Index_ShapeType =        16;
        public const int Index_CircleRadius =     17;
        public const int Index_ShapeArc =         18;
        public const int Index_CircleThickness =  19;
        public const int Index_LineStart =        20;
        public const int Index_LineEnd =          21;
        public const int Index_BoxSize =          22;
        public const int Index_ConeBaseRadius =   23;
        public const int Index_ConeTopRadius =    24;
        public const int Index_ConeHeight =       25;
        public const int Index_TorusRadiusMinor = 26;
        public const int Index_TorusRadiusMajor = 27;
        public const int Index_ShapeSpreadType =  28;
        public const int Index_ShapeSpread =      29;
        public const int Index_ShapeSpreadSpeed = 30;
        
        public const int Index_ColorType =         31;
        public const int Index_ColorA =            32;
        public const int Index_ColorB =            33;
        public const int Index_Gradient =          34;
        public const int Index_ColorBySpeedRange = 35;
        
        public const int Index_ScaleType =         36;
        public const int Index_ScaleA =            37;
        public const int Index_ScaleB =            38;
        public const int Index_ScaleCurveX =       39;
        public const int Index_ScaleCurveY =       40;
        public const int Index_ScaleBySpeedRange = 41;
        
        public const int Index_AngleType =         42;
        public const int Index_AngleA =            43;
        public const int Index_AngleB =            44;
        public const int Index_AngleCurve =        45;
        public const int Index_AngleBySpeedRange = 46;
        
        // -----------------------------------------------------------------------------
        // Properties
        // -----------------------------------------------------------------------------
        
        public const int UserPropertyCount = 47;
        public const int UserPropertyCountToAlloc = 64; // to prevent cache misses
        
        public static readonly EffectProperty[] UserProperties = new EffectProperty[UserPropertyCount]
        {
            // Core
            new(Loop,            EffectPropertyType.Bool,    Index_Loop),
            new(ParticleCount,   EffectPropertyType.UInt,    Index_ParticleCount),
            new(LifetimeBounds,  EffectPropertyType.Vector2, Index_LifetimeBounds),
            new(Pivot,           EffectPropertyType.Vector2, Index_Pivot),
            new(ParticleTexture, EffectPropertyType.Texture, Index_ParticleTexture),
            
            // Forces
            new(StartGravityMin,         EffectPropertyType.Float,   Index_StartGravityMin),
            new(StartGravityMax,         EffectPropertyType.Float,   Index_StartGravityMax),
            new(StartVelocityMin,        EffectPropertyType.Vector2, Index_StartVelocityMin),
            new(StartVelocityMax,        EffectPropertyType.Vector2, Index_StartVelocityMax),
            new(StartAngularVelocityMin, EffectPropertyType.Float,   Index_StartAngularVelocityMin),
            new(StartAngularVelocityMax, EffectPropertyType.Float,   Index_StartAngularVelocityMax),
            new(OrbitalVelocity,         EffectPropertyType.Vector3, Index_OrbitalVelocity),
            new(LinearVelocity,          EffectPropertyType.Vector2, Index_LinearVelocity),
            new(OrbitalCenterOffset,     EffectPropertyType.Vector3, Index_OrbitalCenterOffset),
            new(VelocitySpeed,           EffectPropertyType.Vector2, Index_VelocitySpeed),
            new(LinearForce,             EffectPropertyType.Vector2, Index_LinearForce),
            
            // Shape
            new(ShapeType,        EffectPropertyType.Byte,    Index_ShapeType),
            new(CircleRadius,     EffectPropertyType.Float,   Index_CircleRadius),
            new(ShapeArc,         EffectPropertyType.Float,   Index_ShapeArc),
            new(CircleThickness,  EffectPropertyType.Float,   Index_CircleThickness),
            new(LineStart,        EffectPropertyType.Vector2, Index_LineStart),
            new(LineEnd,          EffectPropertyType.Vector2, Index_LineEnd),
            new(BoxSize,          EffectPropertyType.Vector2, Index_BoxSize),
            new(ConeBaseRadius,   EffectPropertyType.Float,   Index_ConeBaseRadius),
            new(ConeTopRadius,    EffectPropertyType.Float,   Index_ConeTopRadius),
            new(ConeHeight,       EffectPropertyType.Float,   Index_ConeHeight),
            new(TorusRadiusMinor, EffectPropertyType.Float,   Index_TorusRadiusMinor),
            new(TorusRadiusMajor, EffectPropertyType.Float,   Index_TorusRadiusMajor),
            new(ShapeSpreadType,  EffectPropertyType.Byte,    Index_ShapeSpreadType),
            new(ShapeSpread,      EffectPropertyType.Float,   Index_ShapeSpread),
            new(ShapeSpreadSpeed, EffectPropertyType.Float,   Index_ShapeSpreadSpeed),
            
            // Colors
            new(ColorType,         EffectPropertyType.Byte,     Index_ColorType),
            new(ColorA,            EffectPropertyType.Color,    Index_ColorA),
            new(ColorB,            EffectPropertyType.Color,    Index_ColorB),
            new(Gradient,          EffectPropertyType.Gradient, Index_Gradient),
            new(ColorBySpeedRange, EffectPropertyType.Vector2,  Index_ColorBySpeedRange),
            
            // Scales
            new(ScaleType,         EffectPropertyType.Byte,    Index_ScaleType),
            new(ScaleA,            EffectPropertyType.Vector2, Index_ScaleA),
            new(ScaleB,            EffectPropertyType.Vector2, Index_ScaleB),
            new(ScaleCurveX,       EffectPropertyType.Curve,   Index_ScaleCurveX),
            new(ScaleCurveY,       EffectPropertyType.Curve,   Index_ScaleCurveY),
            new(ScaleBySpeedRange, EffectPropertyType.Vector2, Index_ScaleBySpeedRange),
            
            // Angles
            new(AngleType,         EffectPropertyType.Byte,    Index_AngleType),
            new(AngleA,            EffectPropertyType.Float,   Index_AngleA),
            new(AngleB,            EffectPropertyType.Float,   Index_AngleB),
            new(AngleCurve,        EffectPropertyType.Curve,   Index_AngleCurve),
            new(AngleBySpeedRange, EffectPropertyType.Vector2, Index_AngleBySpeedRange),
        };
    }

    public readonly struct EffectProperty
    {
        public readonly int ShaderID;
        public readonly EffectPropertyType PropertyType;
        public readonly int Index;
        
        public EffectProperty(int shaderID, EffectPropertyType propertyType, int index)
        {
            ShaderID = shaderID;
            PropertyType = propertyType;
            Index = index;
        }
    }
}