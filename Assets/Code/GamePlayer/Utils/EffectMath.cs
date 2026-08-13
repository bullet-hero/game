using System;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.States;
using BH.Core.Services.Registries;
using BH.Core.Utils;
using BH.GamePlayer.Models.Effects;
using BH.GamePlayer.Providers;
using BH.SDK.Models.Enum.Effects;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Extensions;
using BH.Shared.Logging;
using BH.Shared.Primitives;
using BH.Shared.Utils;
using UnityEngine;
using UnityEngine.VFX;

namespace BH.GamePlayer.Utils
{
    public static class EffectMath
    {
        // A graph is not obliged to expose the properties this table describes - UniversalVFX does,
        // any other asset need not, and writing into one that does not exist is an error per call
        // per frame rather than a one-off. Asking at all is what makes an arbitrary VFX asset usable
        // instead of only the two the game ships, which is the direction level-authored effects go.
        // Ask through GetSupportedMask, not one property at a time - see the note there.

        /// <summary> Does the graph currently on this effect actually expose that property? </summary>
        public static bool HasEffect(this VisualEffect effect, int propertyIndex)
        {
            var userProperty = EffectGameStatic.UserProperties[propertyIndex];
            var id = userProperty.ShaderID;

            return userProperty.PropertyType switch
            {
                EffectPropertyType.Bool => effect.HasBool(id),
                EffectPropertyType.Byte => effect.HasInt(id),
                EffectPropertyType.Int => effect.HasInt(id),
                EffectPropertyType.UInt => effect.HasUInt(id),
                EffectPropertyType.Float => effect.HasFloat(id),
                EffectPropertyType.Vector2 => effect.HasVector2(id),
                EffectPropertyType.Vector3 => effect.HasVector3(id),
                EffectPropertyType.Vector4 => effect.HasVector4(id),
                EffectPropertyType.Color => effect.HasVector4(id),
                EffectPropertyType.Texture => effect.HasTexture(id),
                EffectPropertyType.Curve => effect.HasAnimationCurve(id),
                EffectPropertyType.Gradient => effect.HasGradient(id),
                _ => false,
            };
        }

        // Whether a graph exposes a property is a property of the ASSET, not of the slot or the
        // frame - it can only change when visualEffectAsset is assigned, and the game ships two
        // assets. Asking per push meant one extra managed-to-native call per property per slot, and
        // the answer was identical every time; asking once per asset and intersecting the masks
        // removes every one of them from the per-frame path. EffectsProvider owns the cache.

        /// <summary> Which of EffectGameStatic's properties this effect's current graph actually
        /// exposes under the declared type. Build once per asset - a missing bit is a table/graph
        /// mismatch, so it is reported here rather than swallowed per call. </summary>
        public static FixedBitArray64 GetSupportedMask(this VisualEffect effect)
        {
            var mask = new FixedBitArray64();
            for (var propertyIndex = 0; propertyIndex < EffectGameStatic.UserPropertyCount; propertyIndex++)
            {
                var supported = effect.HasEffect(propertyIndex);
                mask.Set(propertyIndex, supported);

                // A skip here is NOT a fix, it is a symptom: the graph exposes that name under a
                // different type than EffectGameStatic declares, so the value never reaches it and
                // the feature is silently dead. Name it, then correct the table.
                if (!supported)
                {
                    BHLogger.LogWarning($"Property {propertyIndex} declared " +
                                        $"{EffectGameStatic.UserProperties[propertyIndex].PropertyType} is not " +
                                        $"exposed by graph {effect.visualEffectAsset} under that type - " +
                                        "skipped, and never applied", null, nameof(EffectMath));
                }
            }
            return mask;
        }

        // Callers push only what GetSupportedMask allowed, so neither SetEffect nor ResetEffect
        // asks the graph anything - they are pure writes.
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
                    var textureId = EffectProperties.GetData<TextureResourceId>(ref properties, propertyIndex);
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

        /// <summary> resetOverride false returns the pooled objects without touching the graph - for
        /// a property the graph currently on this effect does not expose. </summary>
        public static void ResetEffect(this VisualEffect effect, int effectIndex, int propertyIndex,
            EffectPropertyPool<AnimationCurve> curvePool, EffectPropertyPool<Gradient> gradientPool,
            bool resetOverride = true)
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
            if (resetOverride) effect.ResetOverride(userProperty.ShaderID);
        }
        
