using System;
using BH.Core;
using BH.GamePlayer;
using BH.Services.Root;
using BH.Services.Root.Services;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Game.Inframes
{
    public abstract class BaseInframeService : IInitializable, IDisposable, ITickable
    {
        public readonly PlayerService PlayerService;
        public readonly LevelPlayer Player;

        protected readonly CompositeDisposable Disposables = new();

        protected BaseInframeService(PlayerService playerService, LevelPlayer player)
        {
            PlayerService = playerService;
            Player = player;
        }

        public virtual void Initialize()
        {
            PlayerService.LevelStarted.Subscribe(_ => Create(ref PlayerService.LevelState)).AddTo(Disposables);
            PlayerService.LevelStopped.Subscribe(_ => Destroy(ref PlayerService.LevelState)).AddTo(Disposables);
        }
        public virtual void Dispose()
        {
            Disposables.Dispose();
        }
        public virtual void Tick()
        {
            if (PlayerService.IsStarted)
                Update(ref PlayerService.LevelState, ref Player.LevelFrameState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
        protected abstract void Update(ref LevelState levelState, ref LevelFrameState levelFrameState);
    }
}