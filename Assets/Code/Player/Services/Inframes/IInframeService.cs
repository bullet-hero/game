using Core;

namespace BH.Player.Services.Inframes
{
    public interface IInframeService
    {
        public bool Active { get; }
        
        public void Create(ref LevelState levelState);
        public void Destroy(ref LevelState levelState);
        public void Update(ref LevelState levelState, ref LevelFrameState levelFrameState);
    }
}