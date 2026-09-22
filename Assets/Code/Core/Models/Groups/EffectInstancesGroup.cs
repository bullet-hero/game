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

        // Every write that touches States takes the curves group too, and that is the whole point
        // rather than an inconvenience: an effect's curves live in LevelState's CurvesGroup (managed,
        // because this group is handed to BuildInstancesJob and must stay unmanaged) while the rest of
        // it lives here, and a caller that could update one without the other would eventually forget.
        // Making it a parameter of these methods is what turns "keep the two in sync" from a rule into
        // something the signature enforces. Passing it by value is safe - all of its state is behind
        // references (see CurvesGroup's own header).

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
        
        // A preset authors its curves as Unity's own types (see EffectDataPresetScriptable) and its
        // serialized EffectState carries whatever curvesHash it was saved with - which is nothing,
        // for an asset made before the split. Converting here and re-stamping the hash is what keeps
        // a preset's version answering for its curves the same way a level effect's does. The
        // particle shape rides along for a related reason: a Guid needs SerializableGuid to survive
        // a Unity asset, and that is a managed class, so it is stored beside the state too.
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

        // A version is the state's CONTENT, hashed - not a count of how many times it was written.
        // A counter reads as equivalent until something re-applies the same data every frame: the
        // avatar's debug path (Services.Game/Services.GameEditor's OnLevelSimulated, #if DEBUG)
        // re-applies its authored init data and skin on every single frame, and a counter turns each
        // of those into a fresh edit, so GamePlayer's EffectsProvider Reinits the graph and replays
        // it from zero at frame rate - which collapses the avatar's walk trail to whatever fits in
        // one MaxScrubTime window. Content addressing makes re-applying identical data free.
        // A 32-bit collision would mean one edit reaching the graph only once the object leaves and
        // re-enters the frame; nothing is corrupted by it, and ForceRefreshAll repairs it.
        //
        // Two write paths on top of that, and the difference is not stylistic: the avatar's per-frame
        // pose (AvatarData.SetRun) genuinely differs every frame, so no hash would save it - it must
        // NOT touch the version at all, or the graph Reinits every frame and the avatar is left with
        // no particles. Those states reach the VisualEffect through EffectInstance.UpdateMask,
        // which is exactly what the inframe dirty mask exists for.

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