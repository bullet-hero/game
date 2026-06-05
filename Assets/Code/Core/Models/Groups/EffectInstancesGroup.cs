using System;
using BH.Core.Models.Instances;
using BH.Core.Models.States;
using BH.Core.Utils;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct EffectInstancesGroup : IDisposable
    {
        public NativeHashMap<int, EffectInstance> EffectInstances;
        public NativeArray<int> UserPropertyIds;
        
        public NativeHashMap<int, EffectConfigState> EffectConfigStates;
        public NativeHashMap<int, EffectCoreState> EffectCoreStates;
        public NativeHashMap<int, EffectForcesState> EffectForcesStates;
        public NativeHashMap<int, EffectShapeState> EffectShapeStates;
        public NativeHashMap<int, EffectAngleState> EffectAngleStates;
        public NativeHashMap<int, EffectScaleState> EffectScaleStates;
        public NativeHashMap<int, EffectColorState> EffectColorStates;
        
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
        public void AddInframe(int objectId, EffectState effectState)
        {
            EffectConfigStates.Add(objectId, effectState.config);
            EffectCoreStates.Add(objectId, effectState.core);
            EffectForcesStates.Add(objectId, effectState.forces);
            EffectShapeStates.Add(objectId, effectState.shape);
            EffectAngleStates.Add(objectId, effectState.angle);
            EffectScaleStates.Add(objectId, effectState.scale);
            EffectColorStates.Add(objectId, effectState.color);
        }
        public void RemoveInframe(int objectId)
        {
            EffectConfigStates.Remove(objectId);
            EffectCoreStates.Remove(objectId);
            EffectForcesStates.Remove(objectId);
            EffectShapeStates.Remove(objectId);
            EffectAngleStates.Remove(objectId);
            EffectScaleStates.Remove(objectId);
            EffectColorStates.Remove(objectId);
        }

        public EffectInstancesGroup(int instanceCount)
        {
            EffectInstances = new NativeHashMap<int, EffectInstance>(instanceCount, Allocator.Persistent);
            UserPropertyIds = new NativeArray<int>(EffectGameStatic.UserPropertyCountToAlloc, Allocator.Persistent);
            for (var i = 0; i < EffectGameStatic.UserPropertyCount; i++)
                UserPropertyIds[i] = EffectGameStatic.UserProperties[i].ShaderID;
            
            EffectConfigStates = new NativeHashMap<int, EffectConfigState>(instanceCount, Allocator.Persistent);
            EffectCoreStates = new NativeHashMap<int, EffectCoreState>(instanceCount, Allocator.Persistent);
            EffectForcesStates = new NativeHashMap<int, EffectForcesState>(instanceCount, Allocator.Persistent);
            EffectShapeStates = new NativeHashMap<int, EffectShapeState>(instanceCount, Allocator.Persistent);
            EffectAngleStates = new NativeHashMap<int, EffectAngleState>(instanceCount, Allocator.Persistent);
            EffectScaleStates = new NativeHashMap<int, EffectScaleState>(instanceCount, Allocator.Persistent);
            EffectColorStates = new NativeHashMap<int, EffectColorState>(instanceCount, Allocator.Persistent);
        }
        public void Dispose()
        {
            EffectInstances.Dispose();
            EffectConfigStates.Dispose();
            EffectCoreStates.Dispose();
            EffectForcesStates.Dispose();
            EffectShapeStates.Dispose();
            EffectAngleStates.Dispose();
            EffectScaleStates.Dispose();
            EffectColorStates.Dispose();
            UserPropertyIds.Dispose();
        }
    }
}