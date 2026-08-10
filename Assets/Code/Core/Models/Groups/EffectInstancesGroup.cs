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
        public NativeHashMap<ObjectId, EffectInstance> Instances;
        public NativeHashMap<EffectId, EffectState> States;
        
        /// <summary> Bumped on every state write; a missing entry reads as 0, which is what an
        /// unregistered EffectId resolves to. </summary>
        public NativeHashMap<EffectId, uint> StateVersions;
        private NativeReference<uint> _versionCounter;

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
            States.Add(effectScriptable.EffectId, effectScriptable.State);
            StateVersions[effectScriptable.EffectId] = NextVersion();
        }
        public void AddState(EffectId effectId, EffectData effectData, TextureRegistry registry, int framerate)
        {
            var state = new EffectState(effectData, registry, framerate);
            States.Add(effectId, state);
            StateVersions[effectId] = NextVersion();
        }
        public void AddState(EffectId effectId, EffectState effectState)
        {
            States.Add(effectId, effectState);
            StateVersions[effectId] = NextVersion();
        }

        // Two write paths on purpose, and the difference is not stylistic: a version bump means
        // "the content changed, replay the effect from its start", so anything that rewrites a
        // state every frame (the avatar's per-frame pose, AvatarData.SetRun) must NOT bump it -
        // that would Reinit the graph on every single frame and leave the avatar with no particles
        // at all. Those states already reach the VisualEffect through EffectInstance.UpdateMask,
        // which is exactly what the inframe dirty mask exists for.

        /// <summary> Content write: an authored edit of the state. Bumps the version, so
        /// GamePlayer's EffectsProvider re-pushes the properties and replays the effect. </summary>
        public void SetState(EffectId effectId, EffectState effectState)
        {
            States[effectId] = effectState;
            StateVersions[effectId] = NextVersion();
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

        /// <summary> Which write a state is from; 0 means it isn't registered. </summary>
        public uint GetStateVersion(EffectId effectId)
            => StateVersions.TryGetValue(effectId, out var version) ? version : 0u;

        private uint NextVersion()
        {
            _versionCounter.Value++;
            return _versionCounter.Value;
        }

        public EffectInstancesGroup(int instancesCapacity)
        {
            Instances = new NativeHashMap<ObjectId, EffectInstance>(instancesCapacity, Allocator.Persistent);
            States = new NativeHashMap<EffectId, EffectState>(instancesCapacity, Allocator.Persistent);
            StateVersions = new NativeHashMap<EffectId, uint>(instancesCapacity, Allocator.Persistent);
            _versionCounter = new NativeReference<uint>(Allocator.Persistent);
        }
        public void Dispose()
        {
            Instances.Dispose();
            States.Dispose();
            StateVersions.Dispose();
            _versionCounter.Dispose();
        }
    }
}