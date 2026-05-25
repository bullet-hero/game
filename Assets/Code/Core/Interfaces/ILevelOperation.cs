using BH.SDK.Models;

namespace BH.Core.Interfaces
{
    public interface ILevelOperation : IModelOperation<Level>, IModelOperation<LevelState>
    {
        public void Reset();
    }
}