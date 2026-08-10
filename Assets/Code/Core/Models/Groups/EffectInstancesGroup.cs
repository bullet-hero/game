using System;
using System.Collections.Generic;
using BH.Core.Models.Instances;
using BH.Core.Models.Scriptables;
using BH.Core.Models.States;
using BH.Core.Services.Registries;
using BH.SDK.Models.Data;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using Unity.Collections;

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

        public void AddGameDefined(IReadOnlyList<EffectDataPresetScriptable> effects)
        {
            foreach (var effect in effects)
                AddState(effect);
        }
        public void AddUserDefined(LevelResources resources, TextureRegistry textureRegistry, int framerate)
        {
            foreach (var (effectId, effect) in resources.Effects)
                AddState(effectId, effect, textureRegistry, framerate);
        }
        public void RemoveUserDefined(LevelResources resources)
        {
            foreach (var (effectId, _) in resources.Effects)
                RemoveState(effectId);
        }
        public void Clear()
        {
            Instances.Clear();
            States.Clear();
            StateVersions.Clear();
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
        
        public void AddState(EffectDataPresetScriptable effectScriptable)
        {
            var state = effectScriptable.State;
            States.Add(effectScriptable.EffectId, state);
            StateVersions[effectScriptable.EffectId] = GetVersion(state);
        }
        public void AddState(EffectId effectId, EffectData effectData, TextureRegistry registry, int framerate)
        {
            var state = new EffectState(effectData, registry, framerate);
            States.Add(effectId, state);
            StateVersions[effectId] = GetVersion(state);
        }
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
        public void RemoveState(EffectId effectId)
        {
            States.Remove(effectId);
            StateVersions.Remove(effectId);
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
        public void Dispose()
        {
            Instances.Dispose();
            States.Dispose();
            StateVersions.Dispose();
        }
    }
}