using Unity.Entities;

namespace BH.Player.Models
{
    public struct InstanceParent : IComponentData
    {
        public Entity Value;
    }
}