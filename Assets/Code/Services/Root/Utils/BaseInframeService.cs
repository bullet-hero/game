using System;
using BH.Core;
using BH.GamePlayer;
using BH.Services.Root.Services;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    public abstract class BaseInframeService : IInitializable, IDisposable, ITickable
    {
        public readonly PlayerService PlayerService;
        public readonly LevelPlayer Player;
        
#if UNITY_EDITOR
        private bool _disposed;
#endif
        
        protected BaseInframeService(PlayerService playerService, LevelPlayer player)
        {
            PlayerService = playerService;
            Player = player;
        }

        public virtual void Initialize()
        {
            Create(ref PlayerService.LevelState);
        }
        public virtual void Dispose()
        {
#if UNITY_EDITOR
            _disposed = true;
            if (!PlayerService.LevelState.Initialized) return;
#endif
            Destroy(ref PlayerService.LevelState);
        }
        public virtual void Tick()
        {
#if UNITY_EDITOR
            if (_disposed) return;
#endif
            Update(ref PlayerService.LevelState, ref Player.LevelFrameState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
        protected abstract void Update(ref LevelState levelState, ref LevelFrameState levelFrameState);
    }
}