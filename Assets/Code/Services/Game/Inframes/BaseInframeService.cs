using System;
using BH.Core;
using BH.GamePlayer;
using VContainer.Unity;

namespace BH.Services.Game.Inframes
{
    public abstract class BaseInframeService : IInitializable, IDisposable, ITickable
    {
        public readonly PlayerController PlayerController;
        public readonly LevelPlayer Player;

        public bool Active { get; private set; }

        protected BaseInframeService(PlayerController playerController, LevelPlayer player)
        {
            PlayerController = playerController;
            Player = player;
        }

        public virtual void Initialize()
        {
            PlayerController.OnLevelStarted += OnLevelStarted;
            PlayerController.OnLevelStopped += OnLevelStopped;
        }
        public virtual void Dispose()
        {
            PlayerController.OnLevelStarted -= OnLevelStarted;
            PlayerController.OnLevelStopped -= OnLevelStopped;
        }
        public virtual void Tick()
        {
            if (!Active) return;
            Update(ref PlayerController.LevelState, ref Player.LevelFrameState);
        }

        protected virtual void OnLevelStarted()
        {
            if (Active) return;
            Active = true;
            Create(ref PlayerController.LevelState);
        }
        protected virtual void OnLevelStopped()
        {
            if (!Active) return;
            Active = false;
            Destroy(ref PlayerController.LevelState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
        protected abstract void Update(ref LevelState levelState, ref LevelFrameState levelFrameState);
    }
}