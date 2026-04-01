using Unity.Entities;

namespace Core.Components
{
    public struct GameSettingsComponent : IComponentData
    {
        public int Seed;
        public int MaxEntityCount;
    }
}