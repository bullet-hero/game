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

            // Already torn down - a hidden service has no objects left to release, and Destroy is
            // what released them (see Hidden). Same reason the flag above exists: the pools hand
            // ids back, and returning one twice corrupts the pool rather than throwing.
            if (_hidden) return;

            Destroy(ref GameData.LevelState);
        }

        // The same teardown-order gate Dispose carries, on the read path as well. Play-mode exit
        // destroys every LifetimeScope's GameObject in an order Unity does not define, so RootScope
        // can dispose LevelPlayer while this child-scope service is still being ticked by
        // VContainer's PlayerLoopRunner - and _disposed is about THIS service, saying nothing about
        // the state it reads. Both halves are checked because two different objects own them:
        // LevelState belongs to GameData, LevelFrameState to LevelPlayer, and either can go first.
        // Without it an overlay reads a deallocated NativeArray on every frame between the two
        // teardowns, which surfaces as an ObjectDisposedException storm rather than as anything
        // naming the order that caused it.

        // HIDING IS DESTROY/CREATE, NOT A DRAW FLAG, and it can be because that is already what
        // every overlay here does when its own mode is switched off - GridOverlayService releases
        // its whole run the moment the grid is off, and rebuilds it from the viewport when it comes
        // back. An inframe object IS its entry in LevelState; there is no separate "drawn" bit to
        // clear, and adding one would be a second answer to a question Create/Destroy already
        // answers. The pair has to stay symmetric for it: whatever Create allocates or subscribes,
        // Destroy releases or clears, since a hidden service runs both again on the next press.
        //
        // Default false, so every service that does not opt in is untouched - which includes the
        // two that must never be torn down mid-session, the cameras.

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