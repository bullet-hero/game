using System;
using BH.Player.Models;
using BH.Player.Renderers;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BHSDK.Models;
using BHSDK.Models.Enum.Effects;
using Core.Extensions;
using Core.Models;
using Core.Models.Objects;
using Core.Models.Values;
using Core.Services;
using Core.Utils;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.Player.Utils
{
    public static class EffectMath
    {
        public static void SetEffect(this VisualEffect effect, ref UniversalVFXData data, int effectIndex, int propertyIndex, 
            TextureRegistry registry, EffectPropertyPool<AnimationCurve> curvePool, EffectPropertyPool<Gradient> gradientPool)
        {
            var userProperty = EffectShaderStatic.UserProperties[propertyIndex];
            
            if (userProperty.PropertyType == typeof(bool))
            {
                var value = UniversalVFXData.GetData<bool>(ref data, propertyIndex);
                effect.SetBool(userProperty.ShaderID, value);
            }
            else if (userProperty.PropertyType == typeof(int))
            {
                var value = UniversalVFXData.GetData<int>(ref data, propertyIndex);
                effect.SetInt(userProperty.ShaderID, value);
            }
            else if (userProperty.PropertyType == typeof(uint))
            {
                var value = UniversalVFXData.GetData<uint>(ref data, propertyIndex);
                effect.SetUInt(userProperty.ShaderID, value);
            }
            else if (userProperty.PropertyType == typeof(float))
            {
                var value = UniversalVFXData.GetData<float>(ref data, propertyIndex);
                effect.SetFloat(userProperty.ShaderID, value);
            }
            else if (userProperty.PropertyType == typeof(Vector2))
            {
                var value = UniversalVFXData.GetData<Vector2>(ref data, propertyIndex);
                effect.SetVector2(userProperty.ShaderID, value);
            }
            else if (userProperty.PropertyType == typeof(Vector3))
            {
                var value = UniversalVFXData.GetData<Vector3>(ref data, propertyIndex);
                effect.SetVector3(userProperty.ShaderID, value);
            }
            else if (userProperty.PropertyType == typeof(Vector4))
            {
                var value = UniversalVFXData.GetData<Vector4>(ref data, propertyIndex);
                effect.SetVector4(userProperty.ShaderID, value);
            }
            else if (userProperty.PropertyType == typeof(Texture))
            {
                var index = UniversalVFXData.GetData<int>(ref data, propertyIndex);
                var texture = registry.GetTexture(index);
                effect.SetTexture(userProperty.ShaderID, texture);
            }
            else if (userProperty.PropertyType == typeof(AnimationCurve))
            {
                var state = UniversalVFXData.GetData<CurveState>(ref data, propertyIndex);
                var curve = curvePool.Get(effectIndex, propertyIndex);
                curve.Initialize(ref state);
                effect.SetAnimationCurve(userProperty.ShaderID, curve);
            }
            else if (userProperty.PropertyType == typeof(Gradient))
            {
                var state = UniversalVFXData.GetData<GradientState>(ref data, propertyIndex);
                var gradient = gradientPool.Get(effectIndex, propertyIndex);
                gradient.Initialize(ref state);
                effect.SetGradient(userProperty.ShaderID, gradient);
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(userProperty.PropertyType));
            }
            
            // Unsupported stuff, just don't have this types in UniversalVFX
            
            // else if (userProperty.PropertyType == typeof(Matrix4x4))
            // {
                // var value = UniversalVFXData.GetData<Matrix4x4>(ref data, propertyIndex);
                // effect.SetMatrix4x4(userProperty.ShaderID, value);
            // }
            // else if (userProperty.PropertyType == typeof(Mesh))
            // { effect.SetMesh(userProperty.ShaderID, value); }
            // else if (userProperty.PropertyType == typeof(SkinnedMeshRenderer))
            // { effect.SetSkinnedMeshRenderer(userProperty.ShaderID, value); }
            // else if (userProperty.PropertyType == typeof(GraphicsBuffer))
            // { effect.SetGraphicsBuffer(userProperty.ShaderID, value); }
        }
        
        public static void GetEffect(int frame, ref EffectInstance instance, 
            ref FastNoise noise, ref ThemeMatrix themeMatrix, out UniversalVFXData effect, out FixedBitArray64 mask)
        {
            effect = new UniversalVFXData();
            mask = new FixedBitArray64();
            
            GetEffectCore(frame, ref effect, ref mask, ref instance.Core, ref noise);
            GetEffectForces(frame, ref effect, ref mask, ref instance.Forces, ref noise);
            
            GetEffectShape(frame, ref effect, ref mask, ref instance.Shape, ref noise);
            GetEffectShapeSpread(frame, ref effect, ref mask, ref instance.Shape.Spread, ref noise);
            GetEffectCollision(ref effect, ref mask);
            
            GetEffectColor(frame, ref effect, ref mask, ref instance.Color, ref noise, ref themeMatrix);
            GetEffectScale(frame, ref effect, ref mask, ref instance.Scale, ref noise);
            GetEffectAngle(frame, ref effect, ref mask, ref instance.Angle, ref noise);
        }

        private static void GetEffectCore(int frame, ref UniversalVFXData effect, ref FixedBitArray64 mask,
            ref EffectCoreState state, ref FastNoise noise)
        {
            effect.Core_Loop = state.Loop;
            effect.Core_ParticleCount = state.ParticleCount;
            effect.Core_LifetimeBounds = state.LifetimeBounds.GetFloat2(ref noise, frame);
            effect.Core_ParticlePivot = state.ParticlePivot.GetFloat2(ref noise, frame);
            effect.Core_ParticleTextureIndex = state.ParticleTextureIndex;
            
            mask.Set(EffectShaderStatic.Index_Loop,
                effect.Core_Loop != EffectStatic.Core_LoopDefault);
            mask.Set(EffectShaderStatic.Index_ParticleCount,
                effect.Core_ParticleCount != EffectStatic.Core_ParticleCountDefault);
            mask.Set(EffectShaderStatic.Index_LifetimeBounds,
                effect.Core_LifetimeBounds != EffectStatic.Core_LifetimeBoundsDefault);
            mask.Set(EffectShaderStatic.Index_Pivot,
                effect.Core_ParticlePivot != EffectStatic.Core_PivotDefault);
            mask.Set(EffectShaderStatic.Index_ParticleTexture,
                effect.Core_ParticleTextureIndex != EffectStatic.Core_ParticleTextureIdDefault);
        }
        
        private static void GetEffectForces(int frame, ref UniversalVFXData effect, ref FixedBitArray64 mask,
            ref EffectForcesState state, ref FastNoise noise)
        {
            effect.Forces_StartGravityMin = state.StartGravityMin.GetFloat(ref noise, frame);
            effect.Forces_StartGravityMax = state.StartGravityMax.GetFloat(ref noise, frame);
            effect.Forces_StartVelocityMin = state.StartVelocityMin.GetFloat2(ref noise, frame);
            effect.Forces_StartVelocityMax = state.StartVelocityMax.GetFloat2(ref noise, frame);
            effect.Forces_StartAngularVelocityMin = state.StartAngularVelocityMin.GetFloat(ref noise, frame);
            effect.Forces_StartAngularVelocityMax = state.StartAngularVelocityMax.GetFloat(ref noise, frame);
            effect.Forces_OrbitalVelocity = state.OrbitalVelocity.GetFloat3(ref noise, frame);
            effect.Forces_LinearVelocity = state.LinearVelocity.GetFloat2(ref noise, frame);
            effect.Forces_OrbitalCenterOffset = state.OrbitalCenterOffset.GetFloat3(ref noise, frame);
            effect.Forces_VelocitySpeed = state.VelocitySpeed.GetFloat(ref noise, frame);
            effect.Forces_LinearForce = state.LinearForce.GetFloat2(ref noise, frame);
            
            mask.Set(EffectShaderStatic.Index_StartGravityMin,
                !UtilsMath.Approximately(effect.Forces_StartGravityMin, EffectStatic.Forces_StartGravityMinDefault));
            mask.Set(EffectShaderStatic.Index_StartGravityMax,
                !UtilsMath.Approximately(effect.Forces_StartGravityMax, EffectStatic.Forces_StartGravityMaxDefault));
            mask.Set(EffectShaderStatic.Index_StartVelocityMin,
                effect.Forces_StartVelocityMin != EffectStatic.Forces_StartVelocityMinDefault);
            mask.Set(EffectShaderStatic.Index_StartVelocityMax,
                effect.Forces_StartVelocityMax != EffectStatic.Forces_StartVelocityMaxDefault);
            mask.Set(EffectShaderStatic.Index_StartAngularVelocityMin,
                !UtilsMath.Approximately(effect.Forces_StartAngularVelocityMin, EffectStatic.Forces_StartAngularVelocityMinDefault));
            mask.Set(EffectShaderStatic.Index_StartAngularVelocityMax,
                !UtilsMath.Approximately(effect.Forces_StartAngularVelocityMax, EffectStatic.Forces_StartAngularVelocityMaxDefault));
            mask.Set(EffectShaderStatic.Index_OrbitalVelocity,
                effect.Forces_OrbitalVelocity != EffectStatic.Forces_OrbitalVelocityDefault);
            mask.Set(EffectShaderStatic.Index_LinearVelocity,
                effect.Forces_LinearVelocity != EffectStatic.Forces_LinearVelocityDefault);
            mask.Set(EffectShaderStatic.Index_OrbitalCenterOffset,
                effect.Forces_OrbitalCenterOffset != EffectStatic.Forces_OrbitalCenterOffsetDefault);
            mask.Set(EffectShaderStatic.Index_VelocitySpeed,
                !UtilsMath.Approximately(effect.Forces_VelocitySpeed, EffectStatic.Forces_VelocitySpeedDefault));
            mask.Set(EffectShaderStatic.Index_LinearForce,
                effect.Forces_LinearForce != EffectStatic.Forces_LinearForceDefault);
        }
        
        private static void GetEffectShape(int frame, ref UniversalVFXData effect, ref FixedBitArray64 mask,
            ref EffectShapeState state, ref FastNoise noise)
        {
            effect.Shape_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectShapeType.Circle:
                    effect.Shape_CircleRadius = state.Value1.GetFloat(ref noise, frame);
                    effect.Shape_Arc = state.Arc.GetFloat(ref noise, frame);
                    effect.Shape_CircleThickness = state.Value2.GetFloat(ref noise, frame);
                    effect.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    effect.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    effect.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    effect.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    effect.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    effect.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    effect.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
                case EffectShapeType.Line:
                    effect.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    effect.Shape_Arc = EffectStatic.Shape_ArcDefault;
                    effect.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    effect.Shape_LineStart = state.LineStart.GetFloat2(ref noise, frame);
                    effect.Shape_LineEnd = state.LineEnd.GetFloat2(ref noise, frame);
                    effect.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    effect.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    effect.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    effect.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    effect.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
                case EffectShapeType.Cone:
                    effect.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    effect.Shape_Arc = state.Arc.GetFloat(ref noise, frame);
                    effect.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    effect.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    effect.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    effect.Shape_ConeBaseRadius = state.Value2.GetFloat(ref noise, frame);
                    effect.Shape_ConeTopRadius = state.Value1.GetFloat(ref noise, frame);
                    effect.Shape_ConeHeight = state.Height.GetFloat(ref noise, frame);
                    effect.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    effect.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
                case EffectShapeType.Torus:
                    effect.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    effect.Shape_Arc = state.Arc.GetFloat(ref noise, frame);
                    effect.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    effect.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    effect.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    effect.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    effect.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    effect.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    effect.Shape_TorusRadiusMinor = state.Value1.GetFloat(ref noise, frame);
                    effect.Shape_TorusRadiusMajor = state.Value2.GetFloat(ref noise, frame);
                    break;
                case EffectShapeType.Point:
                case EffectShapeType.Rectangle:
                default:
                    effect.Shape_CircleRadius = EffectStatic.Shape_CircleRadiusDefault;
                    effect.Shape_Arc = EffectStatic.Shape_ArcDefault;
                    effect.Shape_CircleThickness = EffectStatic.Shape_CircleThicknessDefault;
                    effect.Shape_LineStart = EffectStatic.Shape_LineStartDefault;
                    effect.Shape_LineEnd = EffectStatic.Shape_LineEndDefault;
                    effect.Shape_ConeBaseRadius = EffectStatic.Shape_ConeBaseRadiusDefault;
                    effect.Shape_ConeTopRadius = EffectStatic.Shape_ConeTopRadiusDefault;
                    effect.Shape_ConeHeight = EffectStatic.Shape_ConeHeightDefault;
                    effect.Shape_TorusRadiusMinor = EffectStatic.Shape_TorusRadiusMinorDefault;
                    effect.Shape_TorusRadiusMajor = EffectStatic.Shape_TorusRadiusMajorDefault;
                    break;
            }
            
            mask.Set(EffectShaderStatic.Index_ShapeType,
                effect.Shape_Type != EffectStatic.Shape_TypeDefault);
            mask.Set(EffectShaderStatic.Index_CircleRadius,
                !UtilsMath.Approximately(effect.Shape_CircleRadius, EffectStatic.Shape_CircleRadiusDefault));
            mask.Set(EffectShaderStatic.Index_ShapeArc,
                !UtilsMath.Approximately(effect.Shape_Arc, EffectStatic.Shape_ArcDefault));
            mask.Set(EffectShaderStatic.Index_CircleThickness,
                !UtilsMath.Approximately(effect.Shape_CircleThickness, EffectStatic.Shape_CircleThicknessDefault));
            mask.Set(EffectShaderStatic.Index_LineStart,
                effect.Shape_LineStart != EffectStatic.Shape_LineStartDefault);
            mask.Set(EffectShaderStatic.Index_LineEnd,
                effect.Shape_LineEnd != EffectStatic.Shape_LineEndDefault);
            mask.Set(EffectShaderStatic.Index_ConeBaseRadius,
                !UtilsMath.Approximately(effect.Shape_ConeBaseRadius, EffectStatic.Shape_ConeBaseRadiusDefault));
            mask.Set(EffectShaderStatic.Index_ConeTopRadius,
                !UtilsMath.Approximately(effect.Shape_ConeTopRadius, EffectStatic.Shape_ConeTopRadiusDefault));
            mask.Set(EffectShaderStatic.Index_ConeHeight,
                !UtilsMath.Approximately(effect.Shape_ConeHeight, EffectStatic.Shape_ConeHeightDefault));
            mask.Set(EffectShaderStatic.Index_TorusRadiusMinor,
                !UtilsMath.Approximately(effect.Shape_TorusRadiusMinor, EffectStatic.Shape_TorusRadiusMinorDefault));
            mask.Set(EffectShaderStatic.Index_TorusRadiusMajor,
                !UtilsMath.Approximately(effect.Shape_TorusRadiusMajor, EffectStatic.Shape_TorusRadiusMajorDefault));
        }
        
        private static void GetEffectShapeSpread(int frame, ref UniversalVFXData effect, ref FixedBitArray64 mask,
            ref EffectShapeSpreadState state, ref FastNoise noise)
        {
            effect.ShapeSpread_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectShapeSpreadType.Random:
                    effect.ShapeSpread_Spread = state.Spread.GetFloat(ref noise, frame);
                    effect.ShapeSpread_Speed = EffectStatic.ShapeSpread_SpeedDefault;
                    break;
                case EffectShapeSpreadType.Loop:
                case EffectShapeSpreadType.PingPong:
                    effect.ShapeSpread_Spread = state.Spread.GetFloat(ref noise, frame);
                    effect.ShapeSpread_Speed = state.Speed.GetFloat(ref noise, frame);
                    break;
                case EffectShapeSpreadType.Sine:
                default:
                    effect.ShapeSpread_Spread = EffectStatic.ShapeSpread_SpreadDefault;
                    effect.ShapeSpread_Speed = EffectStatic.ShapeSpread_SpeedDefault;
                    break;
            }
            
            mask.Set(EffectShaderStatic.Index_ShapeSpreadType,
                effect.ShapeSpread_Type != EffectStatic.ShapeSpread_TypeDefault);
            mask.Set(EffectShaderStatic.Index_ShapeSpread,
                !UtilsMath.Approximately(effect.ShapeSpread_Spread, EffectStatic.ShapeSpread_SpreadDefault));
            mask.Set(EffectShaderStatic.Index_ShapeSpreadSpeed,
                !UtilsMath.Approximately(effect.ShapeSpread_Speed, EffectStatic.ShapeSpread_SpeedDefault));
        }
        
        private static void GetEffectCollision(ref UniversalVFXData effect, ref FixedBitArray64 mask)
        {
            // TODO update this part when I start to implement collision like it should be (need special player context)
            
            effect.Collision_Position = EffectStatic.Collision_PositionDefault;
            effect.Collision_Rotation = EffectStatic.Collision_RotationDefault;
            effect.Collision_Scale = EffectStatic.Collision_ScaleDefault;
            effect.Collision_Has = EffectStatic.Collision_HasDefault;
            
            mask.Set(EffectShaderStatic.Index_CollisionPosition,
                effect.Collision_Position != EffectStatic.Collision_PositionDefault);
            mask.Set(EffectShaderStatic.Index_CollisionRotation,
                !UtilsMath.Approximately(effect.Collision_Rotation, EffectStatic.Collision_RotationDefault));
            mask.Set(EffectShaderStatic.Index_CollisionScale,
                effect.Collision_Scale != EffectStatic.Collision_ScaleDefault);
            mask.Set(EffectShaderStatic.Index_HasCollision,
                effect.Collision_Has != EffectStatic.Collision_HasDefault);
        }
        
        private static void GetEffectColor(int frame, ref UniversalVFXData effect, ref FixedBitArray64 mask,
            ref EffectColorState state, ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            effect.Color_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectColorType.Value:
                    effect.Color_A = state.ColorA.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    effect.Color_B = EffectStatic.Color_BDefault;
                    effect.Color_Gradient = GradientState.Default;
                    effect.Color_BySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
                    break;
                case EffectColorType.GradientBySpeed:
                    effect.Color_A = EffectStatic.Color_ADefault;
                    effect.Color_B = EffectStatic.Color_BDefault;
                    effect.Color_Gradient = state.Gradient;
                    effect.Color_BySpeedRange = state.SpeedRange.GetFloat2(ref noise, frame);
                    break;
                case EffectColorType.GradientOverLife:
                case EffectColorType.GradientRandom:
                    effect.Color_A = EffectStatic.Color_ADefault;
                    effect.Color_B = EffectStatic.Color_BDefault;
                    effect.Color_Gradient = state.Gradient;
                    effect.Color_BySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
                    break;
                case EffectColorType.RandomUniform:
                case EffectColorType.RandomPerComponent:
                    effect.Color_A = state.ColorA.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    effect.Color_B = state.ColorB.GetColor(ref noise, ref themeMatrix, frame).ToColor();
                    effect.Color_Gradient = GradientState.Default;
                    effect.Color_BySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
                    break;
                default:
                    effect.Color_A = EffectStatic.Color_ADefault;
                    effect.Color_B = EffectStatic.Color_BDefault;
                    effect.Color_Gradient = GradientState.Default;
                    effect.Color_BySpeedRange = EffectStatic.Color_BySpeedRangeDefault;
                    break;
            }
            
            mask.Set(EffectShaderStatic.Index_ColorType,
                effect.Color_Type != EffectStatic.Color_TypeDefault);
            mask.Set(EffectShaderStatic.Index_ColorA,
                effect.Color_A != EffectStatic.Color_ADefault);
            mask.Set(EffectShaderStatic.Index_ColorB,
                effect.Color_B != EffectStatic.Color_BDefault);
            mask.Set(EffectShaderStatic.Index_Gradient,
                !effect.Color_Gradient.Any()); // empty gradient is default
            mask.Set(EffectShaderStatic.Index_ColorBySpeedRange,
                effect.Color_Type != EffectStatic.Color_TypeDefault);
        }
        
        private static void GetEffectScale(int frame, ref UniversalVFXData effect, ref FixedBitArray64 mask,
            ref EffectScaleState state, ref FastNoise noise)
        {
            effect.Scale_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectScaleType.Value:
                    effect.Scale_A = state.ScaleA.GetFloat2(ref noise, frame);
                    effect.Scale_B = EffectStatic.Scale_BDefault;
                    effect.Scale_CurveX = CurveState.Default;
                    effect.Scale_CurveY = CurveState.Default;
                    effect.Scale_BySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
                    break;
                case EffectScaleType.CurvesOverLife:
                    effect.Scale_A = EffectStatic.Scale_ADefault;
                    effect.Scale_B = EffectStatic.Scale_BDefault;
                    effect.Scale_CurveX = state.CurveX;
                    effect.Scale_CurveY = state.CurveY;
                    effect.Scale_BySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
                    break;
                case EffectScaleType.CurvesBySpeed:
                    effect.Scale_A = EffectStatic.Scale_ADefault;
                    effect.Scale_B = EffectStatic.Scale_BDefault;
                    effect.Scale_CurveX = state.CurveX;
                    effect.Scale_CurveY = state.CurveY;
                    effect.Scale_BySpeedRange = state.ScaleA.GetFloat2(ref noise, frame);
                    break;
                case EffectScaleType.RandomUniform:
                case EffectScaleType.RandomPerComponent:
                    effect.Scale_A = state.ScaleA.GetFloat2(ref noise, frame);
                    effect.Scale_B = state.ScaleB.GetFloat2(ref noise, frame);
                    effect.Scale_CurveX = CurveState.Default;
                    effect.Scale_CurveY = CurveState.Default;
                    effect.Scale_BySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
                    break;
                default:
                    effect.Scale_A = EffectStatic.Scale_ADefault;
                    effect.Scale_B = EffectStatic.Scale_BDefault;
                    effect.Scale_CurveX = CurveState.Default;
                    effect.Scale_CurveY = CurveState.Default;
                    effect.Scale_BySpeedRange = EffectStatic.Scale_BySpeedRangeDefault;
                    break;
            }
            
            mask.Set(EffectShaderStatic.Index_ScaleType,
                effect.Scale_Type != EffectStatic.Scale_TypeDefault);
            mask.Set(EffectShaderStatic.Index_ScaleA,
                effect.Scale_A != EffectStatic.Scale_ADefault);
            mask.Set(EffectShaderStatic.Index_ScaleB,
                effect.Scale_B != EffectStatic.Scale_BDefault);
            mask.Set(EffectShaderStatic.Index_ScaleCurveX,
                !effect.Scale_CurveX.Any()); // empty curve is default
            mask.Set(EffectShaderStatic.Index_ScaleCurveY,
                !effect.Scale_CurveY.Any()); // empty curve is default
            mask.Set(EffectShaderStatic.Index_ScaleBySpeedRange,
                effect.Scale_BySpeedRange != EffectStatic.Scale_BySpeedRangeDefault);
        }
        
        private static void GetEffectAngle(int frame, ref UniversalVFXData effect, ref FixedBitArray64 mask,
            ref EffectAngleState state, ref FastNoise noise)
        {
            effect.Angle_Type = (byte)state.Type;
            switch (state.Type)
            {
                case EffectAngleType.Value:
                    effect.Angle_A = state.AngleA.GetFloat(ref noise, frame);
                    effect.Angle_B = EffectStatic.Angle_BDefault;
                    effect.Angle_Curve = CurveState.Default;
                    effect.Angle_BySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;
                    break;
                case EffectAngleType.CurvesOverLife:
                    effect.Angle_A = EffectStatic.Angle_ADefault;
                    effect.Angle_B = EffectStatic.Angle_BDefault;
                    effect.Angle_Curve = state.Curve;
                    effect.Angle_BySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;
                    break;
                case EffectAngleType.CurvesBySpeed:
                    effect.Angle_A = EffectStatic.Angle_ADefault;
                    effect.Angle_B = EffectStatic.Angle_BDefault;
                    effect.Angle_Curve = state.Curve;
                    effect.Angle_BySpeedRange = state.SpeedRange.GetFloat2(ref noise, frame);
                    break;
                case EffectAngleType.RandomUniform:
                case EffectAngleType.RandomPerComponent:
                    effect.Angle_A = state.AngleA.GetFloat(ref noise, frame);
                    effect.Angle_B = state.AngleB.GetFloat(ref noise, frame);
                    effect.Angle_Curve = CurveState.Default;
                    effect.Angle_BySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;
                    break;
                default:
                    effect.Angle_A = EffectStatic.Angle_ADefault;
                    effect.Angle_B = EffectStatic.Angle_BDefault;
                    effect.Angle_Curve = CurveState.Default;
                    effect.Angle_BySpeedRange = EffectStatic.Angle_BySpeedRangeDefault;
                    break;
            }
            
            mask.Set(EffectShaderStatic.Index_AngleType,
                effect.Angle_Type != EffectStatic.Angle_TypeDefault);
            mask.Set(EffectShaderStatic.Index_AngleA,
                !UtilsMath.Approximately(effect.Angle_A, EffectStatic.Angle_ADefault));
            mask.Set(EffectShaderStatic.Index_AngleB,
                !UtilsMath.Approximately(effect.Angle_B, EffectStatic.Angle_BDefault));
            mask.Set(EffectShaderStatic.Index_AngleCurve,
                !effect.Angle_Curve.Any()); // empty curve is default
            mask.Set(EffectShaderStatic.Index_AngleBySpeedRange,
                effect.Angle_BySpeedRange != EffectStatic.Angle_BySpeedRangeDefault);
        }
    }
}