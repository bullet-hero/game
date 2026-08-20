using System;
using BH.Core.Models;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using UnityEngine;

// ReSharper disable InconsistentNaming

namespace BH.Core.Utils
{
    public static class EffectGameStatic
    {
        // -----------------------------------------------------------------------------
        // Shader IDs
        // -----------------------------------------------------------------------------

        // Core
        public static readonly int Render = Shader.PropertyToID(nameof(Render));
        public static readonly int Loop = Shader.PropertyToID(nameof(Loop));
        public static readonly int IsLocal = Shader.PropertyToID(nameof(IsLocal));
        public static readonly int ParticleMesh = Shader.PropertyToID(nameof(ParticleMesh));
        public static readonly int ParticleCount = Shader.PropertyToID(nameof(ParticleCount));
        public static readonly int LifetimeBounds = Shader.PropertyToID(nameof(LifetimeBounds));
        public static readonly int Pivot = Shader.PropertyToID(nameof(Pivot));
        public static readonly int GravityConstraint = Shader.PropertyToID(nameof(GravityConstraint));
        public static readonly int ParticleTexture = Shader.PropertyToID(nameof(ParticleTexture));
        public static readonly int ParticleTextureUV = Shader.PropertyToID(nameof(ParticleTextureUV));
        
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
        public static readonly int ShapeHeight = Shader.PropertyToID(nameof(ShapeHeight));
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
        
        public const int Index_Render =            00;
        public const int Index_Loop =              01;
        public const int Index_IsLocal =           02;
        public const int Index_ParticleMesh =      03;
        public const int Index_ParticleCount =     04;
        public const int Index_LifetimeBounds =    05;
        public const int Index_Pivot =             06;
        public const int Index_ParticleTexture =   07;
        public const int Index_ParticleTextureUV = 08;

        public const int Index_StartGravityMin =         09;
        public const int Index_StartGravityMax =         10;
        public const int Index_StartVelocityMin =        11;
        public const int Index_StartVelocityMax =        12;
        public const int Index_StartAngularVelocityMin = 13;
        public const int Index_StartAngularVelocityMax = 14;
        public const int Index_OrbitalVelocity =         15;
        public const int Index_LinearVelocity =          16;
        public const int Index_OrbitalCenterOffset =     17;
        public const int Index_VelocitySpeed =           18;
        public const int Index_LinearForce =             19;

        public const int Index_ShapeType =        20;
        public const int Index_CircleRadius =     21;
        public const int Index_ShapeArc =         22;
        public const int Index_CircleThickness =  23;
        public const int Index_LineStart =        24;
        public const int Index_LineEnd =          25;
        public const int Index_BoxSize =          26;
        public const int Index_ConeBaseRadius =   27;
        public const int Index_ConeTopRadius =    28;
        public const int Index_ShapeHeight =      29;
        public const int Index_TorusRadiusMinor = 30;
        public const int Index_TorusRadiusMajor = 31;
        public const int Index_ShapeSpreadType =  32;
        public const int Index_ShapeSpread =      33;
        public const int Index_ShapeSpreadSpeed = 34;

        public const int Index_ColorType =         35;
        public const int Index_ColorA =            36;
        public const int Index_ColorB =            37;
        public const int Index_Gradient =          38;
        public const int Index_ColorBySpeedRange = 39;

        public const int Index_ScaleType =         40;
        public const int Index_ScaleA =            41;
        public const int Index_ScaleB =            42;
        public const int Index_ScaleCurveX =       43;
        public const int Index_ScaleCurveY =       44;
        public const int Index_ScaleBySpeedRange = 45;

        public const int Index_AngleType =         46;
        public const int Index_AngleA =            47;
        public const int Index_AngleB =            48;
        public const int Index_AngleCurve =        49;
        public const int Index_AngleBySpeedRange = 50;

        // -----------------------------------------------------------------------------
        // Properties
        // -----------------------------------------------------------------------------
        
        public const int UserPropertyCount = 51;
        public const int UserPropertyCountToAlloc = 64; // to prevent cache misses
        
