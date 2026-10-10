using System;
using System.Collections.Generic;
using BH.Core.Extensions;
using BH.Core.Models.Instances;
using BH.Core.Models.Scriptables;
using BH.Core.Models.States;
using BH.Core.Services.Registries;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using Unity.Collections;
using BH.Core.Utils;

namespace BH.Core.Models.Groups
{
    public struct EffectInstancesGroup : IDisposable
    {
        /// <summary> What GetStateVersion answers for an EffectId that isn't registered. </summary>
        public const uint NullVersion = 0u;

        public NativeHashMap<ObjectId, EffectInstance> Instances;
        public NativeHashMap<EffectId, EffectState> States;

        /// <summary> Content hash of the state behind each EffectId; a missing entry reads as
        /// NullVersion. </summary>
        public NativeHashMap<EffectId, uint> StateVersions;

        // Every write touching States takes the curves group too: making it a parameter turns "keep the two
        // in sync" from a rule into a signature. By value is safe - its state is behind references.

        public void AddGameDefined(IReadOnlyList<EffectDataPresetScriptable> effects, CurvesGroup curves)
        {
            foreach (var effect in effects)
                AddState(effect, curves);
        }
        public void AddUserDefined(LevelResources resources, TextureRegistry textureRegistry,
            CurvesGroup curves, int framerate)
        {
            foreach (var (effectId, effect) in resources.Effects)
                AddState(effectId, effect, textureRegistry, curves, framerate);
        }
        public void RemoveUserDefined(LevelResources resources, CurvesGroup curves)
        {
            foreach (var (effectId, _) in resources.Effects)
                RemoveState(effectId, curves);
        }
        public void Clear(CurvesGroup curves)
        {
            Instances.Clear();
            States.Clear();
            StateVersions.Clear();
            curves.Clear();
        }
        
        public void AddInstance(ObjectId objectId, EffectInstance effectInstance)
        {
            Instances.Add(objectId, effectInstance);
        }
        public void AddInstance(EffectObject effectObject)
        {
            var objectId = effectObject.ObjectId;
            var instance = EffectInstance.Get(effectObject.EffectId);
            Instances.Add(objectId, instance);
        }
        public void SetInstance(ObjectId objectId, EffectInstance effectInstance)
        {
            Instances[objectId] = effectInstance;
        }
        public void RemoveInstance(ObjectId objectId)
        {
            Instances.Remove(objectId);
        }
        
        // A preset authors curves as Unity types, and its saved EffectState has no curvesHash (older asset):
        // convert and re-stamp here. The particle shape rides along: a Guid needs SerializableGuid in an
        // asset.
        public void AddState(EffectDataPresetScriptable effectScriptable, CurvesGroup curves)
        {
            var effectId = effectScriptable.EffectId;
            var scaleX = effectScriptable.ScaleCurveX.ToCurveValue();
            var scaleY = effectScriptable.ScaleCurveY.ToCurveValue();
            var angle = effectScriptable.AngleCurve.ToCurveValue();
            var color = effectScriptable.ColorGradient.ToGradientValue();

            curves.Set(effectId, scaleX, scaleY, angle, color);

            var state = effectScriptable.State;
            state.curvesHash = CurvesGroup.GetContentHash(scaleX, scaleY, angle, color);
            state.core.particleShapeId = effectScriptable.ParticleShapeId;

            States.Add(effectId, state);
            StateVersions[effectId] = GetVersion(state);
        }
        public void AddState(EffectId effectId, EffectData effectData, TextureRegistry registry,
            CurvesGroup curves, int framerate)
        {
            curves.Set(effectId, effectData);

            var state = new EffectState(effectData, registry, framerate);
            States.Add(effectId, state);
            StateVersions[effectId] = GetVersion(state);
        }

        // The inframe path: the caller assembled the state itself and is responsible for having put
        // any curves into the registry and for state.curvesHash matching them - there is no
        // EffectData here to derive either from.
        public void AddState(EffectId effectId, EffectState effectState)
        {
            States.Add(effectId, effectState);
            StateVersions[effectId] = GetVersion(effectState);
        }

        // A version is the state's CONTENT, hashed, not a write count: a counter turns the avatar's per-frame
        // re-apply into an edit and the graph Reinits at frame rate. The avatar's pose must NOT touch it.

        /// <summary> Content write: an authored edit of the state. A changed version makes
        /// GamePlayer's EffectsProvider re-push the properties and replay the effect; rewriting
        /// identical content deliberately isn't an edit - see the note above. </summary>
        public void SetState(EffectId effectId, EffectState effectState)
        {
            States[effectId] = effectState;
            StateVersions[effectId] = GetVersion(effectState);
        }

        /// <summary> Per-frame write: the same state re-derived this frame (avatar pose and the
        /// like). Deliberately leaves the version alone - see the note above. </summary>
        public void SetStatePerFrame(EffectId effectId, EffectState effectState)
        {
            States[effectId] = effectState;
        }
        public void RemoveState(EffectId effectId, CurvesGroup curves)
        {
            States.Remove(effectId);
            StateVersions.Remove(effectId);
            curves.Remove(effectId);
        }

        /// <summary> Which state is behind an EffectId; NullVersion means it isn't registered. </summary>
        public uint GetStateVersion(EffectId effectId)
            => StateVersions.TryGetValue(effectId, out var version) ? version : NullVersion;

        /// <summary> Content hash of a state, never NullVersion - that value is taken. </summary>
        private static uint GetVersion(in EffectState effectState)
        {
            var hash = xxHash3.Hash64(in effectState);
            var version = hash.x ^ hash.y;
            return version == NullVersion ? 1u : version;
        }

        public EffectInstancesGroup(int instancesCapacity)
        {
            Instances = new NativeHashMap<ObjectId, EffectInstance>(instancesCapacity, Allocator.Persistent);
            States = new NativeHashMap<EffectId, EffectState>(instancesCapacity, Allocator.Persistent);
            StateVersions = new NativeHashMap<EffectId, uint>(instancesCapacity, Allocator.Persistent);
        }
        /// <summary> Reserves what one level's EFFECT objects will occupy; the EffectId-keyed maps
        /// are bounded by LevelRules and left alone, exactly as Shrink leaves them. </summary>
        public void EnsureCapacity(in LevelCapacityEstimate estimate)
        {
            RectInstancesGroup.EnsureMapCapacity(ref Instances, Instances.Count + estimate.Effects);
        }

        // States and StateVersions are keyed by EffectId - a level's declared effects, bounded by
        // LevelRules - so only the per-OBJECT map grows with the level and only it is trimmed.
        public void Shrink()
        {
            Instances.TrimExcess();
        }

        public void Dispose()
        {
            Instances.Dispose();
            States.Dispose();
            StateVersions.Dispose();
        }
    }
}