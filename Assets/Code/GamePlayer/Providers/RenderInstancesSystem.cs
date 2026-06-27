using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.GamePlayer.Providers
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public partial struct RenderInstancesSystem : ISystem
    {
        private int _lastCount, _currentCount;
        private NativeArray<Entity> _entities;
        private EntityQuery _query;

        private IdsFrameGroup _idsFrame;
        private TextureInstancesFrameGroup _textureInstancesFrame;
        
        // private ComponentLookup<LocalToWorld> _transformLookup;
        // private ComponentLookup<MaterialMeshInfo> _materialMeshLookup;
        // private ComponentLookup<URPMaterialPropertyBaseColor> _colorLookup;
        
        public int MaxCount => math.max(_lastCount, _currentCount);

        public void Init(NativeArray<Entity> entities, ref LevelFrameState state)
        {
            _lastCount = _currentCount = 0;
            _entities = entities;
            
            _idsFrame = state.FrameIds;
            _textureInstancesFrame = state.FrameTextureInstances;
        }

        public void OnCreate(ref SystemState state)
        {
            _query = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<TextureInstanceIndexComponent, TextureInstanceActiveTag>()
                .WithAllRW<LocalToWorld, MaterialMeshInfo>().WithAllRW<URPMaterialPropertyBaseColor>()
                .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)
                .Build(ref state);
            
            // _colorLookup = state.GetComponentLookup<URPMaterialPropertyBaseColor>();
            // _transformLookup = state.GetComponentLookup<LocalToWorld>();
            // _materialMeshLookup = state.GetComponentLookup<MaterialMeshInfo>();
        }
        public void OnDestroy(ref SystemState state)
        {
            
        }
        public void OnUpdate(ref SystemState state)
        {
            _lastCount = _currentCount;
            _currentCount = _idsFrame.TextureInstanceCount;
            if (_lastCount == 0 && _currentCount == 0) return;
            
            // if (_lastCount == _currentCount) return; // DEBUG delete it
            
            var entityManager = state.EntityManager;
            var ecb = new EntityCommandBuffer(Allocator.TempJob);
            WriteSyncTags(ecb);
            ecb.Playback(entityManager);
            ecb.Dispose();
            
            /*_colorLookup.Update(ref state);
            _transformLookup.Update(ref state);
            _materialMeshLookup.Update(ref state);

            var job = new RenderTextureInstancesParallelJob
            {
                TextureVisibles = _textureInstancesFrame.TextureVisibles,
                TextureMatrices = _textureInstancesFrame.TextureMatrices,
                MaterialIds = _textureInstancesFrame.MaterialIds,
                TexturesClr = _textureInstancesFrame.TexturesClr,

                TimeSeed = (uint)System.DateTime.Now.Millisecond,
                Entities = _entities,
                ColorLookup = _colorLookup,
                TransformLookup = _transformLookup,
                MaterialMeshLookup = _materialMeshLookup,
            };
            state.Dependency = job.Schedule(MaxCount, 64, state.Dependency);*/
            
            var job = new RenderTextureInstancesEntityJob
            {
                TextureVisibles = _textureInstancesFrame.TextureVisibles,
                TextureMatrices = _textureInstancesFrame.TextureMatrices,
                MaterialIds = _textureInstancesFrame.MaterialIds,
                TexturesClr = _textureInstancesFrame.TexturesClr,
                TimeSeed = (uint)System.DateTime.Now.Millisecond,
            };
            state.Dependency = job.ScheduleParallel(_query, state.Dependency);
            
        }

        private void WriteSyncTags(EntityCommandBuffer ecb)
        {
            if (_lastCount < _currentCount)
            {
                var length = _currentCount - _lastCount;
                var entities = _entities.GetSubArray(_lastCount, length);
                
                ecb.AddComponent<TextureInstanceActiveTag>(entities);
                // Debug.Log($"enable {_lastCount} => {_currentCount}");
            }
            else if (_lastCount > _currentCount)
            {
                var length = _lastCount - _currentCount;
                var entities = _entities.GetSubArray(_currentCount, length);
                
                for (var i = 0; i < entities.Length; i++)
                    ecb.SetComponentEnabled<MaterialMeshInfo>(entities[i], false);
                ecb.RemoveComponent<TextureInstanceActiveTag>(entities);
                // Debug.Log($"disable {_lastCount} => {_currentCount}");
            }
        }
    }
}