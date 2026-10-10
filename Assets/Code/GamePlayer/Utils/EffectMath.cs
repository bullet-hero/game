using System;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.States;
using BH.Core.Services.Registries;
using BH.Core.Utils;
using BH.GamePlayer.Models.Effects;
using BH.SDK.Models.Enums.Effects;
using BH.SDK.Models.Primitives;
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
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class EffectMath
    {
        // A graph need not expose these properties (UniversalVFX does); writing into one that does not is an
        // error per call per frame. Ask through GetSupportedMask, not one property at a time.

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
                EffectPropertyType.Mesh => effect.HasMesh(id),
                _ => false,
            };
        }

        // Exposure is a property of the ASSET, which changes only when visualEffectAsset is assigned, so it
        // is asked once per asset and the masks are intersected. EffectsProvider owns the cache.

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
        public static void SetEffect(this VisualEffect effect, ref EffectProperties properties,
            EffectId effectId, int propertyIndex, TextureRegistry registry, ShapeMeshRegistry meshes,
            CurvesGroup curves)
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
                // A texture RESETS rather than substitutes: the graph multiplies its base colour map into
                // colour AND alpha, so a stale texture tints every authored colour. Reset restores the
                // graph's white map.
                case EffectPropertyType.Texture:
                {
                    var textureId = EffectProperties.GetData<TextureResourceId>(ref properties, propertyIndex);
                    if (registry.TryGetTexture(textureId, out var texture))
                        effect.SetTexture(userProperty.ShaderID, texture);
                    else
                        effect.ResetOverride(userProperty.ShaderID);
                    break;
                }
                // The mesh does NOT reset: the graph's default IS the quad. No mesh draws nothing, as on the
                // object path (the quad stays reachable as ShapeId.Square.Fill); SetMesh THROWS on null, so
                // "nothing" is a real empty mesh.
                case EffectPropertyType.Mesh:
                {
                    var shapeId = EffectProperties.GetData<ShapeId>(ref properties, propertyIndex);
                    effect.SetMesh(userProperty.ShaderID,
                        meshes.TryGetMesh(shapeId, out var mesh) ? mesh : meshes.EmptyMesh);
                    break;
                }
                // A curve or gradient is CONTENT keyed by EffectId: the registry's object goes in as is. A
                // missing one is ordinary and leaves the graph's own default in place.
                case EffectPropertyType.Curve:
                {
                    if (curves.TryGetCurve(effectId, propertyIndex, out var curve))
                        effect.SetAnimationCurve(userProperty.ShaderID, curve);
                    break;
                }
                case EffectPropertyType.Gradient:
                {
                    if (curves.TryGetGradient(effectId, out var gradient))
                        effect.SetGradient(userProperty.ShaderID, gradient);
                    break;
                }
                case EffectPropertyType.None:
                default:
                    throw new ArgumentOutOfRangeException();
            }
            
            // Unsupported stuff, just don't have this types in UniversalVFX
            
        }

        // Curves and gradients are the registry's objects, shared by every slot playing that effect: there is
        // nothing to return on reset.

        /// <summary> Drops one property's override. Pass false for a property the graph currently on
        /// this effect does not expose. </summary>
        public static void ResetEffect(this VisualEffect effect, int propertyIndex, bool resetOverride = true)
        {
            if (!resetOverride) return;
            effect.ResetOverride(EffectGameStatic.UserProperties[propertyIndex].ShaderID);
        }

        // An effect state carries no keyframes, so its random values are drawn at no frame, and the playhead
        // is NOT a substitute: the roll would then depend on which frame the author edited on. Same as
        // TextComposeJob.

        /// <summary> The frame every effect property's random draw is addressed at, which is NO frame:
        /// FrameRules.NoFrame sits below every real one, so nothing on the timeline can collide with
        /// it. Matches EffectControlData.RandomSeed, which keys the graph seed the same way. </summary>
        private const int RandomFrame = FrameRules.NoFrame;

        public static void GetEffect(ref EffectState effectState,
            in RandomSource src, ref ThemeMatrix themeMatrix, out EffectProperties properties)
        {
            properties = new EffectProperties();
            
            GetEffectCore(ref properties, ref effectState.core, src);
            GetEffectForces(ref properties, ref effectState.forces, src);
            
            GetEffectShape(ref properties, ref effectState.shape, src);
            GetEffectShapeSpread(ref properties, ref effectState.shape.spread, src);
            
            GetEffectColor(ref properties, ref effectState.color, src, ref themeMatrix);
            GetEffectScale(ref properties, ref effectState.scale, src);
            GetEffectAngle(ref properties, ref effectState.angle, src);
        }

        private static void GetEffectCore(ref EffectProperties properties,
            ref EffectCoreState state, in RandomSource src)
        {
            properties.Core_Render = state.render;
            properties.Core_Loop = state.loop;
            properties.Core_IsLocal = state.isLocal;
            properties.Core_ParticleCount = state.particleCount;
            properties.Core_LifetimeBounds = state.lifetimeBounds.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LifetimeBounds), RandomFrame));
            properties.Core_ParticlePivot = state.particlePivot.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_Pivot), RandomFrame));
            properties.Core_TextureResourceId = state.textureResourceId;
            properties.Core_ParticleTextureUV = state.textureResourceUV;
            properties.Core_ParticleShapeId = state.particleShapeId;
            
            // IsLocal picks WHICH graph runs (world or local asset); a parameter of that name is wired to
            // nothing. Render feeds `alive` (pushed false it killed an Adreno 618), so EffectsProvider
            // disables the slot. Loop is still pushed: see EFFECTS_HISTORY.md, Open risks.
            
            // Render and IsLocal are NOT graph properties and must never enter the override mask
            properties.Mask.Set(EffectGameStatic.Index_Loop,
                properties.Core_Loop != EffectRules.Core.Loop_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleCount,
                properties.Core_ParticleCount != EffectRules.Core.ParticleCount_Default);
            properties.Mask.Set(EffectGameStatic.Index_LifetimeBounds,
                properties.Core_LifetimeBounds != EffectDefaults.Core_LifetimeBounds_Default);
            properties.Mask.Set(EffectGameStatic.Index_Pivot,
                properties.Core_ParticlePivot != EffectDefaults.Core_Pivot_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleTexture,
                properties.Core_TextureResourceId != EffectRules.Core.TextureResourceId_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleTextureUV,
                properties.Core_ParticleTextureUV != EffectDefaults.Core_ParticleTextureUV_Default);

            // Both defaults push nothing, resting on the graph's own neutral default (white base map, the
            // quad). That map is Assets/Art/VisualEffects/Bit.psd, named by no code: moving it without its
            // .meta silently breaks untextured effects (EffectGraphDefaultTextureTests).
            properties.Mask.Set(EffectGameStatic.Index_ParticleMesh,
                properties.Core_ParticleShapeId != EffectRules.Core.ParticleShapeId_Default);
        }
        
        private static void GetEffectForces(ref EffectProperties properties,
            ref EffectForcesState state, in RandomSource src)
        {
            properties.Forces_StartGravityMin = state.startGravityMin.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartGravityMin), RandomFrame));
            properties.Forces_StartGravityMax = state.startGravityMax.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartGravityMax), RandomFrame));
            properties.Forces_StartVelocityMin = state.startVelocityMin.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartVelocityMin), RandomFrame));
            properties.Forces_StartVelocityMax = state.startVelocityMax.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartVelocityMax), RandomFrame));
            properties.Forces_StartAngularVelocityMin = state.startAngularVelocityMin.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartAngularVelocityMin), RandomFrame));
            properties.Forces_StartAngularVelocityMax = state.startAngularVelocityMax.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_StartAngularVelocityMax), RandomFrame));
            properties.Forces_OrbitalVelocity = state.orbitalVelocity.GetFloat3(src.Key(RandomTracks.Effect(EffectGameStatic.Index_OrbitalVelocity), RandomFrame));
            properties.Forces_LinearVelocity = state.linearVelocity.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LinearVelocity), RandomFrame));
            properties.Forces_OrbitalCenterOffset = state.orbitalCenterOffset.GetFloat3(src.Key(RandomTracks.Effect(EffectGameStatic.Index_OrbitalCenterOffset), RandomFrame));
            properties.Forces_VelocitySpeed = state.velocitySpeed.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_VelocitySpeed), RandomFrame));
            properties.Forces_LinearForce = state.linearForce.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LinearForce), RandomFrame));
            
            properties.Mask.Set(EffectGameStatic.Index_StartGravityMin,
                HasDiff(properties.Forces_StartGravityMin, EffectRules.Forces.StartGravityMin_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartGravityMax,
                HasDiff(properties.Forces_StartGravityMax, EffectRules.Forces.StartGravityMax_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartVelocityMin,
                properties.Forces_StartVelocityMin != EffectDefaults.Forces_StartVelocityMin_Default);
            properties.Mask.Set(EffectGameStatic.Index_StartVelocityMax,
                properties.Forces_StartVelocityMax != EffectDefaults.Forces_StartVelocityMax_Default);
            properties.Mask.Set(EffectGameStatic.Index_StartAngularVelocityMin,
                HasDiff(properties.Forces_StartAngularVelocityMin, EffectRules.Forces.StartAngularVelocityMin_Default));
            properties.Mask.Set(EffectGameStatic.Index_StartAngularVelocityMax,
                HasDiff(properties.Forces_StartAngularVelocityMax, EffectRules.Forces.StartAngularVelocityMax_Default));
            properties.Mask.Set(EffectGameStatic.Index_OrbitalVelocity,
                properties.Forces_OrbitalVelocity != EffectDefaults.Forces_OrbitalVelocity_Default);
            properties.Mask.Set(EffectGameStatic.Index_LinearVelocity,
                properties.Forces_LinearVelocity != EffectDefaults.Forces_LinearVelocity_Default);
            properties.Mask.Set(EffectGameStatic.Index_OrbitalCenterOffset,
                properties.Forces_OrbitalCenterOffset != EffectDefaults.Forces_OrbitalCenterOffset_Default);
            properties.Mask.Set(EffectGameStatic.Index_VelocitySpeed,
                HasDiff(properties.Forces_VelocitySpeed, EffectRules.Forces.VelocitySpeed_Default));
            properties.Mask.Set(EffectGameStatic.Index_LinearForce,
                properties.Forces_LinearForce != EffectDefaults.Forces_LinearForce_Default);
        }
        
        private static void GetEffectShape(ref EffectProperties properties,
            ref EffectShapeState state, in RandomSource src)
        {
            properties.Shape_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectShapeType.Circle:
                    properties.Shape_CircleRadius = state.value1.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_CircleRadius), RandomFrame));
                    properties.Shape_Arc = state.arc.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeArc), RandomFrame));
                    properties.Shape_CircleThickness = state.value2.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_CircleThickness), RandomFrame));
                    properties.Shape_LineStart = EffectDefaults.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectDefaults.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectDefaults.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_Height = state.height.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeHeight), RandomFrame));
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Line:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = EffectRules.Shape.Arc_Default;
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = state.vector1.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LineStart), RandomFrame));
                    properties.Shape_LineEnd = state.vector2.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_LineEnd), RandomFrame));
                    properties.Shape_BoxSize = EffectDefaults.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_Height = EffectDefaults.Shape_Height_Default;
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Cone:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = state.arc.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeArc), RandomFrame));
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = EffectDefaults.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectDefaults.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectDefaults.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = state.value2.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ConeBaseRadius), RandomFrame));
                    properties.Shape_ConeTopRadius = state.value1.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ConeTopRadius), RandomFrame));
                    properties.Shape_Height = state.height.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeHeight), RandomFrame));
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Torus:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = state.arc.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeArc), RandomFrame));
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = EffectDefaults.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectDefaults.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectDefaults.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_Height = EffectDefaults.Shape_Height_Default;
                    properties.Shape_TorusRadiusMinor = state.value1.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_TorusRadiusMinor), RandomFrame));
                    properties.Shape_TorusRadiusMajor = state.value2.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_TorusRadiusMajor), RandomFrame));
                    break;
                case EffectShapeType.Rectangle:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = EffectRules.Shape.Arc_Default;
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = EffectDefaults.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectDefaults.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = state.vector1.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_BoxSize), RandomFrame));
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_Height = EffectDefaults.Shape_Height_Default;
                    properties.Shape_TorusRadiusMinor = EffectRules.Shape.TorusRadiusMinor_Default;
                    properties.Shape_TorusRadiusMajor = EffectRules.Shape.TorusRadiusMajor_Default;
                    break;
                case EffectShapeType.Point:
                default:
                    properties.Shape_CircleRadius = EffectRules.Shape.CircleRadius_Default;
                    properties.Shape_Arc = EffectRules.Shape.Arc_Default;
                    properties.Shape_CircleThickness = EffectRules.Shape.CircleThickness_Default;
                    properties.Shape_LineStart = EffectDefaults.Shape_LineStart_Default;
                    properties.Shape_LineEnd = EffectDefaults.Shape_LineEnd_Default;
                    properties.Shape_BoxSize = EffectDefaults.Shape_BoxSize_Default;
                    properties.Shape_ConeBaseRadius = EffectRules.Shape.ConeBaseRadius_Default;
                    properties.Shape_ConeTopRadius = EffectRules.Shape.ConeTopRadius_Default;
                    properties.Shape_Height = EffectDefaults.Shape_Height_Default;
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
                properties.Shape_LineStart != EffectDefaults.Shape_LineStart_Default);
            properties.Mask.Set(EffectGameStatic.Index_LineEnd,
                properties.Shape_LineEnd != EffectDefaults.Shape_LineEnd_Default);
            properties.Mask.Set(EffectGameStatic.Index_BoxSize,
                properties.Shape_BoxSize != EffectDefaults.Shape_BoxSize_Default);
            properties.Mask.Set(EffectGameStatic.Index_ConeBaseRadius,
                HasDiff(properties.Shape_ConeBaseRadius, EffectRules.Shape.ConeBaseRadius_Default));
            properties.Mask.Set(EffectGameStatic.Index_ConeTopRadius,
                HasDiff(properties.Shape_ConeTopRadius, EffectRules.Shape.ConeTopRadius_Default));
            properties.Mask.Set(EffectGameStatic.Index_ShapeHeight,
                HasDiff(properties.Shape_Height, EffectDefaults.Shape_Height_Default));
            properties.Mask.Set(EffectGameStatic.Index_TorusRadiusMinor,
                HasDiff(properties.Shape_TorusRadiusMinor, EffectRules.Shape.TorusRadiusMinor_Default));
            properties.Mask.Set(EffectGameStatic.Index_TorusRadiusMajor,
                HasDiff(properties.Shape_TorusRadiusMajor, EffectRules.Shape.TorusRadiusMajor_Default));
        }
        
        private static void GetEffectShapeSpread(ref EffectProperties properties,
            ref EffectShapeSpreadState state, in RandomSource src)
        {
            properties.ShapeSpread_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectShapeSpreadType.Random:
                    properties.ShapeSpread_Spread = state.spread.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeSpread), RandomFrame));
                    properties.ShapeSpread_Speed = EffectRules.ShapeSpread.Speed_Default;
                    break;
                case EffectShapeSpreadType.Loop:
                case EffectShapeSpreadType.PingPong:
                    properties.ShapeSpread_Spread = state.spread.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeSpread), RandomFrame));
                    properties.ShapeSpread_Speed = state.speed.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ShapeSpreadSpeed), RandomFrame));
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
        
        private static void GetEffectColor(ref EffectProperties properties,
            ref EffectColorState state, in RandomSource src, ref ThemeMatrix themeMatrix)
        {
            properties.Color_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectColorType.Value:
                    properties.Color_A = state.colorA.GetColor4(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ColorA), RandomFrame), ref themeMatrix).ToColor();
                    properties.Color_B = EffectDefaults.Color_B_Default;
                    properties.Color_BySpeedRange = EffectDefaults.Color_BySpeedRange_Default;
                    break;
                case EffectColorType.GradientBySpeed:
                    properties.Color_A = EffectDefaults.Color_A_Default;
                    properties.Color_B = EffectDefaults.Color_B_Default;
                    properties.Color_BySpeedRange = state.speedRange.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ColorBySpeedRange), RandomFrame));
                    break;
                case EffectColorType.GradientOverLife:
                case EffectColorType.GradientRandom:
                    properties.Color_A = EffectDefaults.Color_A_Default;
                    properties.Color_B = EffectDefaults.Color_B_Default;
                    properties.Color_BySpeedRange = EffectDefaults.Color_BySpeedRange_Default;
                    break;
                case EffectColorType.RandomUniform:
                case EffectColorType.RandomPerComponent:
                    properties.Color_A = state.colorA.GetColor4(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ColorA), RandomFrame), ref themeMatrix).ToColor();
                    properties.Color_B = state.colorB.GetColor4(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ColorB), RandomFrame), ref themeMatrix).ToColor();
                    properties.Color_BySpeedRange = EffectDefaults.Color_BySpeedRange_Default;
                    break;
                default:
                    properties.Color_A = EffectDefaults.Color_A_Default;
                    properties.Color_B = EffectDefaults.Color_B_Default;
                    properties.Color_BySpeedRange = EffectDefaults.Color_BySpeedRange_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ColorType,
                properties.Color_Type != EffectRules.Color.Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_ColorA,
                properties.Color_A != EffectDefaults.Color_A_Default);
            properties.Mask.Set(EffectGameStatic.Index_ColorB,
                properties.Color_B != EffectDefaults.Color_B_Default);
            // The bit is set from the TYPE, not the content: the gradient lives in CurvesGroup, and the SDK
            // requires at least two stops, so a gradient type with no stops is invalid data.
            properties.Mask.Set(EffectGameStatic.Index_Gradient,
                state.type is EffectColorType.GradientOverLife or EffectColorType.GradientBySpeed
                    or EffectColorType.GradientRandom);
            properties.Mask.Set(EffectGameStatic.Index_ColorBySpeedRange,
                properties.Color_Type != EffectRules.Color.Type_Default);
        }
        
        private static void GetEffectScale(ref EffectProperties properties,
            ref EffectScaleState state, in RandomSource src)
        {
            properties.Scale_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectScaleType.Value:
                    properties.Scale_A = state.scaleA.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ScaleA), RandomFrame));
                    properties.Scale_B = EffectDefaults.Scale_B_Default;
                    properties.Scale_BySpeedRange = EffectDefaults.Scale_BySpeedRange_Default;
                    break;
                case EffectScaleType.CurvesOverLife:
                    properties.Scale_A = EffectDefaults.Scale_A_Default;
                    properties.Scale_B = EffectDefaults.Scale_B_Default;
                    properties.Scale_BySpeedRange = EffectDefaults.Scale_BySpeedRange_Default;
                    break;
                case EffectScaleType.CurvesBySpeed:
                    properties.Scale_A = EffectDefaults.Scale_A_Default;
                    properties.Scale_B = EffectDefaults.Scale_B_Default;
                    properties.Scale_BySpeedRange = state.scaleA.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ScaleBySpeedRange), RandomFrame));
                    break;
                case EffectScaleType.RandomUniform:
                case EffectScaleType.RandomPerComponent:
                    properties.Scale_A = state.scaleA.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ScaleA), RandomFrame));
                    properties.Scale_B = state.scaleB.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_ScaleB), RandomFrame));
                    properties.Scale_BySpeedRange = EffectDefaults.Scale_BySpeedRange_Default;
                    break;
                default:
                    properties.Scale_A = EffectDefaults.Scale_A_Default;
                    properties.Scale_B = EffectDefaults.Scale_B_Default;
                    properties.Scale_BySpeedRange = EffectDefaults.Scale_BySpeedRange_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_ScaleType,
                properties.Scale_Type != EffectRules.Scale.Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_ScaleA,
                properties.Scale_A != EffectDefaults.Scale_A_Default);
            properties.Mask.Set(EffectGameStatic.Index_ScaleB,
                properties.Scale_B != EffectDefaults.Scale_B_Default);
            // Set from the TYPE - see the note in GetEffectColor.
            var scaleHasCurves = state.type is EffectScaleType.CurvesOverLife or EffectScaleType.CurvesBySpeed;
            properties.Mask.Set(EffectGameStatic.Index_ScaleCurveX, scaleHasCurves);
            properties.Mask.Set(EffectGameStatic.Index_ScaleCurveY, scaleHasCurves);
            properties.Mask.Set(EffectGameStatic.Index_ScaleBySpeedRange,
                properties.Scale_BySpeedRange != EffectDefaults.Scale_BySpeedRange_Default);
        }
        
        private static void GetEffectAngle(ref EffectProperties properties,
            ref EffectAngleState state, in RandomSource src)
        {
            properties.Angle_Type = (byte)state.type;
            switch (state.type)
            {
                case EffectAngleType.Value:
                    properties.Angle_A = state.angleA.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_AngleA), RandomFrame));
                    properties.Angle_B = EffectRules.Angle.B_Default;
                    properties.Angle_BySpeedRange = EffectDefaults.Angle_BySpeedRange_Default;
                    break;
                case EffectAngleType.CurvesOverLife:
                    properties.Angle_A = EffectRules.Angle.A_Default;
                    properties.Angle_B = EffectRules.Angle.B_Default;
                    properties.Angle_BySpeedRange = EffectDefaults.Angle_BySpeedRange_Default;
                    break;
                case EffectAngleType.CurvesBySpeed:
                    properties.Angle_A = EffectRules.Angle.A_Default;
                    properties.Angle_B = EffectRules.Angle.B_Default;
                    properties.Angle_BySpeedRange = state.speedRange.GetFloat2(src.Key(RandomTracks.Effect(EffectGameStatic.Index_AngleBySpeedRange), RandomFrame));
                    break;
                case EffectAngleType.RandomUniform:
                case EffectAngleType.RandomPerComponent:
                    properties.Angle_A = state.angleA.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_AngleA), RandomFrame));
                    properties.Angle_B = state.angleB.GetFloat(src.Key(RandomTracks.Effect(EffectGameStatic.Index_AngleB), RandomFrame));
                    properties.Angle_BySpeedRange = EffectDefaults.Angle_BySpeedRange_Default;
                    break;
                default:
                    properties.Angle_A = EffectRules.Angle.A_Default;
                    properties.Angle_B = EffectRules.Angle.B_Default;
                    properties.Angle_BySpeedRange = EffectDefaults.Angle_BySpeedRange_Default;
                    break;
            }
            
            properties.Mask.Set(EffectGameStatic.Index_AngleType,
                properties.Angle_Type != EffectRules.Angle.Type_Default);
            properties.Mask.Set(EffectGameStatic.Index_AngleA,
                HasDiff(properties.Angle_A, EffectRules.Angle.A_Default));
            properties.Mask.Set(EffectGameStatic.Index_AngleB,
                HasDiff(properties.Angle_B, EffectRules.Angle.B_Default));
            // Set from the TYPE - see the note in GetEffectColor.
            properties.Mask.Set(EffectGameStatic.Index_AngleCurve,
                state.type is EffectAngleType.CurvesOverLife or EffectAngleType.CurvesBySpeed);
            properties.Mask.Set(EffectGameStatic.Index_AngleBySpeedRange,
                properties.Angle_BySpeedRange != EffectDefaults.Angle_BySpeedRange_Default);
        }
        
        private static bool HasDiff(float a, float b) => !BHMath.Approximately(a, b);
    }
}