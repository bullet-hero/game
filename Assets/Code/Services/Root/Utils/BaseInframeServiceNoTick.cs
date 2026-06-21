using System;
using BH.Core;
using BH.GamePlayer;
using BH.Services.Root.Services;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    public abstract class BaseInframeServiceNoTick : IInitializable, IDisposable
    {
        public readonly PlayerService PlayerService;
        
        protected BaseInframeServiceNoTick(PlayerService playerService)
        {
            PlayerService = playerService;
        }

        public virtual void Initialize()
        {
            Create(ref PlayerService.LevelState);
        }
        public virtual void Dispose()
        {
#if UNITY_EDITOR
            if (!PlayerService.LevelState.Initialized) return;
#endif
            Destroy(ref PlayerService.LevelState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
    }
}