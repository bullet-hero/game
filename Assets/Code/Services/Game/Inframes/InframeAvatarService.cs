using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Services.Game.Models;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Logging;
using VContainer.Unity;

namespace BH.Services.Game.Inframes
{
    public class InframeAvatarService
    {
        private readonly Dictionary<int, AvatarData> _avatars;
        private int _avatarCounter;

        private readonly AvatarSettings _settings;
        private readonly PlayerService _playerService;
        private readonly GameData _gameData;
        private readonly LevelStateInframePool _inframePool;
        private readonly LevelStateBuilder _stateBuilder;
        
        public InframeAvatarService(AvatarSettings settings, PlayerService playerService,
            GameData gameData, LevelStateInframePool inframePool, LevelStateBuilder stateBuilder)
        {
            _avatars = new Dictionary<int, AvatarData>();
            _settings = settings;
            _playerService = playerService;
            _gameData = gameData;
            _inframePool = inframePool;
            _stateBuilder = stateBuilder;
        }
        
        public int CreateAvatar()
        {
            var avatarId = _avatarCounter++;
            
            var avatarData = new AvatarData();
            avatarData.TakeIds(_inframePool);
            avatarData.Add(_settings.InitData, _stateBuilder, _playerService.PlayerTime, ref _gameData.LevelState);
            avatarData.SetSkin(_settings.FallbackSkin, ref _gameData.LevelState);
            
            _avatars.Add(avatarId, avatarData);
            BHLogger.Log<InframeAvatarService>($"Create avatar {avatarId}");
            return avatarId;
        }
        public void DestroyAvatar(int avatarId)
        {
            if (!_avatars.Remove(avatarId, out var avatarData)) return;

            avatarData.Remove(_stateBuilder, ref _gameData.LevelState);
            avatarData.ReturnIds(_inframePool);
            BHLogger.Log<InframeAvatarService>($"Destroy avatar {avatarId}");
        }
        public AvatarData GetAvatar(int avatarId) => _avatars[avatarId];
    }
}