        public static void GetEffect(int frame, ref EffectState effectState,
            in RandomSource src, ref ThemeMatrix themeMatrix, out EffectProperties properties)
        {
            properties = new EffectProperties();
            
            GetEffectCore(frame, ref properties, ref effectState.core, src);
            GetEffectForces(frame, ref properties, ref effectState.forces, src);
            
            GetEffectShape(frame, ref properties, ref effectState.shape, src);
            GetEffectShapeSpread(frame, ref properties, ref effectState.shape.spread, src);
            
            GetEffectColor(frame, ref properties, ref effectState.color, src, ref themeMatrix);
            GetEffectScale(frame, ref properties, ref effectState.scale, src);
            GetEffectAngle(frame, ref properties, ref effectState.angle, src);
        }

        private static void GetEffectCore(int frame, ref EffectProperties properties,
            ref EffectCoreState state, in RandomSource src)
        {
            properties.Core_Render = state.render;
            properties.Core_Loop = state.loop;
            properties.Core_IsLocal = state.isLocal;
            properties.Core_ParticleCount = state.particleCount;
            properties.Core_LifetimeBounds = state.lifetimeBounds.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LifetimeBounds), frame));
            properties.Core_ParticlePivot = state.particlePivot.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_Pivot), frame));
            properties.Core_TextureResourceId = state.textureResourceId;
            properties.Core_ParticleTextureUV = state.textureResourceUV;
            
            // .
            // IsLocal picks WHICH graph the slot runs (EffectsProvider.GetAssetIndex - world and
            // local are two separate assets), and the parameter of that name inside them is wired to
            // nothing. Render feeds the `alive` attribute of a SetAttribute block in
            // VFXBasicInitialize, so pushing false made every particle spawn dead while the
            // constant-rate spawner went on spawning them: on an Adreno 618 that single
            // SetBool(Render, false) was answered with a failed command submission and then ENOMEM,
            // killing the app a few frames later. Drawing nothing is a state of the POOL SLOT, so
            // EffectsProvider disables the slot instead of telling the graph about it - which also
            // costs no spawn, no simulation and no draw, where the flag cost all three.
            //
            // Loop is still pushed, because unlike the other two it has nowhere else to live - a
            // non-looping spawn is graph behaviour. It drives VFXSpawnerConstantRate's ACTIVATION
            // slot, an even more invasive thing to switch per frame than an attribute, so a level
            // authoring Loop = false is the next candidate for the same driver failure. Verify
            // before trusting it, and if it reproduces the fix is in the asset: a Branch on the
            // spawn rate rather than an activation link.
            
            // Render and IsLocal are NOT graph properties and must never enter the override mask
            properties.Mask.Set(EffectGameStatic.Index_Loop,
                properties.Core_Loop != EffectRules.Core.Loop_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleCount,
                properties.Core_ParticleCount != EffectRules.Core.ParticleCount_Default);
            properties.Mask.Set(EffectGameStatic.Index_LifetimeBounds,
                properties.Core_LifetimeBounds != EffectGameStatic.Core_LifetimeBounds_Default);
            properties.Mask.Set(EffectGameStatic.Index_Pivot,
                properties.Core_ParticlePivot != EffectGameStatic.Core_Pivot_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleTexture,
                properties.Core_TextureResourceId != EffectRules.Core.TextureResourceId_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleTextureUV,
                properties.Core_ParticleTextureUV != EffectGameStatic.Core_ParticleTextureUV_Default);
        }
        
        private static void GetEffectForces(int frame, ref EffectProperties properties,
            ref EffectForcesState state, in RandomSource src)
        {
            properties.Forces_StartGravityMin = state.startGravityMin.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartGravityMin), frame));
            properties.Forces_StartGravityMax = state.startGravityMax.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartGravityMax), frame));
            properties.Forces_StartVelocityMin = state.startVelocityMin.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartVelocityMin), frame));
            properties.Forces_StartVelocityMax = state.startVelocityMax.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartVelocityMax), frame));
            properties.Forces_StartAngularVelocityMin = state.startAngularVelocityMin.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartAngularVelocityMin), frame));
            properties.Forces_StartAngularVelocityMax = state.startAngularVelocityMax.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartAngularVelocityMax), frame));
            properties.Forces_OrbitalVelocity = state.orbitalVelocity.GetFloat3(src.Key(RandomTracks.Effect(EffectGameStatic.Index_OrbitalVelocity), frame));
            properties.Forces_LinearVelocity = state.linearVelocity.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LinearVelocity), frame));
            properties.Forces_OrbitalCenterOffset = state.orbitalCenterOffset.GetFloat3(src.Key(RandomTracks.Effect(EffectGameStatic.Index_OrbitalCenterOffset), frame));
            properties.Forces_VelocitySpeed = state.velocitySpeed.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_VelocitySpeed), frame));
            properties.Forces_LinearForce = state.linearForce.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LinearForce), frame));
            
            properties.Mask.Set(EffectGameStatic.Index_StartGravityMin,
                HasDiff(properties.Forces_StartGravityMin, EffectRules.Forces.StartGravityMin_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartGravityMax,
                HasDiff(properties.Forces_StartGravityMax, EffectRules.Forces.StartGravityMax_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartVelocityMin,
                properties.Forces_StartVelocityMin != EffectGameStatic.Forces_StartVelocityMin_Default);
            properties.Mask.Set(EffectGameStatic.Index_StartVelocityMax,
                properties.Forces_StartVelocityMax != EffectGameStatic.Forces_StartVelocityMax_Default);
            properties.Mask.Set(EffectGameStatic.Index_StartAngularVelocityMin,
                HasDiff(properties.Forces_StartAngularVelocityMin, EffectRules.Forces.StartAngularVelocityMin_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartAngularVelocityMax,
                HasDiff(properties.Forces_StartAngularVelocityMax, EffectRules.Forces.StartAngularVelocityMax_Default));
            properties.Mask.Set(EffectGameStatic.Index_OrbitalVelocity,
                properties.Forces_OrbitalVelocity != EffectGameStatic.Forces_OrbitalVelocity_Default);
            properties.Mask.Set(EffectGameStatic.Index_LinearVelocity,
                properties.Forces_LinearVelocity != EffectGameStatic.Forces_LinearVelocity_Default);
            properties.Mask.Set(EffectGameStatic.Index_OrbitalCenterOffset,
                properties.Forces_OrbitalCenterOffset != EffectGameStatic.Forces_OrbitalCenterOffset_Default);
            properties.Mask.Set(EffectGameStatic.Index_VelocitySpeed,
                HasDiff(properties.Forces_VelocitySpeed, EffectRules.Forces.VelocitySpeed_Default));
            properties.Mask.Set(EffectGameStatic.Index_LinearForce,
                properties.Forces_LinearForce != EffectGameStatic.Forces_LinearForce_Default);
        }
        
        private static void GetEffectShape(int frame, ref EffectProperties properties,
            ref EffectShapeState state, in RandomSource src)
        {
            properties.Shape_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectShapeType.Circle:
                    properties.Shape_CircleRadius = state.value1.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_CircleRadius), frame));
                    properties.Shape_Arc = state.arc.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeArc), frame));
                    properties.Shape_CircleThickness = state.value2.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_CircleThickness), frame));
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectRules.Shape.ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Line:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = EffectRules.Shape.Arc_Default;
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = state.vector1.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LineStart), frame));
                    properties.Shape_LineEnd = state.vector2.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LineEnd), frame));
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectRules.Shape.ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Cone:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = state.arc.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeArc), frame));
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = state.value2.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ConeBaseRadius), frame));
                    properties.Shape_ConeTopRadius = state.value1.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ConeTopRadius), frame));
                    properties.Shape_ConeHeight = state.height.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ConeHeight), frame));
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Torus:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = state.arc.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeArc), frame));
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectRules.Shape.ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = state.value1.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_TorusRadiusMinor), frame));
                    properties.Shape_TorusRadiusMajor = state.value2.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_TorusRadiusMajor), frame));
                    break;
                case EffectShapeType.Rectangle:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = EffectRules.Shape.Arc_Default;
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = state.vector1.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_BoxSize), frame));
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectRules.Shape.ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Point:
                default:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = EffectRules.Shape.Arc_Default;
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = EffectGameStatic.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectGameStatic.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectGameStatic.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_ConeHeight = EffectRules.Shape.ConeHeight_Default;
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ShapeType,
                properties.Shape_Type != EffectRules.Shape.Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_CircleRadius,
                HasDiff(properties.Shape_CircleRadius, EffectRules.Shape.CircleRadius_Default));
            properties.Mask.Set(EffectGameStatic.Index_ShapeArc,
                HasDiff(properties.Shape_Arc, EffectRules.Shape.Arc_Default));
            properties.Mask.Set(EffectGameStatic.Index_CircleThickness,
                HasDiff(properties.Shape_CircleThickness, EffectRules.Shape.CircleThickness_Default));
            properties.Mask.Set(EffectGameStatic.Index_LineStart,
                properties.Shape_LineStart != EffectGameStatic.Shape_LineStart_Default);
            properties.Mask.Set(EffectGameStatic.Index_LineEnd,
                properties.Shape_LineEnd != EffectGameStatic.Shape_LineEnd_Default);
            properties.Mask.Set(EffectGameStatic.Index_BoxSize,
                properties.Shape_BoxSize != EffectGameStatic.Shape_BoxSize_Default);
            properties.Mask.Set(EffectGameStatic.Index_ConeBaseRadius,
                HasDiff(properties.Shape_ConeBaseRadius, EffectRules.Shape.ConeBaseRadius_Default));
            properties.Mask.Set(EffectGameStatic.Index_ConeTopRadius,
                HasDiff(properties.Shape_ConeTopRadius, EffectRules.Shape.ConeTopRadius_Default));
            properties.Mask.Set(EffectGameStatic.Index_ConeHeight,
                HasDiff(properties.Shape_ConeHeight, EffectRules.Shape.ConeHeight_Default));
            properties.Mask.Set(EffectGameStatic.Index_TorusRadiusMinor,
                HasDiff(properties.Shape_TorusRadiusMinor, EffectRules.Shape.TorusRadiusMinor_Default));
            properties.Mask.Set(EffectGameStatic.Index_TorusRadiusMajor,
                HasDiff(properties.Shape_TorusRadiusMajor, EffectRules.Shape.TorusRadiusMajor_Default));
        }
        
        private static void GetEffectShapeSpread(int frame, ref EffectProperties properties,
            ref EffectShapeSpreadState state, in RandomSource src)
        {
            properties.ShapeSpread_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectShapeSpreadType.Random:
                    properties.ShapeSpread_Spread = state.spread.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeSpread), frame));
                    properties.ShapeSpread_Speed = EffectRules.ShapeSpread.Speed_Default;
                    break;
                case EffectShapeSpreadType.Loop:
                case EffectShapeSpreadType.PingPong:
                    properties.ShapeSpread_Spread = state.spread.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeSpread), frame));
                    properties.ShapeSpread_Speed = state.speed.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeSpreadSpeed), frame));
                    break;
                case EffectShapeSpreadType.Sine:
                default:
                    properties.ShapeSpread_Spread = EffectRules.ShapeSpread.Spread_Default;
                    properties.ShapeSpread_Speed = EffectRules.ShapeSpread.Speed_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpreadType,
                properties.ShapeSpread_Type != EffectRules.ShapeSpread.Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpread,
                HasDiff(properties.ShapeSpread_Spread, EffectRules.ShapeSpread.Spread_Default));
            properties.Mask.Set(EffectGameStatic.Index_ShapeSpreadSpeed,
                HasDiff(properties.ShapeSpread_Speed, EffectRules.ShapeSpread.Speed_Default));
        }
        
        private static void GetEffectColor(int frame, ref EffectProperties properties,
            ref EffectColorState state, in RandomSource src, ref ThemeMatrix themeMatrix)
        {
            properties.Color_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectColorType.Value:
                    properties.Color_A = state.colorA.GetColor4(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ColorA), frame), ref themeMatrix).ToColor();
                    properties.Color_B = EffectGameStatic.Color_B_Default;
                    properties.Color_Gradient = GradientState.Default;
                    properties.Color_BySpeedRange = EffectGameStatic.Color_BySpeedRange_Default;
                    break;
                case EffectColorType.GradientBySpeed:
                    properties.Color_A = EffectGameStatic.Color_A_Default;
                    properties.Color_B = EffectGameStatic.Color_B_Default;
                    properties.Color_Gradient = state.gradient;
                    properties.Color_BySpeedRange = state.speedRange.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ColorBySpeedRange), frame));
                    break;
                case EffectColorType.GradientOverLife:
                case EffectColorType.GradientRandom:
                    properties.Color_A = EffectGameStatic.Color_A_Default;
                    properties.Color_B = EffectGameStatic.Color_B_Default;
                    properties.Color_Gradient = state.gradient;
                    properties.Color_BySpeedRange = EffectGameStatic.Color_BySpeedRange_Default;
                    break;
                case EffectColorType.RandomUniform:
                case EffectColorType.RandomPerComponent:
                    properties.Color_A = state.colorA.GetColor4(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ColorA), frame), ref themeMatrix).ToColor();
                    properties.Color_B = state.colorB.GetColor4(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ColorB), frame), ref themeMatrix).ToColor();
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
                properties.Color_Type != EffectRules.Color.Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_ColorA,
                properties.Color_A != EffectGameStatic.Color_A_Default);
            properties.Mask.Set(EffectGameStatic.Index_ColorB,
                properties.Color_B != EffectGameStatic.Color_B_Default);
            properties.Mask.Set(EffectGameStatic.Index_Gradient,
                properties.Color_Gradient.Any()); // empty gradient is default
            properties.Mask.Set(EffectGameStatic.Index_ColorBySpeedRange,
                properties.Color_Type != EffectRules.Color.Type_Default);
        }
        
        private static void GetEffectScale(int frame, ref EffectProperties properties,
            ref EffectScaleState state, in RandomSource src)
        {
            properties.Scale_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectScaleType.Value:
                    properties.Scale_A = state.scaleA.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ScaleA), frame));
                    properties.Scale_B = EffectGameStatic.Scale_B_Default;
                    properties.Scale_CurveX = CurveState.Default;
                    properties.Scale_CurveY = CurveState.Default;
                    properties.Scale_BySpeedRange = EffectGameStatic.Scale_BySpeedRange_Default;
                    break;
                case EffectScaleType.CurvesOverLife:
                    properties.Scale_A = EffectGameStatic.Scale_A_Default;
                    properties.Scale_B = EffectGameStatic.Scale_B_Default;
                    properties.Scale_CurveX = state.curveX;
                    properties.Scale_CurveY = state.curveY;
                    properties.Scale_BySpeedRange = EffectGameStatic.Scale_BySpeedRange_Default;
                    break;
                case EffectScaleType.CurvesBySpeed:
                    properties.Scale_A = EffectGameStatic.Scale_A_Default;
                    properties.Scale_B = EffectGameStatic.Scale_B_Default;
                    properties.Scale_CurveX = state.curveX;
                    properties.Scale_CurveY = state.curveY;
                    properties.Scale_BySpeedRange = state.scaleA.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ScaleBySpeedRange), frame));
                    break;
                case EffectScaleType.RandomUniform:
                case EffectScaleType.RandomPerComponent:
                    properties.Scale_A = state.scaleA.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ScaleA), frame));
                    properties.Scale_B = state.scaleB.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ScaleB), frame));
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
                properties.Scale_Type != EffectRules.Scale.Type_Default);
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
            ref EffectAngleState state, in RandomSource src)
        {
            properties.Angle_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectAngleType.Value:
                    properties.Angle_A = state.angleA.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_AngleA), frame));
                    properties.Angle_B = EffectRules.Angle.B_Default;
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectGameStatic.Angle_BySpeedRange_Default;
                    break;
                case EffectAngleType.CurvesOverLife:
                    properties.Angle_A = EffectRules.Angle.A_Default;
                    properties.Angle_B = EffectRules.Angle.B_Default;
                    properties.Angle_Curve = state.curve;
                    properties.Angle_BySpeedRange = EffectGameStatic.Angle_BySpeedRange_Default;
                    break;
                case EffectAngleType.CurvesBySpeed:
                    properties.Angle_A = EffectRules.Angle.A_Default;
                    properties.Angle_B = EffectRules.Angle.B_Default;
                    properties.Angle_Curve = state.curve;
                    properties.Angle_BySpeedRange = state.speedRange.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_AngleBySpeedRange), frame));
                    break;
                case EffectAngleType.RandomUniform:
                case EffectAngleType.RandomPerComponent:
                    properties.Angle_A = state.angleA.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_AngleA), frame));
                    properties.Angle_B = state.angleB.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_AngleB), frame));
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectGameStatic.Angle_BySpeedRange_Default;
                    break;
                default:
                    properties.Angle_A = EffectRules.Angle.A_Default;
                    properties.Angle_B = EffectRules.Angle.B_Default;
                    properties.Angle_Curve = CurveState.Default;
                    properties.Angle_BySpeedRange = EffectGameStatic.Angle_BySpeedRange_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_AngleType,
                properties.Angle_Type != EffectRules.Angle.Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_AngleA,
                HasDiff(properties.Angle_A, EffectRules.Angle.A_Default));
            properties.Mask.Set(EffectGameStatic.Index_AngleB,
                HasDiff(properties.Angle_B, EffectRules.Angle.B_Default));
            properties.Mask.Set(EffectGameStatic.Index_AngleCurve,
                properties.Angle_Curve.Any()); // empty curve is default
            properties.Mask.Set(EffectGameStatic.Index_AngleBySpeedRange,
                properties.Angle_BySpeedRange != EffectGameStatic.Angle_BySpeedRange_Default);
        }
        
        private static bool HasDiff(float a, float b) => !BHMath.Approximately(a, b);
    }
}