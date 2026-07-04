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
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public partial struct RenderInstancesSystem : ISystem
    {
        private int _lastCount, _currentCount;
        private NativeArray<Entity> _entities;
        private EntityQuery _query;

        private IdsFrameGroup _idsFrame;
        private TextureInstancesFrameGroup _textureInstancesFrame;
        private bool _initialized;
        
        public int MaxCount => math.max(_lastCount, _currentCount);

        public void Init(NativeArray<Entity> entities, ref LevelFrameState state)
        {
            _lastCount = _currentCount = 0;
            _entities = entities;
            
            _idsFrame = state.FrameIds;
            _textureInstancesFrame = state.FrameTextureInstances;
            _initialized = true;
        }

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<BeginSimulationEntityCommandBufferSystem.Singleton>();
            
            _query = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<TextureInstanceIndexComponent>().Build(ref state);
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
            
            // if (_lastCount == _currentCount) return; // DEBUG updates entities only when count changes
            
            // TODO Complicated problem for Android GPU: too weak for rendering more than 1k objects at time.
            // TODO In tests similar job can render 5k objects without lags, but not this.
            // TODO I still can't figure it out how to fix it. CPU always perfect, but lags depends on input data:
            // TODO too chaotic and dynamic - phone chip literally dying on it. I'll figure it out on release
            
            var job = new RenderTextureInstancesChunkJob
            {
                TextureVisibles = _textureInstancesFrame.TextureVisibles,
                TextureMatrices = _textureInstancesFrame.TextureMatrices,
                MaterialIds = _textureInstancesFrame.MaterialIds,
                TextureUVs = _textureInstancesFrame.TextureUVs,
                TextureColorMatrices = _textureInstancesFrame.TextureColorMatrices,
                
                IndicesHandle = SystemAPI.GetComponentTypeHandle<TextureInstanceIndexComponent>(true),
                TransformsHandle = SystemAPI.GetComponentTypeHandle<LocalToWorld>(),
                MaterialsHandle = SystemAPI.GetComponentTypeHandle<MaterialMeshInfo>(),
                UVsHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyBaseMapUV>(),
                ColorHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyBaseColor>(),
                ColorsBLHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyColorBL>(),
                ColorsBRHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyColorBR>(),
                ColorsTLHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyColorTL>(),
                ColorsTRHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyColorTR>(),
                
                CurrentCount = _currentCount,
                TimeSeed = (uint)System.DateTime.Now.Millisecond,
            };
            state.Dependency = job.ScheduleParallel(_query, state.Dependency);
        }
    }
}