        public static readonly EffectProperty[] UserProperties = new EffectProperty[UserPropertyCount]
        {
            // Core
            new(Render,            EffectPropertyType.Bool,    Index_Render),
            new(Loop,              EffectPropertyType.Bool,    Index_Loop),
            new(IsLocal,           EffectPropertyType.Bool,    Index_IsLocal),
            new(ParticleMesh,      EffectPropertyType.Mesh,    Index_ParticleMesh),
            new(ParticleCount,     EffectPropertyType.UInt,    Index_ParticleCount),
            new(LifetimeBounds,    EffectPropertyType.Vector2, Index_LifetimeBounds),
            new(Pivot,             EffectPropertyType.Vector2, Index_Pivot),
            new(ParticleTexture,   EffectPropertyType.Texture, Index_ParticleTexture),
            new(ParticleTextureUV, EffectPropertyType.Vector4, Index_ParticleTextureUV),
            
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
            new(VelocitySpeed,           EffectPropertyType.Float,   Index_VelocitySpeed),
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
            new(ShapeHeight,      EffectPropertyType.Float,   Index_ShapeHeight),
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
        
        // -----------------------------------------------------------------------------
        // Defaults
        // -----------------------------------------------------------------------------
        
        public static readonly Vector4 Core_ParticleTextureUV_Default = new(
            EffectRules.Core.TextureResourceUV_X_Default,
            EffectRules.Core.TextureResourceUV_Y_Default,
            EffectRules.Core.TextureResourceUV_Z_Default,
            EffectRules.Core.TextureResourceUV_W_Default);
        
        public static readonly Vector2 Core_LifetimeBounds_Default = new(
            EffectRules.Core.LifetimeBounds_X_Default,
            EffectRules.Core.LifetimeBounds_Y_Default);
        public static readonly Vector2 Core_Pivot_Default = new(
            EffectRules.Core.Pivot_X_Default,
            EffectRules.Core.Pivot_Y_Default);
        public static readonly Vector2 Core_GravityConstraint_Default = new(
            EffectRules.Core.GravityConstraint_X_Default,
            EffectRules.Core.GravityConstraint_Y_Default);
        
        public static readonly Vector2 Shape_LineStart_Default = new(
            EffectRules.Shape.LineStart_X_Default,
            EffectRules.Shape.LineStart_Y_Default);
        public static readonly Vector2 Shape_LineEnd_Default = new(
            EffectRules.Shape.LineEnd_X_Default,
            EffectRules.Shape.LineEnd_Y_Default);
        public static readonly Vector2 Shape_BoxSize_Default = new(
            EffectRules.Shape.BoxSize_X_Default,
            EffectRules.Shape.BoxSize_Y_Default);

        // ONE SLOT, TWO SHAPES. Index_ShapeHeight carries a Cone's Height and a Circle's Aspect,
        // and the override mask has exactly one default to compare against - so the two SDK
        // constants behind it have to agree, or one of the shapes would push a value the graph
        // already holds. Pinned by a test rather than left to whoever edits EffectRules next.

        public const float Shape_Height_Default = EffectRules.Shape.ConeHeight_Default;

        public static readonly Vector2 Forces_StartVelocityMin_Default = new(
            EffectRules.Forces.StartVelocityMin_X_Default,
            EffectRules.Forces.StartVelocityMin_Y_Default);
        public static readonly Vector2 Forces_StartVelocityMax_Default = new(
            EffectRules.Forces.StartVelocityMax_X_Default,
            EffectRules.Forces.StartVelocityMax_Y_Default);
        public static readonly Vector3 Forces_OrbitalVelocity_Default = new(
            EffectRules.Forces.OrbitalVelocity_X_Default,
            EffectRules.Forces.OrbitalVelocity_Y_Default,
            EffectRules.Forces.OrbitalVelocity_Z_Default);
        public static readonly Vector2 Forces_LinearVelocity_Default = new(
            EffectRules.Forces.LinearVelocity_X_Default,
            EffectRules.Forces.LinearVelocity_Y_Default);
        public static readonly Vector3 Forces_OrbitalCenterOffset_Default = new(
            EffectRules.Forces.OrbitalCenterOffset_X_Default,
            EffectRules.Forces.OrbitalCenterOffset_Y_Default,
            EffectRules.Forces.OrbitalCenterOffset_Z_Default);
        public static readonly Vector2 Forces_LinearForce_Default = new(
            EffectRules.Forces.LinearForce_X_Default,
            EffectRules.Forces.LinearForce_Y_Default);
        
        public static readonly Color Color_A_Default = new(
            EffectRules.Color.A_R_Default,
            EffectRules.Color.A_G_Default,
            EffectRules.Color.A_B_Default,
            EffectRules.Color.A_A_Default);
        public static readonly Color Color_B_Default = new(
            EffectRules.Color.B_R_Default,
            EffectRules.Color.B_G_Default,
            EffectRules.Color.B_B_Default,
            EffectRules.Color.B_A_Default);
        public static readonly Vector2 Color_BySpeedRange_Default = new(
            EffectRules.Color.BySpeedRange_X_Default,
            EffectRules.Color.BySpeedRange_Y_Default);
        
        public static readonly Vector2 Scale_A_Default = new(
            EffectRules.Scale.A_X_Default,
            EffectRules.Scale.A_Y_Default);
        public static readonly Vector2 Scale_B_Default = new(
            EffectRules.Scale.B_X_Default,
            EffectRules.Scale.B_Y_Default);
        public static readonly Vector2 Scale_BySpeedRange_Default = new(
            EffectRules.Scale.BySpeedRange_X_Default,
            EffectRules.Scale.BySpeedRange_Y_Default);
        
        public static readonly Vector2 Angle_BySpeedRange_Default = new(
            EffectRules.Angle.BySpeedRange_X_Default,
            EffectRules.Angle.BySpeedRange_Y_Default);
        
        public static AnimationCurve GetCurve_Default()
        {
            var key0 = new Keyframe(0f, 0f);
            var key1 = new Keyframe(1f, 1f);
            var curve = new AnimationCurve(key0, key1)
            {
                postWrapMode = WrapMode.Default,
                preWrapMode = WrapMode.Default
            };
            return curve;
        }
        public static Gradient GetGradient_Default()
        {
            var gradient = new Gradient();
            
            Span<GradientColorKey> colorKeys = stackalloc GradientColorKey[2];
            colorKeys[0] = new GradientColorKey(Color.white, 0f);
            colorKeys[1] = new GradientColorKey(Color.white, 1f);
            
            Span<GradientAlphaKey> alphaKeys = stackalloc GradientAlphaKey[2];
            alphaKeys[0] = new GradientAlphaKey(1f, 0f);
            alphaKeys[1] = new GradientAlphaKey(1f, 1f);
            
            gradient.SetKeys(colorKeys, alphaKeys);
            gradient.mode = GradientMode.PerceptualBlend;
            gradient.colorSpace = ColorSpace.Linear;
            
            return gradient;
        }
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