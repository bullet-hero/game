using BHSDK.Models;
using Core.Models;

namespace Core.Interfaces
{
    public interface ILevelOperation : IModelOperation<Level>, IModelOperation<LevelInstance>
    {
        public void Reset();
    }
}