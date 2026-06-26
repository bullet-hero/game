using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using Unity.Collections;
using Unity.Entities;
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
        private InstancesFrameGroup _instancesFrame;
        private TextureInstancesFrameGroup _textureInstancesFrame;

        public int MaxCount => math.max(_lastCount, _currentCount);

        public void Init(NativeArray<Entity> entities)
        {
            _lastCount = _currentCount = 0;
            _entities = entities;
        }
        public void UpdateData(ref LevelFrameState state)
        {
            _idsFrame = state.FrameIds;
            _instancesFrame = state.FrameInstances;
            _textureInstancesFrame = state.FrameTextureInstances;
        }

        public void OnCreate(ref SystemState state)
        {
            _query = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<TextureInstanceIndexComponent, TextureInstanceActiveTag>()
                .WithAllRW<LocalToWorld, MaterialMeshInfo>().WithAllRW<URPMaterialPropertyBaseColor>()
                .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)
                .Build(ref state);
        }
        public void OnDestroy(ref SystemState state)
        {
            
        }
        public void OnUpdate(ref SystemState state)
        {
            _lastCount = _currentCount;
            _currentCount = _idsFrame.TextureInstanceCount;
            if (_lastCount == 0 && _currentCount == 0) return;
            
            var entityManager = state.EntityManager;
            var ecb = new EntityCommandBuffer(Allocator.TempJob);
            WriteSyncTags(ecb);
            ecb.Playback(entityManager);
            ecb.Dispose();
            
            var job = new RenderTextureInstancesEntityJob
            {
                TextureIndex2Index = _idsFrame.TextureIndex2Index,
                GlobalVisibleMasks = _instancesFrame.GlobalVisibleMasks,
                GlobalTransforms = _instancesFrame.GlobalTransforms,
                MaterialIds = _textureInstancesFrame.MaterialIds,
                TexturesClr = _textureInstancesFrame.TexturesClr,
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