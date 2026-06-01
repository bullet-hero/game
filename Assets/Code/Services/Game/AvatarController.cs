using System;
using BH.Services.Game.Inframes;
using VContainer.Unity;

namespace BH.Services.Game
{
    public class AvatarController : IInitializable, ITickable, IDisposable
    {
        private readonly PlayerController _playerController;
        private readonly InframeAvatarService _inframeAvatar;
        private int _avatarId;
        
        public AvatarController(PlayerController playerController, InframeAvatarService inframeAvatar)
        {
            _playerController = playerController;
            _inframeAvatar = inframeAvatar;
        }
        
        public void Initialize()
        {
            _playerController.OnLevelStarted += OnLevelStarted;
            _playerController.OnLevelStopped += OnLevelStopped;
        }
        public void Dispose()
        {
            _playerController.OnLevelStarted -= OnLevelStarted;
            _playerController.OnLevelStopped -= OnLevelStopped;
        }
        public void Tick()
        {
            
        }

        private void OnLevelStarted()
        {
            _avatarId = _inframeAvatar.CreateAvatar(ref _playerController.LevelState);
        }
        private void OnLevelStopped()
        {
            _inframeAvatar.DestroyAvatar(_avatarId, ref _playerController.LevelState);
        }
    }
}