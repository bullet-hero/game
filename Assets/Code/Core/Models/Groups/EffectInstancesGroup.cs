using System;
using BH.Core.Models.Instances;
using BH.Core.Models.States;
using BH.Core.Services.Registries;
using BH.SDK.Models.Objects;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct EffectInstancesGroup : IDisposable
    {
        public NativeHashMap<int, EffectInstance> EffectInstances;
        public NativeHashMap<int, FixedBitArray64> EffectUpdateMasks;
        
        public NativeHashMap<int, EffectConfigState> EffectConfigStates;
        public NativeHashMap<int, EffectCoreState> EffectCoreStates;
        public NativeHashMap<int, EffectForcesState> EffectForcesStates;
        public NativeHashMap<int, EffectShapeState> EffectShapeStates;
        public NativeHashMap<int, EffectAngleState> EffectAngleStates;
        public NativeHashMap<int, EffectScaleState> EffectScaleStates;
        public NativeHashMap<int, EffectColorState> EffectColorStates;

        public void Add(EffectObject effectObject, TextureRegistry registry, int framerate)
        {
            var objectId = effectObject.ObjectId;
            var instance = EffectInstance.Default;
            var updateMask = FixedBitArray64.ConstNone;
            
            var config = new EffectConfigState(effectObject, framerate);
            var core = new EffectCoreState(effectObject.Core, registry, framerate);
            var forces = new EffectForcesState(effectObject.Forces);
            var shape = new EffectShapeState(effectObject.EffectShape);
            var angle = new EffectAngleState(effectObject.EffectAngle);
            var scale = new EffectScaleState(effectObject.EffectScale);
            var color = new EffectColorState(effectObject.EffectColor);
            
            EffectInstances.Add(objectId, instance);
            EffectUpdateMasks.Add(objectId, updateMask);
            
            EffectConfigStates.Add(objectId, config);
            EffectCoreStates.Add(objectId, core);
            EffectForcesStates.Add(objectId, forces);
            EffectShapeStates.Add(objectId, shape);
            EffectAngleStates.Add(objectId, angle);
            EffectScaleStates.Add(objectId, scale);
            EffectColorStates.Add(objectId, color);
        }
        public void AddInframe(int objectId, EffectInstance effectInstance, FixedBitArray64 dirtyMask, EffectState effectState)
        {
            EffectInstances.Add(objectId, effectInstance);
            EffectUpdateMasks.Add(objectId, dirtyMask);
            
            EffectConfigStates.Add(objectId, effectState.config);
            EffectCoreStates.Add(objectId, effectState.core);
            EffectForcesStates.Add(objectId, effectState.forces);
            EffectShapeStates.Add(objectId, effectState.shape);
            EffectAngleStates.Add(objectId, effectState.angle);
            EffectScaleStates.Add(objectId, effectState.scale);
            EffectColorStates.Add(objectId, effectState.color);
        }
        public void Remove(int objectId)
        {
            EffectInstances.Remove(objectId);
            EffectUpdateMasks.Remove(objectId);
            
            EffectConfigStates.Remove(objectId);
            EffectCoreStates.Remove(objectId);
            EffectForcesStates.Remove(objectId);
            EffectShapeStates.Remove(objectId);
            EffectAngleStates.Remove(objectId);
            EffectScaleStates.Remove(objectId);
            EffectColorStates.Remove(objectId);
        }
        
        public void SetDefault(int objectId, EffectInstance instance, FixedBitArray64 updateMask,
            EffectConfigState config, EffectCoreState core, EffectForcesState forces,
            EffectShapeState shape, EffectAngleState angle, EffectScaleState scale, EffectColorState color)
        {
            EffectInstances[objectId] = instance;
            EffectUpdateMasks[objectId] = updateMask;
            
            EffectConfigStates[objectId] = config;
            EffectCoreStates[objectId] = core;
            EffectForcesStates[objectId] = forces;
            EffectShapeStates[objectId] = shape;
            EffectAngleStates[objectId] = angle;
            EffectScaleStates[objectId] = scale;
            EffectColorStates[objectId] = color;
        }
        public void SetInframe(int objectId, EffectState effectState)
        {
            EffectConfigStates[objectId] = effectState.config;
            EffectCoreStates[objectId] = effectState.core;
            EffectForcesStates[objectId] = effectState.forces;
            EffectShapeStates[objectId] = effectState.shape;
            EffectAngleStates[objectId] = effectState.angle;
            EffectScaleStates[objectId] = effectState.scale;
            EffectColorStates[objectId] = effectState.color;
        }

        public EffectInstancesGroup(int instancesCapacity)
        {
            EffectInstances = new NativeHashMap<int, EffectInstance>(instancesCapacity, Allocator.Persistent);
            EffectUpdateMasks = new NativeHashMap<int, FixedBitArray64>(instancesCapacity, Allocator.Persistent);
            
            EffectConfigStates = new NativeHashMap<int, EffectConfigState>(instancesCapacity, Allocator.Persistent);
            EffectCoreStates = new NativeHashMap<int, EffectCoreState>(instancesCapacity, Allocator.Persistent);
            EffectForcesStates = new NativeHashMap<int, EffectForcesState>(instancesCapacity, Allocator.Persistent);
            EffectShapeStates = new NativeHashMap<int, EffectShapeState>(instancesCapacity, Allocator.Persistent);
            EffectAngleStates = new NativeHashMap<int, EffectAngleState>(instancesCapacity, Allocator.Persistent);
            EffectScaleStates = new NativeHashMap<int, EffectScaleState>(instancesCapacity, Allocator.Persistent);
            EffectColorStates = new NativeHashMap<int, EffectColorState>(instancesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            EffectInstances.Dispose();
            EffectUpdateMasks.Dispose();
            
            EffectConfigStates.Dispose();
            EffectCoreStates.Dispose();
            EffectForcesStates.Dispose();
            EffectShapeStates.Dispose();
            EffectAngleStates.Dispose();
            EffectScaleStates.Dispose();
            EffectColorStates.Dispose();
        }
    }
}