using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Services.Game.Models;
using BH.Shared.Logging;
using VContainer.Unity;

namespace BH.Services.Game.Inframes
{
    public class InframeAvatarService : ITickable
    {
        private readonly Dictionary<int, AvatarData> _avatars;
        private int _avatarCounter;

        private readonly Settings _settings;
        private readonly PlayerController _playerController;
        private readonly LevelStateInframePool _inframePool;
        private readonly LevelStateBuilder _stateBuilder;
        
        public InframeAvatarService(Settings settings, PlayerController playerController,
            LevelStateInframePool inframePool, LevelStateBuilder stateBuilder)
        {
            _avatars = new Dictionary<int, AvatarData>();
            _settings = settings;
            _playerController = playerController;
            _inframePool = inframePool;
            _stateBuilder = stateBuilder;
        }

        [Serializable]
        public class Settings
        {
            public AvatarInitData transforms = AvatarInitData.Default;
            public AvatarSkin skin = AvatarSkin.Default;
        }

        public int CreateAvatar()
        {
            var avatarId = _avatarCounter++;
            
            var avatarData = new AvatarData();
            avatarData.TakeIds(_inframePool);
            avatarData.Add(_settings.transforms, _stateBuilder, ref _playerController.LevelState);
            avatarData.SetInitData(_settings.transforms, ref _playerController.LevelState);
            avatarData.SetSkin(_settings.skin, ref _playerController.LevelState);
            
            _avatars.Add(avatarId, avatarData);
            BHLogger.Log<InframeAvatarService>($"Create avatar {avatarId}");
            return avatarId;
        }
        public void DestroyAvatar(int avatarId)
        {
            if (!_avatars.Remove(avatarId, out var avatarData)) return;

            avatarData.Remove(_stateBuilder, ref _playerController.LevelState);
            avatarData.ReturnIds(_inframePool);
            BHLogger.Log<InframeAvatarService>($"Destroy avatar {avatarId}");
        }
        public AvatarData GetAvatar(int avatarId) => _avatars[avatarId];
        
        public void Tick()
        {
            foreach (var avatarData in _avatars.Values)
                avatarData.SetSkin(_settings.skin, ref _playerController.LevelState);
        }
    }
}