using BH.Player.Jobs;
using BH.Player.Models.Groups;
using BH.Player.Utils;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.Player.Providers
{
    [BurstCompile]
    [DisableAutoCreation]
    public partial struct RenderInstancesSystem : ISystem
    {
        private int _lastCount, _currentCount;
        private NativeArray<Entity> _entities;
        
        public int MaxCount => math.max(_lastCount, _currentCount);

        private EntityManager _entityManager;
        private ComponentLookup<LocalToWorld> _transformLookup;
        private ComponentLookup<MaterialMeshInfo> _materialMeshLookup;
        private ComponentLookup<URPMaterialPropertyBaseColor> _colorLookup;

        private int _frameCount;
        private IdsFrameGroup _idsFrame;
        private InstancesFrameGroup _instancesFrame;
        private TextureInstancesFrameGroup _textureInstancesFrame;

        public void Init(NativeArray<Entity> entities)
        {
            _lastCount = _currentCount = 0;
            _entities = entities;
        }
        public void OnCreate(ref SystemState state)
        {
            _entityManager = state.EntityManager;
            _colorLookup = state.GetComponentLookup<URPMaterialPropertyBaseColor>();
            _transformLookup = state.GetComponentLookup<LocalToWorld>();
            _materialMeshLookup = state.GetComponentLookup<MaterialMeshInfo>();
        }
        public void OnDestroy(ref SystemState state)
        {
            
        }
        
        public void UpdateData(ref LevelFrameState state)
        {
            _frameCount = state.FrameIds.TextureInstanceCount;
            _idsFrame = state.FrameIds;
            _instancesFrame = state.FrameInstances;
            _instancesFrame = state.FrameInstances;
            _textureInstancesFrame = state.FrameTextureInstances;
        }
        public void OnUpdate(ref SystemState state)
        {
            _lastCount = _currentCount;
            _currentCount = _frameCount;
            
            RenderTextures(ref state);
            // Collision(ref state);
            
            #if DEBUG
            DebugUpdate(ref state); 
            #endif
        }

        private void RenderTextures(ref SystemState state)
        {
            _colorLookup.Update(ref state);
            _transformLookup.Update(ref state);
            _materialMeshLookup.Update(ref state);

            var job = new RenderTextureInstancesJob
            {
                CurrentCount = _currentCount,
                IdsFrame = _idsFrame,
                InstancesFrame = _instancesFrame,
                TextureInstancesFrame = _textureInstancesFrame,
                Entities = _entities,
                
                ColorLookup = _colorLookup,
                TransformLookup = _transformLookup,
                MaterialMeshLookup = _materialMeshLookup,
            };
            job.Schedule(MaxCount, 32).Complete();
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
                var debugName = NameUtils.GetActiveTextureName(i, _instancesFrame.DebugNames[i]);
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