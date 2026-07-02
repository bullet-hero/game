using BH.Core.Models.Components;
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
    // [UpdateInGroup(typeof(PresentationSystemGroup))]
    public partial struct RenderInstancesSystem : ISystem
    {
        private int _lastCount, _currentCount, _maxCount;
        private NativeArray<Entity> _entities;
        private EntityQuery _query;

        private IdsFrameGroup _idsFrame;
        private TextureInstancesFrameGroup _textureInstancesFrame;
        private bool _initialized;
        
        // private ComponentLookup<LocalToWorld> _transformLookup;
        // private ComponentLookup<MaterialMeshInfo> _materialMeshLookup;
        // private ComponentLookup<URPMaterialPropertyBaseColor> _colorLookup;
        
        public int MaxCount => math.max(_lastCount, _currentCount);

        public void Init(NativeArray<Entity> entities, ref LevelFrameState state)
        {
            _lastCount = _currentCount = 0;
            _entities = entities;
            _maxCount = state.FrameIds.Ids.Length;
            
            _idsFrame = state.FrameIds;
            _textureInstancesFrame = state.FrameTextureInstances;
            _initialized = true;
        }

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<BeginSimulationEntityCommandBufferSystem.Singleton>();
            
            _query = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<TextureInstanceIndexComponent>()
                .WithAllRW<LocalToWorld>().WithAllRW<MaterialMeshInfo>()
                .WithAllRW<URPMaterialPropertyBaseColor>().WithAllRW<URPMaterialPropertyBaseMapST>()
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
            if (!_initialized) return;
            
            _lastCount = _currentCount;
            _currentCount = _idsFrame.TextureInstanceCount;
            if (_lastCount == 0 && _currentCount == 0) return;
            
            // if (_lastCount == _currentCount) return; // DEBUG delete it
            
            // var ecbSingleton = SystemAPI.GetSingleton<BeginSimulationEntityCommandBufferSystem.Singleton>();
            // var ecb = ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged);
            
            // WriteSyncTags(ecb);
            
            // TODO Complicated problem for Android GPU: too weak for rendering more than 1k objects at time.
            // TODO In tests similar job can render 5k objects without lags, but not this.
            // TODO I still can't figure it out how to fix it. CPU always perfect, but lags depends on input data:
            // TODO too chaotic and dynamic - phone chip literally dying on it. I'll figure it out on release
            
            /*var job = new RenderTextureInstancesParallelJob
            {
                TextureVisibles = _textureInstancesFrame.TextureVisibles,
                TextureMatrices = _textureInstancesFrame.TextureMatrices,
                MaterialIds = _textureInstancesFrame.MaterialIds,
                TextureColors = _textureInstancesFrame.TextureColors,

                TimeSeed = (uint)System.DateTime.Now.Millisecond,
                Entities = _entities,
                Ecb = ecb.AsParallelWriter(),
            };
            state.Dependency = job.Schedule(_maxCount, 128, state.Dependency);*/
            
            /*var job = new RenderTextureInstancesEntityJob
            {
                TextureVisibles = _textureInstancesFrame.TextureVisibles,
                TextureMatrices = _textureInstancesFrame.TextureMatrices,
                MaterialIds = _textureInstancesFrame.MaterialIds,
                TextureColors = _textureInstancesFrame.TextureColors,
                TimeSeed = (uint)System.DateTime.Now.Millisecond,
            };
            state.Dependency = job.ScheduleParallel(_query, state.Dependency);*/
            
            var job = new RenderTextureInstancesChunkJob
            {
                TextureVisibles = _textureInstancesFrame.TextureVisibles,
                TextureMatrices = _textureInstancesFrame.TextureMatrices,
                MaterialIds = _textureInstancesFrame.MaterialIds,
                TextureUVs = _textureInstancesFrame.TextureUVs,
                TextureColorsA = _textureInstancesFrame.TextureColorsA,
                TextureColorsB = _textureInstancesFrame.TextureColorsB,
                
                IndicesHandle = SystemAPI.GetComponentTypeHandle<TextureInstanceIndexComponent>(true),
                TransformsHandle = SystemAPI.GetComponentTypeHandle<LocalToWorld>(),
                MaterialsHandle = SystemAPI.GetComponentTypeHandle<MaterialMeshInfo>(),
                UVsHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyBaseMapST>(),
                ColorsAHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyGradientColorA>(),
                ColorsBHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyGradientColorB>(),
                
                CurrentCount = _currentCount,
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
                
                // ecb.AddComponent<TextureInstanceActiveTag>(entities);
                // Debug.Log($"enable {_lastCount} => {_currentCount}");
            }
            else if (_lastCount > _currentCount)
            {
                var length = _lastCount - _currentCount;
                var entities = _entities.GetSubArray(_currentCount, length);
                
                for (var i = 0; i < entities.Length; i++)
                    ecb.SetComponentEnabled<MaterialMeshInfo>(entities[i], false);
                // ecb.RemoveComponent<TextureInstanceActiveTag>(entities);
                // Debug.Log($"disable {_lastCount} => {_currentCount}");
            }
        }
    }
}