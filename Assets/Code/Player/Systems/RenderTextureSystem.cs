using BH.Player.Components;
using BH.Player.Jobs;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;

namespace BH.Player.Systems
{
    [BurstCompile]
    [DisableAutoCreation]
    public partial struct RenderTextureSystem : ISystem
    {
        private int _lastCount, _currentCount;
        private Entity _rootEntity;
        private NativeArray<Entity> _entities;
        
        private EntityManager _entityManager;
        private ComponentLookup<Parent> _parentLookup;
        private ComponentLookup<URPMaterialPropertyBaseColor> _colorLookup;
        private ComponentLookup<LocalToWorld> _localToWorldLookup;
        private ComponentLookup<InstanceTransform> _instanceTransformLookup;
        private ComponentLookup<MaterialMeshInfo> _materialMeshInfoLookup;

        private int _frameCount;
        private NativeArray<int> _frameParentIndexes;
        private NativeArray<InstanceTransform> _transforms;
        private NativeArray<float4> _texturesClr;
        private NativeArray<int> _materialIds;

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
            _colorLookup = state.GetComponentLookup<URPMaterialPropertyBaseColor>();
            _localToWorldLookup = state.GetComponentLookup<LocalToWorld>();
            _instanceTransformLookup = state.GetComponentLookup<InstanceTransform>();
            _materialMeshInfoLookup = state.GetComponentLookup<MaterialMeshInfo>();
        }
        public void OnDestroy(ref SystemState state)
        {
            
        }
        
        public void UpdateData(LevelPlayerInstanceData data)
        {
            _frameCount = data.FrameCount;
            _frameParentIndexes = data.FrameParentIndexes;
            
            _transforms = data.Transforms;
            _texturesClr = data.TexturesClr;
            _materialIds = data.MaterialIds;
        }
        public void OnUpdate(ref SystemState state)
        {
            SetEntitiesActive(_frameCount);
            PreRender(ref state);
            Render(ref state);
            Collision(ref state);
        }

        private void PreRender(ref SystemState state)
        {
            _parentLookup.Update(ref state);
            _instanceTransformLookup.Update(ref state);

            var job = new PreRenderTextureJob
            {
                CurrentCount = _currentCount,
                RootEntity = _rootEntity,
                
                Entities = _entities,
                FrameParentIndexes = _frameParentIndexes,
                Transforms = _transforms,
                
                ParentLookup = _parentLookup,
                InstanceTransformLookup = _instanceTransformLookup,
            };
            job.Schedule(Mathf.Max(_lastCount, _currentCount), 32).Complete();
        }
        private void Render(ref SystemState state)
        {
            _parentLookup.Update(ref state);
            _colorLookup.Update(ref state);
            _localToWorldLookup.Update(ref state);
            _instanceTransformLookup.Update(ref state);
            _materialMeshInfoLookup.Update(ref state);

            var job = new RenderTextureJob
            {
                Entities = _entities,
                MaterialIds = _materialIds,
                
                TexturesClr = _texturesClr,
                
                ColorLookup = _colorLookup,
                InstanceTransformLookup = _instanceTransformLookup,
                LocalToWorldLookup = _localToWorldLookup,
                ParentLookup = _parentLookup,
                MaterialMeshInfoLookup = _materialMeshInfoLookup,
            };
            job.Schedule(_currentCount, 32).Complete();
        }
        private void Collision(ref SystemState state)
        {
            var job = new CollisionTextureJob
            {
                // TODO collision and player
            };
            job.Schedule(_currentCount, 32).Complete();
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