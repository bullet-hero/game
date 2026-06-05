using BH.Core.Utils;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    public class StaticGameUpdater : ITickable
    {
        public void Tick()
        {
            TimeUtils.Update();
        }
    }
}