using System;
using BH.Core;
using BH.GamePlayer;
using BH.Services.Root.Services;
using BH.Services.Shared;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    public abstract class BaseLevelInframeService : IInitializable, IDisposable, ITickable
    {
        public readonly PlayerService PlayerService;
        public readonly GameData GameData;
        public readonly LevelPlayer Player;

        protected readonly CompositeDisposable Disposables = new();

        protected BaseLevelInframeService(PlayerService playerService, GameData gameData, LevelPlayer player)
        {
            PlayerService = playerService;
            GameData = gameData;
            Player = player;
        }

        public virtual void Initialize()
        {
            PlayerService.LevelStarted.Subscribe(_ => Create(ref GameData.LevelState)).AddTo(Disposables);
            PlayerService.LevelStopped.Subscribe(_ => Destroy(ref GameData.LevelState)).AddTo(Disposables);
        }
        public virtual void Dispose()
        {
            Disposables.Dispose();
        }
        public virtual void Tick()
        {
            if (PlayerService.IsStarted)
                Update(ref GameData.LevelState, ref Player.LevelFrameState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
        protected abstract void Update(ref LevelState levelState, ref LevelFrameState levelFrameState);
    }
}