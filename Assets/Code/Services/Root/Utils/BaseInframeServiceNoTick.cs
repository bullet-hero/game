using System;
using BH.Core;
using BH.Services.Shared;
using VContainer.Unity;

namespace BH.Services.Root.Utils
{
    public abstract class BaseInframeServiceNoTick : IInitializable, IDisposable
    {
        public readonly GameData GameData;
        
        protected BaseInframeServiceNoTick(GameData gameData)
        {
            GameData = gameData;
        }

        public virtual void Initialize()
        {
            Create(ref GameData.LevelState);
        }
        public virtual void Dispose()
        {
#if UNITY_EDITOR
            if (!GameData.LevelState.Initialized) return;
#endif
            Destroy(ref GameData.LevelState);
        }

        protected abstract void Create(ref LevelState levelState);
        protected abstract void Destroy(ref LevelState levelState);
    }
}