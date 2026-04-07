using BH.Player.Jobs;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace BH.Player.Systems
{
    [BurstCompile]
    [DisableAutoCreation]
    public partial struct RenderTextureInstancesSystem : ISystem
    {
        private int _currentCount;
        private NativeArray<Entity> _entities;
        private NativeArray<float2> _pos;
        private NativeArray<float> _rot;
        private NativeArray<float2> _sca;
        
        private EntityManager _entityManager;
        private ComponentLookup<Parent> _parentLookup;
        private ComponentLookup<LocalToWorld> _localToWorldLookup;

        public void Init(LevelPlayerData data, NativeArray<Entity> entities)
        {
            _currentCount = data.FrameCount;
            _entities = entities;
            _pos = data.Pos;
            _rot = data.Rot;
            _sca = data.Sca;
        }

        public void OnCreate(ref SystemState state)
        {
            _entityManager = state.EntityManager;
            _parentLookup = state.GetComponentLookup<Parent>();
            _localToWorldLookup = state.GetComponentLookup<LocalToWorld>();
        }
        public void OnDestroy(ref SystemState state)
        {
            
        }
        public void OnUpdate(ref SystemState state)
        {
            _parentLookup.Update(ref state);
            _localToWorldLookup.Update(ref state);
            
            var job = new RenderTextureInstancesJob(_entities, _pos, _rot, _sca, _parentLookup, _localToWorldLookup);
            job.Schedule(_currentCount, 32).Complete();
            // JobHandle jobHandle = job.ScheduleParallel(JobHandle.CombineDependencies()); // IJobEntity
        }
        
        public void SetEntitiesActive(int currentCount)
        {
            // can be optimized via _entityManager.SetComponentEnabled and EntityQuery, for now it's enough
            var ecb = new EntityCommandBuffer(Allocator.TempJob);

            if (currentCount > _currentCount) // need to enable
            {
                for (var i = _currentCount; i < currentCount; i++)
                    ecb.SetComponentEnabled<MaterialMeshInfo>(_entities[i], true);
                // _entityManager.SetComponentEnabled<MaterialMeshInfo>(_entities[i], true);
            }
            else if (currentCount < _currentCount) // need to disable
            {
                for (var i = _currentCount - 1; i >= currentCount; i--)
                    ecb.SetComponentEnabled<MaterialMeshInfo>(_entities[i], false);
                // _entityManager.SetComponentEnabled<MaterialMeshInfo>(_entities[i], false);
            }
            
            _currentCount = currentCount;
            ecb.Playback(_entityManager);
            ecb.Dispose();
        }
    }
}