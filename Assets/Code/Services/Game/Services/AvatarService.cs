using System;
using BH.GamePlayer;
using BH.Services.Game.Models;
using BH.Services.Game.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using NaughtyAttributes;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace BH.Services.Game.Services
{
    public class AvatarService : IInitializable, IDisposable
    {
        private readonly AvatarController _controller;
        private readonly AvatarSettings _avatarSettings;
        private readonly PlayerService _playerService;
        private readonly GameData _gameData;
        private readonly GameCycleService _gameCycleService;
        private readonly LevelPlayer _player;
        private readonly InframeAvatarService _inframeAvatar;
        
        private readonly InputAction _move;
        private readonly InputAction _interact;
        private readonly InputAction _jump;
        private readonly InputAction _sprint;
        
        private readonly CompositeDisposable _disposables = new();
        
        private int _avatarId;

        private float2 Direction => _move.ReadValue<Vector2>().normalized;
        
        public AvatarService(AvatarSettings settings, PlayerService playerService, GameData gameData,
            GameCycleService gameCycleService, LevelPlayer player, InframeAvatarService inframeAvatar)
        {
            _controller = new AvatarController(settings, player, playerService, gameCycleService);
            _avatarSettings = settings;
            _playerService = playerService;
            _gameData = gameData;
            _gameCycleService = gameCycleService;
            _player = player;
            _inframeAvatar = inframeAvatar;
            
            _move = InputSystem.actions.FindAction("Move");
            _interact = InputSystem.actions.FindAction("Interact");
            _jump = InputSystem.actions.FindAction("Jump");
            _sprint = InputSystem.actions.FindAction("Sprint");
        }
        
        public void Initialize()
        {
            _playerService.LevelInitialized.Subscribe(_ => OnLevelInitialized()).AddTo(_disposables);
            _playerService.LevelDisposed.Subscribe(_ => OnLevelDisposed()).AddTo(_disposables);
            _playerService.LevelStarted.Subscribe(_ => OnLevelStarted()).AddTo(_disposables);
            _playerService.LevelStopped.Subscribe(_ => OnLevelStopped()).AddTo(_disposables);
            _playerService.LevelSimulated.Subscribe(OnLevelSimulated).AddTo(_disposables);
            
            _interact.SubscribePerformed(InteractOnPerformed).AddTo(_disposables);
            _jump.SubscribePerformed(JumpOnPerformed).AddTo(_disposables);
            _sprint.SubscribePerformed(SprintOnPerformed).AddTo(_disposables);
            
            _gameCycleService.GameDamage.Subscribe(_controller.Damage).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }

        private void OnLevelInitialized()
        {
            
        }
        private void OnLevelDisposed()
        {
            
        }
        private void OnLevelStarted()
        {
            _controller.Reset();
            _avatarId = _inframeAvatar.CreateAvatar();
        }
        private void OnLevelStopped()
        {
            _player.OverlapDetectionProvider.UpdateOverlap(float2.zero, 0f);
            _inframeAvatar.DestroyAvatar(_avatarId);
        }
        private void OnLevelSimulated(bool frameChanged)
        {
            if (!_playerService.AllowInput) return;
            
            _controller.UpdateAvatar(Direction);

            var radius = _controller.RunData.avatarScale * _avatarSettings.ControllerSettings.collisionScale;
            _player.OverlapDetectionProvider.UpdateOverlap(_controller.RunData.avatarPosition, radius);
            
            var avatarData = _inframeAvatar.GetAvatar(_avatarId);
#if DEBUG // useful for debug purposes
            avatarData.SetInitData(_avatarSettings.InitData, ref _gameData.LevelState);
            avatarData.SetSkin(_avatarSettings.FallbackSkin, ref _gameData.LevelState);
#endif
            avatarData.SetRun(_controller.RunData, ref _gameData.LevelState);
        }

        private void InteractOnPerformed(InputAction.CallbackContext ctx)
        {
            if (!_playerService.AllowInput) return;
            _controller.Blink();
        }
        private void JumpOnPerformed(InputAction.CallbackContext ctx)
        {
            if (!_playerService.AllowInput) return;
            _controller.Dash(Direction);
        }

        private void SprintOnPerformed(InputAction.CallbackContext ctx)
        {
            if (!_playerService.AllowInput) return;
            _controller.Dash(Direction);
        }
        
        [Serializable]
        public class Settings
        {
            [AllowNesting, EnumFlags]
            public AvatarShowMask showMask = (AvatarShowMask)int.MaxValue;
            public float avatarScale = 0.5f;
            public float collisionScale = 0.5f;
            [Header("Body")]
            public float moveSpeed = 10f;
            public float dashSpeed = 50f;
            public float rotateLerpSpeed = 0.3f;
            public float dashTime = 0.2f;
            public float dashCooldown = 0.5f;
            [Header("Health")]
            public float deadUpperEyelid = 0.4f;
            public float deadLowerEyelid = 0.3f;
            [Header("Squish")]
            public float moveSquish = 0.15f;
            public float dashSquish = 0.35f;
            public float squishLerpSpeed = 0.15f;
            public float timeSquish = 0.3f;
            public float squishDecay = 0.01f;
            public float squishFreq = 11f;
            [Header("Eyes")]
            public float2 eyesMagnitude = new(0.175f, 0.2f);
            public float2 eyesSquishX = new(0.2f, 0.1f);
            public float2 eyesSquishY = new(0.1f, 0.2f);
            public float eyesMoveLerpSpeed = 0.25f;
            public float eyesScaleLerpSpeed = 0.25f;
            [Header("Eyelids")]
            public float2 randomTimeBlink = new(3f, 5f);
            public float blinkTime = 0.2f;
            [Header("Hands")]
            public float2 leftHandPosition = new(-0.25f, 0.55f);
            public float2 rightHandPosition = new(-0.25f, -0.55f);
            public float handsLerpSpeed = 0.1f;
            [Header("Shadows")]
            public float2 backgroundShadowOffset = new(0.1f, -0.1f);
            [Header("Effects")]
            public float2 moveEffectStartVelocityMin = new(-2f, 2f);
            public float2 moveEffectStartVelocityMax = new(-4f, -2f);
            public float dashEffectTime = 0.4f;
            public float2 dashEffectStartVelocityMin = new(-2f, 2f);
            public float2 dashEffectStartVelocityMax = new(-4f, -2f);
            public float damageEffectTime = 0.1f;
            [Header("Emotes")]
            public float emoteEyelidsLerpSpeed = 0.1f;
            [Header("Collision")]
            public float knockoutSpeed = 2f;
            public float damageTime = 0.3f;
        }
    }
}