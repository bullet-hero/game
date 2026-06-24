using System;
using BH.Core;
using BH.GamePlayer;
using BH.Services.Shared;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    public abstract class BaseInframeService : IInitializable, IDisposable, ITickable
    {
        public readonly GameData GameData;
        public readonly LevelPlayer Player;
        
#if UNITY_EDITOR
        private bool _disposed;
#endif
        
        protected BaseInframeService(GameData gameData, LevelPlayer player)
        {
            GameData = gameData;
            Player = player;
        }

        public virtual void Initialize()
        {
            Create(ref GameData.LevelState);
        }
        public virtual void Dispose()
        {
#if UNITY_EDITOR
            _disposed = true;
            if (!GameData.LevelState.Initialized) return;
#endif
            Destroy(ref GameData.LevelState);
        }
        public virtual void Tick()
        {
#if UNITY_EDITOR
            if (_disposed) return;
#endif
            Update(ref GameData.LevelState, ref Player.LevelFrameState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
        protected abstract void Update(ref LevelState levelState, ref LevelFrameState levelFrameState);
    }
}