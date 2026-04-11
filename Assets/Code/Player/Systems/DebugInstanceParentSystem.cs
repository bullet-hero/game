#if DEBUG
using BH.Player.Models;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace BH.Player.Systems
{
    /// <summary>
    /// Utility debug system, it just replicates InstanceParent to Parent for showing in Entities Hierarchy 
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(LateSimulationSystemGroup))]
    public partial struct DebugInstanceParentSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            var ecb = new EntityCommandBuffer(Allocator.Temp);

            foreach (var (instanceParent, entity) in 
                     SystemAPI.Query<RefRO<InstanceParent>>().WithNone<Parent>().WithEntityAccess())
            {
                var value = instanceParent.ValueRO.Value;
                if (value != Entity.Null) // if it doesn't have a value - don't use Parent (managed by ParentSystem)
                    ecb.AddComponent(entity, new Parent { Value = value });
            }

            foreach (var (parent, instanceParent) in 
                     SystemAPI.Query<RefRW<Parent>, RefRO<InstanceParent>>())
            {
                parent.ValueRW = new Parent { Value = instanceParent.ValueRO.Value };
            }
            
            ecb.Playback(state.EntityManager);
            ecb.Dispose();
        }
    }
}
#endif