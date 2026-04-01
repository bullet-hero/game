using Unity.Entities;

namespace Core.Components
{
    public struct InstanceComponent : IComponentData
    {
        public int InstanceId;
    }
}