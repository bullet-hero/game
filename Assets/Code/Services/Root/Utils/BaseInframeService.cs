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

        private bool _disposed;

        protected BaseInframeService(GameData gameData, LevelPlayer player)
        {
            GameData = gameData;
            Player = player;
        }

        public virtual void Initialize()
        {
            Create(ref GameData.LevelState);
        }

        // IDEMPOTENT ON PURPOSE. An inframe service can have two owners at once - VContainer, which
        // disposes every IDisposable it built, and whatever holds it (Services.Menu's
        // MenuBackgroundService switches one background off and hands the scope the same instance to
        // tear down). Destroy releases pooled ObjectIds, so running it twice returns ids that were
        // already returned, which corrupts the pool rather than throwing.
        public virtual void Dispose()
        {
            if (_disposed) return;

            _disposed = true;
            if (!GameData.LevelState.Initialized) return;

            Destroy(ref GameData.LevelState);
        }

        public virtual void Tick()
        {
            if (_disposed) return;

            Update(ref GameData.LevelState, ref Player.LevelFrameState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
        protected abstract void Update(ref LevelState levelState, ref LevelFrameState levelFrameState);
    }
}