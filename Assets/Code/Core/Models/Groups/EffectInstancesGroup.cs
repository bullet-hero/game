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
using BH.SDK.Models.Values;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct EffectInstancesGroup : IDisposable
    {
        public NativeHashMap<ObjectId, EffectInstance> Instances;
        public NativeHashMap<EffectId, EffectState> States;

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
        }
        public void AddState(EffectId effectId, EffectData effectData, TextureRegistry registry, int framerate)
        {
            var state = new EffectState(effectData, registry, framerate);
            States.Add(effectId, state);
        }
        public void AddState(EffectId effectId, EffectState effectState)
        {
            States.Add(effectId, effectState);
        }
        public void SetState(EffectId effectId, EffectState effectState)
        {
            States[effectId] = effectState;
        }
        public void RemoveState(EffectId effectId)
        {
            States.Remove(effectId);
        }

        public EffectInstancesGroup(int instancesCapacity)
        {
            Instances = new NativeHashMap<ObjectId, EffectInstance>(instancesCapacity, Allocator.Persistent);
            States = new NativeHashMap<EffectId, EffectState>(instancesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Instances.Dispose();
            States.Dispose();
        }
    }
}