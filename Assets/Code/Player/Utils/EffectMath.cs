using System;
using BH.Player.Models.Effects;
using BH.Player.Providers;
using BH.Shared;
using BH.Shared.Extensions;
using BHSDK.Models.Enum.Effects;
using BHSDK.Utils;
using Core.Extensions;
using Core.Models;
using Core.Models.Instances;
using Core.Models.Values;
using Core.Models.Values.Effects;
using Core.Services;
using Core.Utils;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.Player.Utils
{
    public static class EffectMath
    {
        public static void SetEffect(this VisualEffect effect, ref EffectProperties properties, int effectIndex, int propertyIndex, 
            TextureRegistry registry, EffectPropertyPool<AnimationCurve> curvePool, EffectPropertyPool<Gradient> gradientPool)
        {
            var userProperty = EffectGameStatic.UserProperties[propertyIndex];

            switch (userProperty.PropertyType)
            {
                case EffectPropertyType.Bool:
                {
                    var value = EffectProperties.GetData<bool>(ref properties, propertyIndex);
                    effect.SetBool(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.Byte:
                {
                    var value = EffectProperties.GetData<byte>(ref properties, propertyIndex);
                    effect.SetInt(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.Int:
                {
                    var value = EffectProperties.GetData<int>(ref properties, propertyIndex);
                    effect.SetInt(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.UInt:
                {
                    var value = EffectProperties.GetData<uint>(ref properties, propertyIndex);
                    effect.SetUInt(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.Float:
                {
                    var value = EffectProperties.GetData<float>(ref properties, propertyIndex);
                    effect.SetFloat(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.Vector2:
                {
                    var value = EffectProperties.GetData<Vector2>(ref properties, propertyIndex);
                    effect.SetVector2(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.Vector3:
                {
                    var value = EffectProperties.GetData<Vector3>(ref properties, propertyIndex);
                    effect.SetVector3(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.Vector4:
                {
                    var value = EffectProperties.GetData<Vector4>(ref properties, propertyIndex);
                    effect.SetVector4(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.Color:
                {
                    var value = EffectProperties.GetData<Color>(ref properties, propertyIndex);
                    // In VFX it's just float4, same value, same layout
                    effect.SetVector4(userProperty.ShaderID, value);
                    break;
                }
                case EffectPropertyType.Texture:
                {
                    var textureId = EffectProperties.GetData<int>(ref properties, propertyIndex);
                    var texture = registry.GetTexture(textureId);
                    effect.SetTexture(userProperty.ShaderID, texture);
                    break;
                }
                case EffectPropertyType.Curve:
                {
                    var state = EffectProperties.GetData<CurveState>(ref properties, propertyIndex);
                    var curve = curvePool.Get(effectIndex, propertyIndex);
                    curve.Initialize(ref state);
                    effect.SetAnimationCurve(userProperty.ShaderID, curve);
                    break;
                }
                case EffectPropertyType.Gradient:
                {
                    var state = EffectProperties.GetData<GradientState>(ref properties, propertyIndex);
                    var gradient = gradientPool.Get(effectIndex, propertyIndex);
                    gradient.Initialize(ref state);
                    effect.SetGradient(userProperty.ShaderID, gradient);
                    break;
                }
                case EffectPropertyType.None:
                default:
                    throw new ArgumentOutOfRangeException();
            }
            
            // Unsupported stuff, just don't have this types in UniversalVFX
            
            // else if (userProperty.PropertyType == typeof(Matrix4x4))
            // {
                // var value = EffectProperties.GetData<Matrix4x4>(ref properties, propertyIndex);
                // effect.SetMatrix4x4(userProperty.ShaderID, value);
            // }
            // else if (userProperty.PropertyType == typeof(Mesh))
            // { effect.SetMesh(userProperty.ShaderID, value); }
            // else if (userProperty.PropertyType == typeof(SkinnedMeshRenderer))
            // { effect.SetSkinnedMeshRenderer(userProperty.ShaderID, value); }
            // else if (userProperty.PropertyType == typeof(GraphicsBuffer))
            // { effect.SetGraphicsBuffer(userProperty.ShaderID, value); }
        }

        public static void ResetEffect(this VisualEffect effect, int effectIndex, int propertyIndex,
            EffectPropertyPool<AnimationCurve> curvePool, EffectPropertyPool<Gradient> gradientPool)
        {
            var userProperty = EffectGameStatic.UserProperties[propertyIndex];

            switch (userProperty.PropertyType)
            {
                case EffectPropertyType.Curve:
                {
                    curvePool.Return(effectIndex, propertyIndex);
                    break;
                }
                case EffectPropertyType.Gradient:
                {
                    gradientPool.Return(effectIndex, propertyIndex);
                    break;
                }
            }
            effect.ResetOverride(userProperty.ShaderID);
        }
        
        public static void GetEffect(int frame, ref EffectInstance instance, 
            ref FastNoise noise, ref ThemeMatrix themeMatrix, out EffectProperties properties)
        {
            properties = new EffectProperties();
            
            GetEffectCore(frame, ref properties, ref instance.Core, ref noise);
            GetEffectForces(frame, ref properties, ref instance.Forces, ref noise);
            
            GetEffectShape(frame, ref properties, ref instance.Shape, ref noise);
            GetEffectShapeSpread(frame, ref properties, ref instance.Shape.Spread, ref noise);
            
            GetEffectColor(frame, ref properties, ref instance.Color, ref noise, ref themeMatrix);
            GetEffectScale(frame, ref properties, ref instance.Scale, ref noise);
            GetEffectAngle(frame, ref properties, ref instance.Angle, ref noise);
        }

        private static void GetEffectCore(int frame, ref EffectProperties properties,
            ref EffectCoreState state, ref FastNoise noise)
        {
            properties.Core_Loop = state.Loop;
            properties.Core_ParticleCount = state.ParticleCount;
            properties.Core_LifetimeBounds = state.LifetimeBounds.GetFloat2(ref noise, frame);
            properties.Core_ParticlePivot = state.ParticlePivot.GetFloat2(ref noise, frame);
            properties.Core_TextureResourceId = state.TextureResourceId;
            
            properties.Mask.Set(EffectGameStatic.Index_Loop,
                properties.Core_Loop != EffectStatic.Core_LoopDefault);
            properties.Mask.Set(EffectGameStatic.Index_ParticleCount,
                properties.Core_ParticleCount != EffectStatic.Core_ParticleCountDefault);
            properties.Mask.Set(EffectGameStatic.Index_LifetimeBounds,
                properties.Core_LifetimeBounds != EffectStatic.Core_LifetimeBoundsDefault);
            properties.Mask.Set(EffectGameStatic.Index_Pivot,
                properties.Core_ParticlePivot != EffectStatic.Core_PivotDefault);
            properties.Mask.Set(EffectGameStatic.Index_ParticleTexture,
                properties.Core_TextureResourceId != EffectStatic.Core_TextureResourceIdDefault);
        }
        
        private static void GetEffectForces(int frame, ref EffectProperties properties,
            ref EffectForcesState state, ref FastNoise noise)
        {
            properties.Forces_StartGravityMin = state.StartGravityMin.GetFloat(ref noise, frame);
            properties.Forces_StartGravityMax = state.StartGravityMax.GetFloat(ref noise, frame);
            properties.Forces_StartVelocityMin = state.StartVelocityMin.GetFloat2(ref noise, frame);
            properties.Forces_StartVelocityMax = state.StartVelocityMax.GetFloat2(ref noise, frame);
            properties.Forces_StartAngularVelocityMin = state.StartAngularVelocityMin.GetFloat(ref noise, frame);
            properties.Forces_StartAngularVelocityMax = state.StartAngularVelocityMax.GetFloat(ref noise, frame);
            properties.Forces_OrbitalVelocity = state.OrbitalVelocity.GetFloat3(ref noise, frame);
            properties.Forces_LinearVelocity = state.LinearVelocity.GetFloat2(ref noise, frame);
            properties.Forces_OrbitalCenterOffset = state.OrbitalCenterOffset.GetFloat3(ref noise, frame);
            properties.Forces_VelocitySpeed = state.VelocitySpeed.GetFloat(ref noise, frame);
            properties.Forces_LinearForce = state.LinearForce.GetFloat2(ref noise, frame);
            
            properties.Mask.Set(EffectGameStatic.Index_StartGravityMin,
                HasDiff(properties.Forces_StartGravityMin, EffectStatic.Forces_StartGravityMinDefault));
            properties.Mask.Set(EffectGameStatic.Index_StartGravityMax,
                HasDiff(properties.Forces_StartGravityMax, EffectStatic.Forces_StartGravityMaxDefault));
            properties.Mask.Set(EffectGameStatic.Index_StartVelocityMin,
                properties.Forces_StartVelocityMin != EffectStatic.Forces_StartVelocityMinDefault);
            properties.Mask.Set(EffectGameStatic.Index_StartVelocityMax,
                properties.Forces_StartVelocityMax != EffectStatic.Forces_StartVelocityMaxDefault);
            properties.Mask.Set(EffectGameStatic.Index_StartAngularVelocityMin,
                HasDiff(properties.Forces_StartAngularVelocityMin, EffectStatic.Forces_StartAngularVelocityMinDefault));
            properties.Mask.Set(EffectGameStatic.Index_StartAngularVelocityMax,
                HasDiff(properties.Forces_StartAngularVelocityMax, EffectStatic.Forces_StartAngularVelocityMaxDefault));
            properties.Mask.Set(EffectGameStatic.Index_OrbitalVelocity,
                properties.Forces_OrbitalVelocity != EffectStatic.Forces_OrbitalVelocityDefault);
            properties.Mask.Set(EffectGameStatic.Index_LinearVelocity,
                properties.Forces_LinearVelocity != EffectStatic.Forces_LinearVelocityDefault);
            properties.Mask.Set(EffectGameStatic.Index_OrbitalCenterOffset,
                properties.Forces_OrbitalCenterOffset != EffectStatic.Forces_OrbitalCenterOffsetDefault);
            properties.Mask.Set(EffectGameStatic.Index_VelocitySpeed,
                HasDiff(properties.Forces_VelocitySpeed, EffectStatic.Forces_VelocitySpeedDefault));
            properties.Mask.Set(EffectGameStatic.Index_LinearForce,
                properties.Forces_LinearForce != EffectStatic.Forces_LinearForceDefault);
        }
        
        private static void GetEffectShape(int frame, ref EffectProperties properties,
            ref EffectShapeState state, ref FastNoise noise)
        {
            properties.Shape_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectShapeType.Circle:
                    properties.Shape_CircleRadius = state.Value1.GetFloat(ref noise, frame);
                    properties.Shape_Arc = state.Arc.GetFloat(ref noise, frame);
                    properties.Shape_CircleThickness = state.Value2.GetFloat(ref noise, frame);
                    properties.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    properties.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    properties.Shape_BoxSize = EffectStatic.Shape_BoxSizeDefault;
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
                case EffectShapeType.Line:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    properties.Shape_Arc = EffectStatic.Shape_ArcDefault;
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    properties.Shape_LineStart = state.Vector1.GetFloat2(ref noise, frame);
                    properties.Shape_LineEnd = state.Vector2.GetFloat2(ref noise, frame);
                    properties.Shape_BoxSize = EffectStatic.Shape_BoxSizeDefault;
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
                case EffectShapeType.Cone:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    properties.Shape_Arc = state.Arc.GetFloat(ref noise, frame);
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    properties.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    properties.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    properties.Shape_BoxSize = EffectStatic.Shape_BoxSizeDefault;
                    properties.Shape_ConeBaseRadius = state.Value2.GetFloat(ref noise, frame);
                    properties.Shape_ConeTopRadius = state.Value1.GetFloat(ref noise, frame);
                    properties.Shape_ConeHeight = state.Height.GetFloat(ref noise, frame);
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
                case EffectShapeType.Torus:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    properties.Shape_Arc = state.Arc.GetFloat(ref noise, frame);
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    properties.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    properties.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    properties.Shape_BoxSize = EffectStatic.Shape_BoxSizeDefault;
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    properties.Shape_TorusRadiusMinor = state.Value1.GetFloat(ref noise, frame);
                    properties.Shape_TorusRadiusMajor = state.Value2.GetFloat(ref noise, frame);
                    break;
                case EffectShapeType.Rectangle:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    properties.Shape_Arc = EffectStatic.Shape_ArcDefault;
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    properties.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    properties.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    properties.Shape_BoxSize = state.Vector1.GetFloat2(ref noise, frame);
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
                case EffectShapeType.Point:
                default:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    properties.Shape_Arc = EffectStatic.Shape_ArcDefault;
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    properties.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    properties.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    properties.Shape_BoxSize = EffectStatic.Shape_BoxSizeDefault;
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ShapeType,
                properties.Shape_Type != EffectStatic.Shape_TypeDefault);
            properties.Mask.Set(EffectGameStatic.Index_CircleRadius,
                HasDiff(properties.Shape_CircleRadius, EffectStatic.Shape_CircleRadiusDefault));
            properties.Mask.Set(EffectGameStatic.Index_ShapeArc,
                HasDiff(properties.Shape_Arc, EffectStatic.Shape_ArcDefault));
            properties.Mask.Set(EffectGameStatic.Index_CircleThickness,
                HasDiff(properties.Shape_CircleThickness, EffectStatic.Shape_CircleThicknessDefault));
            properties.Mask.Set(EffectGameStatic.Index_LineStart,
                properties.Shape_LineStart != EffectStatic.Shape_LineStartDefault);
            properties.Mask.Set(EffectGameStatic.Index_LineEnd,
                properties.Shape_LineEnd != EffectStatic.Shape_LineEndDefault);
            properties.Mask.Set(EffectGameStatic.Index_BoxSize,
                properties.Shape_BoxSize != EffectStatic.Shape_BoxSizeDefault);
            properties.Mask.Set(EffectGameStatic.Index_ConeBaseRadius,
                HasDiff(properties.Shape_ConeBaseRadius, EffectStatic.Shape_ConeBaseRadiusDefault));
            properties.Mask.Set(EffectGameStatic.Index_ConeTopRadius,
                HasDiff(properties.Shape_ConeTopRadius, EffectStatic.Shape_ConeTopRadiusDefault));
            properties.Mask.Set(EffectGameStatic.Index_ConeHeight,
                HasDiff(properties.Shape_ConeHeight, EffectStatic.Shape_ConeHeightDefault));
            properties.Mask.Set(EffectGameStatic.Index_TorusRadiusMinor,
                HasDiff(properties.Shape_TorusRadiusMinor, EffectStatic.Shape_TorusRadiusMinorDefault));
            properties.Mask.Set(EffectGameStatic.Index_TorusRadiusMajor,
                HasDiff(properties.Shape_TorusRadiusMajor, EffectStatic.Shape_TorusRadiusMajorDefault));
        }
        
        private static void GetEffectShapeSpread(int frame, ref EffectProperties properties,
            ref EffectShapeSpreadState state, ref FastNoise noise)
        {
            properties.ShapeSpread_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectShapeSpreadType.Random:
                    properties.ShapeSpread_Spread = state.Spread.GetFloat(ref noise, frame);
                    properties.ShapeSpread_Speed = EffectStatic.ShapeSpread_SpeedDefault;
                    break;
                case EffectShapeSpreadType.Loop:
                case EffectShapeSpreadType.PingPong:
                    properties.ShapeSpread_Spread = state.Spread.GetFloat(ref noise, frame);
                    properties.ShapeSpread_Speed = state.Speed.GetFloat(ref noise, frame);
                    break;
                case EffectShapeSpreadType.Sine:
                default:
                    properties.ShapeSpread_Spread = EffectStatic.ShapeSpread_SpreadDefault;
                    properties.ShapeSpread_Speed = EffectStatic.ShapeSpread_SpeedDefault;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpreadType,
                properties.ShapeSpread_Type != EffectStatic.ShapeSpread_TypeDefault);
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpread,
                HasDiff(properties.ShapeSpread_Spread, EffectStatic.ShapeSpread_SpreadDefault));
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpreadSpeed,
                HasDiff(properties.ShapeSpread_Speed, EffectStatic.ShapeSpread_SpeedDefault));
        }
        
        private static void GetEffectColor(int frame, ref EffectProperties properties,
            ref EffectColorState state, ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            properties.Color_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectColorType.Value:
                    properties.Color_A = state.ColorA.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    properties.Color_B = EffectStatic.Color_BDefault;
                    properties.Color_Gradient = GradientState.Default;
                    properties.Color_BySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
                    break;
                case EffectColorType.GradientBySpeed:
                    properties.Color_A = EffectStatic.Color_ADefault;
                    properties.Color_B = EffectStatic.Color_BDefault;
                    properties.Color_Gradient = state.Gradient;
                    properties.Color_BySpeedRange = state.SpeedRange.GetFloat2(ref noise, frame);
                    break;
                case EffectColorType.GradientOverLife:
                case EffectColorType.GradientRandom:
                    properties.Color_A = EffectStatic.Color_ADefault;
                    properties.Color_B = EffectStatic.Color_BDefault;
                    properties.Color_Gradient = state.Gradient;
                    properties.Color_BySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
                    break;
                case EffectColorType.RandomUniform:
                case EffectColorType.RandomPerComponent:
                    properties.Color_A = state.ColorA.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    properties.Color_B = state.ColorB.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    properties.Color_Gradient = GradientState.Default;
                    properties.Color_BySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
                    break;
                default:
                    properties.Color_A = EffectStatic.Color_ADefault;
                    properties.Color_B = EffectStatic.Color_BDefault;
                    properties.Color_Gradient = GradientState.Default;
                    properties.Color_BySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ColorType,
                properties.Color_Type != EffectStatic.Color_TypeDefault);
            properties.Mask.Set(EffectGameStatic.Index_ColorA,
                properties.Color_A != EffectStatic.Color_ADefault);
            properties.Mask.Set(EffectGameStatic.Index_ColorB,
                properties.Color_B != EffectStatic.Color_BDefault);
            properties.Mask.Set(EffectGameStatic.Index_Gradient,
                properties.Color_Gradient.Any()); // empty gradient is default
            properties.Mask.Set(EffectGameStatic.Index_ColorBySpeedRange,
                properties.Color_Type != EffectStatic.Color_TypeDefault);
        }
        
        private static void GetEffectScale(int frame, ref EffectProperties properties,
            ref EffectScaleState state, ref FastNoise noise)
        {
            properties.Scale_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectScaleType.Value:
                    properties.Scale_A = state.ScaleA.GetFloat2(ref noise, frame);
                    properties.Scale_B = EffectStatic.Scale_BDefault;
                    properties.Scale_CurveX = CurveState.Default;
                    properties.Scale_CurveY = CurveState.Default;
                    properties.Scale_BySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
                    break;
                case EffectScaleType.CurvesOverLife:
                    properties.Scale_A = EffectStatic.Scale_ADefault;
                    properties.Scale_B = EffectStatic.Scale_BDefault;
                    properties.Scale_CurveX = state.CurveX;
                    properties.Scale_CurveY = state.CurveY;
                    properties.Scale_BySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
                    break;
                case EffectScaleType.CurvesBySpeed:
                    properties.Scale_A = EffectStatic.Scale_ADefault;
                    properties.Scale_B = EffectStatic.Scale_BDefault;
                    properties.Scale_CurveX = state.CurveX;
                    properties.Scale_CurveY = state.CurveY;
                    properties.Scale_BySpeedRange = state.ScaleA.GetFloat2(ref noise, frame);
                    break;
                case EffectScaleType.RandomUniform:
                case EffectScaleType.RandomPerComponent:
                    properties.Scale_A = state.ScaleA.GetFloat2(ref noise, frame);
                    properties.Scale_B = state.ScaleB.GetFloat2(ref noise, frame);
                    properties.Scale_CurveX = CurveState.Default;
                    properties.Scale_CurveY = CurveState.Default;
                    properties.Scale_BySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
                    break;
                default:
                    properties.Scale_A = EffectStatic.Scale_ADefault;
                    properties.Scale_B = EffectStatic.Scale_BDefault;
                    properties.Scale_CurveX = CurveState.Default;
                    properties.Scale_CurveY = CurveState.Default;
                    properties.Scale_BySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ScaleType,
                properties.Scale_Type != EffectStatic.Scale_TypeDefault);
            properties.Mask.Set(EffectGameStatic.Index_ScaleA,
                properties.Scale_A != EffectStatic.Scale_ADefault);
            properties.Mask.Set(EffectGameStatic.Index_ScaleB,
                properties.Scale_B != EffectStatic.Scale_BDefault);
            properties.Mask.Set(EffectGameStatic.Index_ScaleCurveX,
                properties.Scale_CurveX.Any()); // empty curve is default
            properties.Mask.Set(EffectGameStatic.Index_ScaleCurveY,
                properties.Scale_CurveY.Any()); // empty curve is default
            properties.Mask.Set(EffectGameStatic.Index_ScaleBySpeedRange,
                properties.Scale_BySpeedRange != EffectStatic.Scale_BySpeedRangeDefault);
        }
        
        private static void GetEffectAngle(int frame, ref EffectProperties properties,
            ref EffectAngleState state, ref FastNoise noise)
        {
            properties.Angle_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectAngleType.Value:
                    properties.Angle_A = state.AngleA.GetFloat(ref noise, frame);
                    properties.Angle_B = EffectStatic.Angle_BDefault;
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;
                    break;
                case EffectAngleType.CurvesOverLife:
                    properties.Angle_A = EffectStatic.Angle_ADefault;
                    properties.Angle_B = EffectStatic.Angle_BDefault;
                    properties.Angle_Curve = state.Curve;
                    properties.Angle_BySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;
                    break;
                case EffectAngleType.CurvesBySpeed:
                    properties.Angle_A = EffectStatic.Angle_ADefault;
                    properties.Angle_B = EffectStatic.Angle_BDefault;
                    properties.Angle_Curve = state.Curve;
                    properties.Angle_BySpeedRange = state.SpeedRange.GetFloat2(ref noise, frame);
                    break;
                case EffectAngleType.RandomUniform:
                case EffectAngleType.RandomPerComponent:
                    properties.Angle_A = state.AngleA.GetFloat(ref noise, frame);
                    properties.Angle_B = state.AngleB.GetFloat(ref noise, frame);
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;
                    break;
                default:
                    properties.Angle_A = EffectStatic.Angle_ADefault;
                    properties.Angle_B = EffectStatic.Angle_BDefault;
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_AngleType,
                properties.Angle_Type != EffectStatic.Angle_TypeDefault);
            properties.Mask.Set(EffectGameStatic.Index_AngleA,
                HasDiff(properties.Angle_A, EffectStatic.Angle_ADefault));
            properties.Mask.Set(EffectGameStatic.Index_AngleB,
                HasDiff(properties.Angle_B, EffectStatic.Angle_BDefault));
            properties.Mask.Set(EffectGameStatic.Index_AngleCurve,
                properties.Angle_Curve.Any()); // empty curve is default
            properties.Mask.Set(EffectGameStatic.Index_AngleBySpeedRange,
                properties.Angle_BySpeedRange != EffectStatic.Angle_BySpeedRangeDefault);
        }
        
        private static bool HasDiff(float a, float b) => !UtilsMath.Approximately(a, b);
    }
}