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
                properties.Core_Loop != EffectStatic.Core_Loop_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleCount,
                properties.Core_ParticleCount != EffectStatic.Core_ParticleCount_Default);
            properties.Mask.Set(EffectGameStatic.Index_LifetimeBounds,
                properties.Core_LifetimeBounds != EffectGameStatic.Core_LifetimeBounds_Default);
            properties.Mask.Set(EffectGameStatic.Index_Pivot,
                properties.Core_ParticlePivot != EffectGameStatic.Core_Pivot_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleTexture,
                properties.Core_TextureResourceId != EffectStatic.Core_TextureResourceId_Default);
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
                HasDiff(properties.Forces_StartGravityMin, EffectStatic.Forces_StartGravityMin_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartGravityMax,
                HasDiff(properties.Forces_StartGravityMax, EffectStatic.Forces_StartGravityMax_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartVelocityMin,
                properties.Forces_StartVelocityMin != EffectGameStatic.Forces_StartVelocityMin_Default);
            properties.Mask.Set(EffectGameStatic.Index_StartVelocityMax,
                properties.Forces_StartVelocityMax != EffectGameStatic.Forces_StartVelocityMax_Default);
            properties.Mask.Set(EffectGameStatic.Index_StartAngularVelocityMin,
                HasDiff(properties.Forces_StartAngularVelocityMin, EffectStatic.Forces_StartAngularVelocityMin_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartAngularVelocityMax,
                HasDiff(properties.Forces_StartAngularVelocityMax, EffectStatic.Forces_StartAngularVelocityMax_Default));
            properties.Mask.Set(EffectGameStatic.Index_OrbitalVelocity,
                properties.Forces_OrbitalVelocity != EffectGameStatic.Forces_OrbitalVelocity_Default);
            properties.Mask.Set(EffectGameStatic.Index_LinearVelocity,
                properties.Forces_LinearVelocity != EffectGameStatic.Forces_LinearVelocity_Default);
            properties.Mask.Set(EffectGameStatic.Index_OrbitalCenterOffset,
                properties.Forces_OrbitalCenterOffset != EffectGameStatic.Forces_OrbitalCenterOffset_Default);
            properties.Mask.Set(EffectGameStatic.Index_VelocitySpeed,
                HasDiff(properties.Forces_VelocitySpeed, EffectStatic.Forces_VelocitySpeed_Default));
            properties.Mask.Set(EffectGameStatic.Index_LinearForce,
                properties.Forces_LinearForce != EffectGameStatic.Forces_LinearForce_Default);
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
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Line:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadius_Default;
                    properties.Shape_Arc = EffectStatic.Shape_Arc_Default;
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThickness_Default;
                    properties.Shape_LineStart = state.Vector1.GetFloat2(ref noise, frame);
                    properties.Shape_LineEnd = state.Vector2.GetFloat2(ref noise, frame);
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Cone:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadius_Default;
                    properties.Shape_Arc = state.Arc.GetFloat(ref noise, frame);
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThickness_Default;
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = state.Value2.GetFloat(ref noise, frame);
                    properties.Shape_ConeTopRadius = state.Value1.GetFloat(ref noise, frame);
                    properties.Shape_ConeHeight = state.Height.GetFloat(ref noise, frame);
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Torus:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadius_Default;
                    properties.Shape_Arc = state.Arc.GetFloat(ref noise, frame);
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThickness_Default;
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = state.Value1.GetFloat(ref noise, frame);
                    properties.Shape_TorusRadiusMajor = state.Value2.GetFloat(ref noise, frame);
                    break;
                case EffectShapeType.Rectangle:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadius_Default;
                    properties.Shape_Arc = EffectStatic.Shape_Arc_Default;
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThickness_Default;
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = state.Vector1.GetFloat2(ref noise, frame);
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Point:
                default:
                    properties.Shape_CircleRadius = EffectStatic.Shape_CircleRadius_Default;
                    properties.Shape_Arc = EffectStatic.Shape_Arc_Default;
                    properties.Shape_CircleThickness = EffectStatic.Shape_CircleThickness_Default;
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectStatic.Shape_ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajor_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ShapeType,
                properties.Shape_Type != EffectStatic.Shape_Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_CircleRadius,
                HasDiff(properties.Shape_CircleRadius, EffectStatic.Shape_CircleRadius_Default));
            properties.Mask.Set(EffectGameStatic.Index_ShapeArc,
                HasDiff(properties.Shape_Arc, EffectStatic.Shape_Arc_Default));
            properties.Mask.Set(EffectGameStatic.Index_CircleThickness,
                HasDiff(properties.Shape_CircleThickness, EffectStatic.Shape_CircleThickness_Default));
            properties.Mask.Set(EffectGameStatic.Index_LineStart,
                properties.Shape_LineStart != EffectGameStatic.Shape_LineStart_Default);
            properties.Mask.Set(EffectGameStatic.Index_LineEnd,
                properties.Shape_LineEnd != EffectGameStatic.Shape_LineEnd_Default);
            properties.Mask.Set(EffectGameStatic.Index_BoxSize,
                properties.Shape_BoxSize != EffectGameStatic.Shape_BoxSize_Default);
            properties.Mask.Set(EffectGameStatic.Index_ConeBaseRadius,
                HasDiff(properties.Shape_ConeBaseRadius, EffectStatic.Shape_ConeBaseRadius_Default));
            properties.Mask.Set(EffectGameStatic.Index_ConeTopRadius,
                HasDiff(properties.Shape_ConeTopRadius, EffectStatic.Shape_ConeTopRadius_Default));
            properties.Mask.Set(EffectGameStatic.Index_ConeHeight,
                HasDiff(properties.Shape_ConeHeight, EffectStatic.Shape_ConeHeight_Default));
            properties.Mask.Set(EffectGameStatic.Index_TorusRadiusMinor,
                HasDiff(properties.Shape_TorusRadiusMinor, EffectStatic.Shape_TorusRadiusMinor_Default));
            properties.Mask.Set(EffectGameStatic.Index_TorusRadiusMajor,
                HasDiff(properties.Shape_TorusRadiusMajor, EffectStatic.Shape_TorusRadiusMajor_Default));
        }
        
        private static void GetEffectShapeSpread(int frame, ref EffectProperties properties,
            ref EffectShapeSpreadState state, ref FastNoise noise)
        {
            properties.ShapeSpread_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectShapeSpreadType.Random:
                    properties.ShapeSpread_Spread = state.Spread.GetFloat(ref noise, frame);
                    properties.ShapeSpread_Speed = EffectStatic.ShapeSpread_Speed_Default;
                    break;
                case EffectShapeSpreadType.Loop:
                case EffectShapeSpreadType.PingPong:
                    properties.ShapeSpread_Spread = state.Spread.GetFloat(ref noise, frame);
                    properties.ShapeSpread_Speed = state.Speed.GetFloat(ref noise, frame);
                    break;
                case EffectShapeSpreadType.Sine:
                default:
                    properties.ShapeSpread_Spread = EffectStatic.ShapeSpread_Spread_Default;
                    properties.ShapeSpread_Speed = EffectStatic.ShapeSpread_Speed_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpreadType,
                properties.ShapeSpread_Type != EffectStatic.ShapeSpread_Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpread,
                HasDiff(properties.ShapeSpread_Spread, EffectStatic.ShapeSpread_Spread_Default));
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpreadSpeed,
                HasDiff(properties.ShapeSpread_Speed, EffectStatic.ShapeSpread_Speed_Default));
        }
        
        private static void GetEffectColor(int frame, ref EffectProperties properties,
            ref EffectColorState state, ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            properties.Color_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectColorType.Value:
                    properties.Color_A = state.ColorA.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    properties.Color_B = EffectGameStatic.Color_B_Default;
                    properties.Color_Gradient = GradientState.Default;
                    properties.Color_BySpeedRange = EffectGameStatic.Color_BySpeedRange_Default;
                    break;
                case EffectColorType.GradientBySpeed:
                    properties.Color_A = EffectGameStatic.Color_A_Default;
                    properties.Color_B = EffectGameStatic.Color_B_Default;
                    properties.Color_Gradient = state.Gradient;
                    properties.Color_BySpeedRange = state.SpeedRange.GetFloat2(ref noise, frame);
                    break;
                case EffectColorType.GradientOverLife:
                case EffectColorType.GradientRandom:
                    properties.Color_A = EffectGameStatic.Color_A_Default;
                    properties.Color_B = EffectGameStatic.Color_B_Default;
                    properties.Color_Gradient = state.Gradient;
                    properties.Color_BySpeedRange = EffectGameStatic.Color_BySpeedRange_Default;
                    break;
                case EffectColorType.RandomUniform:
                case EffectColorType.RandomPerComponent:
                    properties.Color_A = state.ColorA.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    properties.Color_B = state.ColorB.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    properties.Color_Gradient = GradientState.Default;
                    properties.Color_BySpeedRange = EffectGameStatic.Color_BySpeedRange_Default;
                    break;
                default:
                    properties.Color_A = EffectGameStatic.Color_A_Default;
                    properties.Color_B = EffectGameStatic.Color_B_Default;
                    properties.Color_Gradient = GradientState.Default;
                    properties.Color_BySpeedRange = EffectGameStatic.Color_BySpeedRange_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ColorType,
                properties.Color_Type != EffectStatic.Color_Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_ColorA,
                properties.Color_A != EffectGameStatic.Color_A_Default);
            properties.Mask.Set(EffectGameStatic.Index_ColorB,
                properties.Color_B != EffectGameStatic.Color_B_Default);
            properties.Mask.Set(EffectGameStatic.Index_Gradient,
                properties.Color_Gradient.Any()); // empty gradient is default
            properties.Mask.Set(EffectGameStatic.Index_ColorBySpeedRange,
                properties.Color_Type != EffectStatic.Color_Type_Default);
        }
        
        private static void GetEffectScale(int frame, ref EffectProperties properties,
            ref EffectScaleState state, ref FastNoise noise)
        {
            properties.Scale_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectScaleType.Value:
                    properties.Scale_A = state.ScaleA.GetFloat2(ref noise, frame);
                    properties.Scale_B = EffectGameStatic.Scale_B_Default;
                    properties.Scale_CurveX = CurveState.Default;
                    properties.Scale_CurveY = CurveState.Default;
                    properties.Scale_BySpeedRange = EffectGameStatic.Scale_BySpeedRange_Default;
                    break;
                case EffectScaleType.CurvesOverLife:
                    properties.Scale_A = EffectGameStatic.Scale_A_Default;
                    properties.Scale_B = EffectGameStatic.Scale_B_Default;
                    properties.Scale_CurveX = state.CurveX;
                    properties.Scale_CurveY = state.CurveY;
                    properties.Scale_BySpeedRange = EffectGameStatic.Scale_BySpeedRange_Default;
                    break;
                case EffectScaleType.CurvesBySpeed:
                    properties.Scale_A = EffectGameStatic.Scale_A_Default;
                    properties.Scale_B = EffectGameStatic.Scale_B_Default;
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
                    properties.Scale_BySpeedRange = EffectGameStatic.Scale_BySpeedRange_Default;
                    break;
                default:
                    properties.Scale_A = EffectGameStatic.Scale_A_Default;
                    properties.Scale_B = EffectGameStatic.Scale_B_Default;
                    properties.Scale_CurveX = CurveState.Default;
                    properties.Scale_CurveY = CurveState.Default;
                    properties.Scale_BySpeedRange = EffectGameStatic.Scale_BySpeedRange_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ScaleType,
                properties.Scale_Type != EffectStatic.Scale_Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_ScaleA,
                properties.Scale_A != EffectGameStatic.Scale_A_Default);
            properties.Mask.Set(EffectGameStatic.Index_ScaleB,
                properties.Scale_B != EffectGameStatic.Scale_B_Default);
            properties.Mask.Set(EffectGameStatic.Index_ScaleCurveX,
                properties.Scale_CurveX.Any()); // empty curve is default
            properties.Mask.Set(EffectGameStatic.Index_ScaleCurveY,
                properties.Scale_CurveY.Any()); // empty curve is default
            properties.Mask.Set(EffectGameStatic.Index_ScaleBySpeedRange,
                properties.Scale_BySpeedRange != EffectGameStatic.Scale_BySpeedRange_Default);
        }
        
        private static void GetEffectAngle(int frame, ref EffectProperties properties,
            ref EffectAngleState state, ref FastNoise noise)
        {
            properties.Angle_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectAngleType.Value:
                    properties.Angle_A = state.AngleA.GetFloat(ref noise, frame);
                    properties.Angle_B = EffectStatic.Angle_B_Default;
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectGameStatic.Angle_BySpeedRange_Default;
                    break;
                case EffectAngleType.CurvesOverLife:
                    properties.Angle_A = EffectStatic.Angle_A_Default;
                    properties.Angle_B = EffectStatic.Angle_B_Default;
                    properties.Angle_Curve = state.Curve;
                    properties.Angle_BySpeedRange = EffectGameStatic.Angle_BySpeedRange_Default;
                    break;
                case EffectAngleType.CurvesBySpeed:
                    properties.Angle_A = EffectStatic.Angle_A_Default;
                    properties.Angle_B = EffectStatic.Angle_B_Default;
                    properties.Angle_Curve = state.Curve;
                    properties.Angle_BySpeedRange = state.SpeedRange.GetFloat2(ref noise, frame);
                    break;
                case EffectAngleType.RandomUniform:
                case EffectAngleType.RandomPerComponent:
                    properties.Angle_A = state.AngleA.GetFloat(ref noise, frame);
                    properties.Angle_B = state.AngleB.GetFloat(ref noise, frame);
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectGameStatic.Angle_BySpeedRange_Default;
                    break;
                default:
                    properties.Angle_A = EffectStatic.Angle_A_Default;
                    properties.Angle_B = EffectStatic.Angle_B_Default;
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectGameStatic.Angle_BySpeedRange_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_AngleType,
                properties.Angle_Type != EffectStatic.Angle_Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_AngleA,
                HasDiff(properties.Angle_A, EffectStatic.Angle_A_Default));
            properties.Mask.Set(EffectGameStatic.Index_AngleB,
                HasDiff(properties.Angle_B, EffectStatic.Angle_B_Default));
            properties.Mask.Set(EffectGameStatic.Index_AngleCurve,
                properties.Angle_Curve.Any()); // empty curve is default
            properties.Mask.Set(EffectGameStatic.Index_AngleBySpeedRange,
                properties.Angle_BySpeedRange != EffectGameStatic.Angle_BySpeedRange_Default);
        }
        
        private static bool HasDiff(float a, float b) => !UtilsMath.Approximately(a, b);
    }
}