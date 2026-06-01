using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GamePlayer;
using BH.Services.Game.Models;
using BH.Shared.Logging;

namespace BH.Services.Game.Inframes
{
    public class InframeAvatarService : IInframeService
    {
        private readonly Dictionary<int, AvatarData> _avatars;
        private int _avatarCounter;

        private readonly Settings _settings;
        private readonly LevelStateInframePool _inframePool;
        private readonly LevelStateBuilder _stateBuilder;

        public bool Active { get; private set; }
        
        public InframeAvatarService(Settings settings, LevelStateInframePool inframePool, LevelStateBuilder stateBuilder)
        {
            _avatars = new Dictionary<int, AvatarData>();
            _settings = settings;
            _inframePool = inframePool;
            _stateBuilder = stateBuilder;
        }

        [Serializable]
        public class Settings
        {
            public AvatarTransformData transforms = AvatarTransformData.Default;
            public AvatarSkin skin = AvatarSkin.Default;
            public AvatarRunData runData;
        }

        public int CreateAvatar(ref LevelState levelState)
        {
            var avatarId = _avatarCounter++;
            var avatarData = new AvatarData();
            avatarData.TakeIds(_inframePool);
            avatarData.Add(_settings.transforms, _stateBuilder, ref levelState);
            _avatars.Add(avatarId, avatarData);
            BHLogger.Log<InframeAvatarService>($"Create avatar {avatarId}");
            return avatarId;
        }
        public void DestroyAvatar(int avatarId, ref LevelState levelState)
        {
            if (!_avatars.Remove(avatarId, out var avatarData)) return;

            avatarData.Remove(_stateBuilder, ref levelState);
            avatarData.ReturnIds(_inframePool);
            BHLogger.Log<InframeAvatarService>($"Destroy avatar {avatarId}");
        }
        
        public void Create(ref LevelState levelState)
        {
            if (Active) return;
            Active = true;
            
        }
        public void Destroy(ref LevelState levelState)
        {
            if (!Active) return;
            Active = false;
        }
        public void Update(ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            if (!Active) return;

            foreach (var avatarData in _avatars.Values)
            {
                // avatarData.SetTransforms(_settings.transforms, ref levelState);
                avatarData.SetSkin(_settings.skin, ref levelState);
                avatarData.SetRun(_settings.runData, ref levelState);
            }
        }
    }
}