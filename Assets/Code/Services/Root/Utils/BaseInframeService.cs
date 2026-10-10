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
        private bool _hidden;

        protected BaseInframeService(GameData gameData, LevelPlayer player)
        {
            GameData = gameData;
            Player = player;
        }

        public virtual void Initialize()
        {
            Create(ref GameData.LevelState);
        }

        // IDEMPOTENT ON PURPOSE: VContainer and a holder (MenuBackgroundService) may both dispose, and
        // Destroy twice returns pooled ObjectIds twice, corrupting the pool instead of throwing.
        public virtual void Dispose()
        {
            if (_disposed) return;

            _disposed = true;
            if (!GameData.LevelState.Initialized) return;

            // Already torn down - a hidden service has no objects left to release, and Destroy is
            // what released them (see Hidden). Same reason the flag above exists: the pools hand
            // ids back, and returning one twice corrupts the pool rather than throwing.
            if (_hidden) return;

            Destroy(ref GameData.LevelState);
        }

        // Same teardown gate on the read path: Play-mode exit destroys scopes in undefined order, so Tick can
        // run after LevelState (GameData) or LevelFrameState (LevelPlayer) is gone - an
        // ObjectDisposedException storm.

        // Hiding is Destroy/Create, not a draw flag: an inframe object IS its LevelState entry. Create and
        // Destroy must stay symmetric, since a hidden service reruns both on the next press. Default false:
        // the two cameras must never be torn down mid-session.

        /// <summary> Whether this service's inframe objects should exist right now. </summary>
        protected virtual bool Hidden => false;

        public virtual void Tick()
        {
            if (_disposed) return;
            if (!GameData.LevelState.Initialized) return;
            if (!Player.LevelFrameState.Initialized) return;

            var hidden = Hidden;
            if (hidden != _hidden)
            {
                _hidden = hidden;
                if (hidden) Destroy(ref GameData.LevelState);
                else Create(ref GameData.LevelState);
            }

            if (hidden) return;

            Update(ref GameData.LevelState, ref Player.LevelFrameState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
        protected abstract void Update(ref LevelState levelState, ref LevelFrameState levelFrameState);
    }
}