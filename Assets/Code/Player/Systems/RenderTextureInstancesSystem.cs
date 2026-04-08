using BH.Player.Components;
using BH.Player.Jobs;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;

namespace BH.Player.Systems
{
    [BurstCompile]
    [DisableAutoCreation]
    public partial struct RenderTextureInstancesSystem : ISystem
    {
        private int _lastCount, _currentCount;
        private Entity _rootEntity;
        private NativeArray<Entity> _entities;
        
        private EntityManager _entityManager;
        private ComponentLookup<Parent> _parentLookup;
        private ComponentLookup<LocalToWorld> _localToWorldLookup;
        private ComponentLookup<InstanceTransform> _instanceTransformLookup;

        private int _frameCount;
        private NativeArray<int> _frameParentIndexes;
        private NativeArray<InstanceTransform> _transforms;

        public void Init(Entity rootEntity, NativeArray<Entity> entities)
        {
            _lastCount = _currentCount = 0;
            _rootEntity = rootEntity;
            _entities = entities;
        }
        public void OnCreate(ref SystemState state)
        {
            _entityManager = state.EntityManager;
            _parentLookup = state.GetComponentLookup<Parent>();
            _localToWorldLookup = state.GetComponentLookup<LocalToWorld>();
            _instanceTransformLookup = state.GetComponentLookup<InstanceTransform>();
        }
        public void OnDestroy(ref SystemState state)
        {
            
        }
        
        public void UpdateData(LevelPlayerData data)
        {
            _frameCount = data.FrameCount;
            _frameParentIndexes = data.FrameParentIndexes;
            _transforms = data.Transforms;
        }
        public void OnUpdate(ref SystemState state)
        {
            SetEntitiesActive(_frameCount);

            _parentLookup.Update(ref state);
            _instanceTransformLookup.Update(ref state);
            
            var job1 = new PreRenderTextureInstancesJob(_currentCount, _rootEntity, _entities, _transforms, 
                _frameParentIndexes, _parentLookup, _instanceTransformLookup);
            job1.Schedule(Mathf.Max(_lastCount, _currentCount), 32).Complete();

            _parentLookup.Update(ref state);
            _localToWorldLookup.Update(ref state);
            _instanceTransformLookup.Update(ref state);
            
            var job2 = new RenderTextureInstancesJob(_entities, 
                _parentLookup, _localToWorldLookup, _instanceTransformLookup);
            job2.Schedule(_currentCount, 32).Complete();
        }
        
        private void SetEntitiesActive(int currentCount)
        {
            // can be optimized via _entityManager.SetComponentEnabled and EntityQuery, for now it's enough
            var ecb = new EntityCommandBuffer(Allocator.Temp);

            if (currentCount > _currentCount) // need to enable
            {
                for (var i = _currentCount; i < currentCount; i++)
                    ecb.SetComponentEnabled<MaterialMeshInfo>(_entities[i], true);
            }
            else if (currentCount < _currentCount) // need to disable
            {
                for (var i = _currentCount - 1; i >= currentCount; i--)
                    ecb.SetComponentEnabled<MaterialMeshInfo>(_entities[i], false);
            }

            _lastCount = _currentCount;
            _currentCount = currentCount;
            ecb.Playback(_entityManager);
            ecb.Dispose();
        }
    }
}