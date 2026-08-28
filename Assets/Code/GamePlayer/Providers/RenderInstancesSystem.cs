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
        private ShapeInstancesFrameGroup _textureInstancesFrame;
        private bool _initialized;
        
        public int MaxCount => math.max(_lastCount, _currentCount);

        // THIS SYSTEM IS THE ONE PLACE IN THE CODEBASE THAT CACHES A FRAME GROUP BY VALUE, and the
        // consequence is that it must be told when the memory behind that value goes away. A group is
        // a struct of NativeArrays: copying it copies the handles, not the buffers, so after
        // LevelFrameState.Dispose this system holds handles to freed memory and OnUpdate goes on
        // reading them every PresentationSystemGroup tick - which is not a null reference and not a
        // crash, but a job scheduled over released native memory. It survived because nothing ever
        // cleared _initialized: Init set it true once and no path anywhere set it false again.
        //
        // Init/Shutdown are therefore a PAIR, and ShapesProvider owns both ends of it.

        public void Init(NativeArray<Entity> entities, ref LevelFrameState state)
        {
            _lastCount = _currentCount = 0;
            _entities = entities;

            _idsFrame = state.FrameIds;
            _textureInstancesFrame = state.FrameShapeInstances;
            _initialized = true;
        }

        /// <summary> Stops the system reading a frame state that is about to be freed. Idempotent -
        /// it is reached from both ShapesProvider.Dispose and OnDestroy, and a world torn down in
        /// either order must not care which came first. </summary>
        public void Shutdown()
        {
            _initialized = false;
            _lastCount = _currentCount = 0;

            // Cleared rather than left dangling: a handle nothing reads is still a handle a debugger,
            // a leak check or the next reader of this struct will believe.
            _entities = default;
            _idsFrame = default;
            _textureInstancesFrame = default;
        }

        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<BeginSimulationEntityCommandBufferSystem.Singleton>();
            
            _query = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<ShapeInstanceIndexComponent>().Build(ref state);
        }
        public void OnDestroy(ref SystemState state)
        {
            // The world can go away without ShapesProvider being disposed first - a domain reload, a
            // PlayMode exit - so the pair is closed from this end too.
            Shutdown();
        }
        public void OnUpdate(ref SystemState state)
        {
            if (!_initialized) return;
            
            _lastCount = _currentCount;
            _currentCount = _idsFrame.ShapeInstanceCount;
            var shapeSpace = _idsFrame.ShapeSpace;
            if (_lastCount == 0 && _currentCount == 0) return;
            
            // if (_lastCount == _currentCount) return; // DEBUG updates entities only when count changes
            
            // TODO Complicated problem for Android GPU: too weak for rendering more than 1k objects at time.
            // TODO In tests similar job can render 5k objects without lags, but not this.
            // TODO I still can't figure it out how to fix it. CPU always perfect, but lags depends on input data:
            // TODO too chaotic and dynamic - phone chip literally dying on it. I'll figure it out on release
            
            var job = new RenderShapeInstancesChunkJob
            {
                ShapeVisibles = _textureInstancesFrame.ShapeVisibles,
                ShapeMatrices = _textureInstancesFrame.ShapeMatrices,
                MaterialIds = _textureInstancesFrame.MaterialIds,
                MeshIds = _textureInstancesFrame.MeshIds,
                ShapeUVs = _textureInstancesFrame.ShapeUVs,
                ShapeColorMatrices = _textureInstancesFrame.ShapeColorMatrices,
                
                IndicesHandle = SystemAPI.GetComponentTypeHandle<ShapeInstanceIndexComponent>(true),
                TransformsHandle = SystemAPI.GetComponentTypeHandle<LocalToWorld>(),
                MaterialsHandle = SystemAPI.GetComponentTypeHandle<MaterialMeshInfo>(),
                UVsHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyBaseMapUV>(),
                ColorsBLHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyColorBL>(),
                ColorsBRHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyColorBR>(),
                ColorsTLHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyColorTL>(),
                ColorsTRHandle = SystemAPI.GetComponentTypeHandle<URPMaterialPropertyColorTR>(),
                
                ShapeSpace = shapeSpace,
                TimeSeed = (uint)System.DateTime.Now.Millisecond,
            };
            state.Dependency = job.ScheduleParallel(_query, state.Dependency);
        }
    }
}