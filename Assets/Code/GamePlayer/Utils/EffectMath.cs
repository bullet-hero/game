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
                EffectPropertyType.Mesh => effect.HasMesh(id),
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
                // A texture RESETS rather than substitutes, and that is the difference from the curve
                // and gradient cases below: leaving a stale GPU resource bound is not harmless here.
                // The graph multiplies its base colour map into colour AND alpha, so a slot still
                // holding the previous occupant's texture tints every colour authored on this
                // effect. Resetting hands the slot back to the graph's own white map, which is
                // exactly what "no texture" means. Naming that default on our side too (a white
                // texture on GameResources) only created a second place for it to be wrong.
                case EffectPropertyType.Texture:
                {
                    var textureId = EffectProperties.GetData<TextureResourceId>(ref properties, propertyIndex);
                    if (registry.TryGetTexture(textureId, out var texture))
                        effect.SetTexture(userProperty.ShaderID, texture);
                    else
                        effect.ResetOverride(userProperty.ShaderID);
                    break;
                }
                // The mesh does NOT reset, and the asymmetry with the texture above is the whole
                // point: the graph's own default IS the quad, so handing the slot back would draw a
                // quad for an author who asked for nothing. A shape resolving to no mesh - Null, or
                // an id this level never registered - draws nothing instead, the same verdict the
                // object path reaches through MeshIds[i] == 0 (Core's ShapeMeshRegistry substitutes
                // no quad either). The quad stays reachable as an ordinary authored value,
                // ShapeId.Square.Fill, which is also this field's default.
                //
                // "Nothing" is a real mesh rather than null because SetMesh THROWS
                // ArgumentNullException on null - see ShapeMeshRegistry.EmptyMesh for what it is and
                // why it is shaped that way.
                case EffectPropertyType.Mesh:
                {
                    var shapeId = EffectProperties.GetData<ShapeId>(ref properties, propertyIndex);
                    effect.SetMesh(userProperty.ShaderID,
                        meshes.TryGetMesh(shapeId, out var mesh) ? mesh : meshes.EmptyMesh);
                    break;
                }
                // A curve or a gradient is CONTENT keyed by EffectId, not per-slot data - it is the
                // registry's object that goes in, no conversion and no pooling. A missing one is
                // ordinary: the mask says the effect is of a curve type, and an effect whose curve
                // failed to resolve simply leaves the graph's own default in place.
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
            
            // else if (userProperty.PropertyType == typeof(Matrix4x4))
            // {
                // var value = EffectProperties.GetData<Matrix4x4>(ref properties, propertyIndex);
                // effect.SetMatrix4x4(userProperty.ShaderID, value);
            // }
            // else if (userProperty.PropertyType == typeof(SkinnedMeshRenderer))
            // { effect.SetSkinnedMeshRenderer(userProperty.ShaderID, value); }
            // else if (userProperty.PropertyType == typeof(GraphicsBuffer))
            // { effect.SetGraphicsBuffer(userProperty.ShaderID, value); }
        }

        // Curves and gradients used to be pooled AnimationCurve/Gradient instances materialized per
        // slot out of unmanaged state, so a reset had to hand them back. They are the registry's own
        // objects now, shared by every slot playing that effect and owned for as long as the effect
        // is registered - there is nothing here to return.

        /// <summary> Drops one property's override. Pass false for a property the graph currently on
        /// this effect does not expose. </summary>
        public static void ResetEffect(this VisualEffect effect, int propertyIndex, bool resetOverride = true)
        {
            if (!resetOverride) return;
            effect.ResetOverride(EffectGameStatic.UserProperties[propertyIndex].ShaderID);
        }

        // An effect state carries no keyframes, so there is no keyframe frame to draw its random
        // values at - and the playhead is NOT a substitute. These properties reach the graph only
        // when the slot re-pushes them (an identity change or a moved StateVersion), so keying them
        // on the current frame made the value that actually plays a property of WHICH FRAME the
        // author happened to edit on: the same effect resolved differently after every edit, and the
        // roll could not be reproduced by reproducing the layout, which is the whole contract (see
        // Core's CLAUDE.md, "Determinism"). It is the same reason TextComposeJob keys its per-
        // character draws at no frame either. Constant here, and deliberately not a parameter - a
        // caller with a frame in hand would pass it.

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
                properties.Core_LifetimeBounds != EffectDefaults.Core_LifetimeBounds_Default);
            properties.Mask.Set(EffectGameStatic.Index_Pivot,
                properties.Core_ParticlePivot != EffectDefaults.Core_Pivot_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleTexture,
                properties.Core_TextureResourceId != EffectRules.Core.TextureResourceId_Default);
            properties.Mask.Set(EffectGameStatic.Index_ParticleTextureUV,
                properties.Core_ParticleTextureUV != EffectDefaults.Core_ParticleTextureUV_Default);

            // Both defaults push nothing, like every value above them, and both therefore rest on
            // the GRAPH's own default for that slot being the neutral one: a white base colour map
            // (the graph multiplies it into colour AND alpha, so anything darker tints every colour
            // authored on the effect) and the quad. A pool slot that previously played a textured
            // effect does not leak into an untextured one - EffectsProvider.ResetOverrides drops
            // exactly the bits that left the mask, which restores the graph's default rather than
            // leaving the last value bound.
            //
            // That white map is a real asset - Assets/Art/VisualEffects/Bit.psd, a 1x1 opaque
            // white texture both graphs point at and nothing in code names. Deleting or moving
            // it without its .meta breaks every untextured effect at once and reports NOTHING:
            // a dangling reference in a .vfx reads back as null, and a null texture slot is not
            // an error. It sat under Assets/Art/Sprites/UI/ once and went down with that folder
            // in a UI icon rework. GamePlayer.Tests' EffectGraphDefaultTextureTests catches it.
            //
            // Null is NOT the default here and is not silence either - it is the authored "draw no
            // particles at all", so it leaves the mask set and SetEffect pushes a null mesh. Reading
            // it as "unset" is what used to make the picker's None indistinguishable from the quad.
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
            // The bit is set from the TYPE, not from the content: the gradient itself no longer
            // passes through here (it lives in CurvesGroup), and the type is the same
            // answer - these are exactly the branches that carry one, and the SDK requires at least
            // two stops, so a gradient type with no stops is invalid data rather than a live case.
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