using Unity.Entities;

namespace BH.Core.Components
{
    public struct GameSettingsComponent : IComponentData
    {
        public int Seed;
        public int MaxEntityCount;
    }
}