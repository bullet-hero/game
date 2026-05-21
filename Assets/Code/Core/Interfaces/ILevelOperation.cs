using BH.SDK.Models;
using Core.Models;

namespace Core.Interfaces
{
    public interface ILevelOperation : IModelOperation<Level>, IModelOperation<LevelState>
    {
        public void Reset();
    }
}