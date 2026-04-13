using BH.Player.Jobs;
using BH.Player.Models;
using BH.Player.Models.Groups;
using BH.Player.Utils;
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
    public partial struct RenderInstancesSystem : ISystem
    {
        private int _lastCount, _currentCount;
        private NativeArray<Entity> _entities;
        
        public int MaxCount => math.max(_lastCount, _currentCount);

        private EntityManager _entityManager;
        private ComponentLookup<InstanceParent> _parentLookup;
        private ComponentLookup<URPMaterialPropertyBaseColor> _colorLookup;
        private ComponentLookup<LocalToWorld> _localToWorldLookup;
        private ComponentLookup<InstanceTransform> _instanceTransformLookup;
        private ComponentLookup<MaterialMeshInfo> _materialMeshInfoLookup;

        private int _frameCount;
        private InstancesFrameGroup _instancesFrameGroup;
        private TextureInstancesFrameGroup _textureInstancesFrameGroup;

        public void Init(NativeArray<Entity> entities)
        {
            _lastCount = _currentCount = 0;
            _entities = entities;
        }
        public void OnCreate(ref SystemState state)
        {
            _entityManager = state.EntityManager;
            _parentLookup = state.GetComponentLookup<InstanceParent>();
            _colorLookup = state.GetComponentLookup<URPMaterialPropertyBaseColor>();
            _localToWorldLookup = state.GetComponentLookup<LocalToWorld>();
            _instanceTransformLookup = state.GetComponentLookup<InstanceTransform>();
            _materialMeshInfoLookup = state.GetComponentLookup<MaterialMeshInfo>();
        }
        public void OnDestroy(ref SystemState state)
        {
            
        }
        
        public void UpdateData(ref LevelFrameState state)
        {
            _frameCount = state.FrameIds.FrameCount.Value;
            _instancesFrameGroup = state.FrameInstances;
            _textureInstancesFrameGroup = state.FrameTextureInstances;
        }
        public void OnUpdate(ref SystemState state)
        {
            _lastCount = _currentCount;
            _currentCount = _frameCount;
            
            RenderObjects(ref state);
            RenderTextures(ref state);
            // Collision(ref state);
            
            #if DEBUG
            DebugUpdate(ref state); 
            #endif
        }

        private void RenderObjects(ref SystemState state)
        {
            _parentLookup.Update(ref state);
            _instanceTransformLookup.Update(ref state);
            _materialMeshInfoLookup.Update(ref state);

            var job = new RenderInstancesJob
            {
                CurrentCount = _currentCount,
                InstancesFrameGroup = _instancesFrameGroup,
                Entities = _entities,
                
                ParentLookup = _parentLookup,
                InstanceTransformLookup = _instanceTransformLookup,
                MaterialMeshInfoLookup = _materialMeshInfoLookup,
            };
            job.Schedule(MaxCount, 32).Complete();
        }
        private void RenderTextures(ref SystemState state)
        {
            _parentLookup.Update(ref state);
            _colorLookup.Update(ref state);
            _localToWorldLookup.Update(ref state);
            _instanceTransformLookup.Update(ref state);
            _materialMeshInfoLookup.Update(ref state);

            var job = new RenderTextureInstancesJob
            {
                TextureInstancesFrameGroup = _textureInstancesFrameGroup,
                Entities = _entities,
                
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
        
        #if DEBUG
        private void DebugUpdate(ref SystemState state)
        {
            for (var i = 0; i < _currentCount; i++)
            {
                var debugName = NameUtils.GetActiveTextureName(i, _instancesFrameGroup.DebugNames[i]);
                _entityManager.SetName(_entities[i], debugName);
            }
            for (var i = _currentCount; i < MaxCount; i++)
            {
                _entityManager.SetName(_entities[i], NameUtils.GetTextureName(i));
            }
        }
        #endif
    }
}