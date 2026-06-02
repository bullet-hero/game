using System;
using BH.Core.Utils;
using BH.SDK.Models.Enum;
using BH.Services.Game.Inframes;
using BH.Services.Game.Models;
using BH.Shared;
using BH.Shared.Logging;
using BH.Shared.Utils;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;
using Random = UnityEngine.Random;

namespace BH.Services.Game
{
    public class AvatarController : IInitializable, IDisposable
    {
        private readonly Settings _settings;
        private readonly PlayerController _playerController;
        private readonly InframeAvatarService _inframeAvatar;
        
        private readonly InputAction _move;
        private readonly InputAction _interact;
        private readonly InputAction _jump;
        private readonly InputAction _sprint;
        
        private AvatarRunData _runData;
        private int _avatarId;
        
        public AvatarController(Settings settings, PlayerController playerController, InframeAvatarService inframeAvatar)
        {
            _settings = settings;
            _playerController = playerController;
            _inframeAvatar = inframeAvatar;
            
            _move = InputSystem.actions.FindAction("Move");
            _interact = InputSystem.actions.FindAction("Interact");
            _jump = InputSystem.actions.FindAction("Jump");
            _sprint = InputSystem.actions.FindAction("Sprint");
        }
        
        [Serializable]
        public class Settings
        {
            [AllowNesting, EnumFlags]
            public AvatarShowMask showMask = (AvatarShowMask)byte.MaxValue;
            [Header("Body")]
            public float moveSpeed = 1f;
            public float dashSpeed = 5f;
            public float dashTime = 0.5f;
            public float dashCooldown = 0.5f;
            [Header("Squish")]
            public float rotateLerpSpeed = 0.1f;
            public float moveSquish = 0.1f;
            public float squishLerpSpeed = 0.2f;
            public float timeSquish = 0.5f;
            public float squishDecay = 1.5f;
            public float squishFreq = 11f;
            [Header("Eyes")]
            public float2 eyesMagnitude = new(0.15f, 0.2f);
            public float2 eyesSquish = new(0.2f, 0.2f);
            public float eyesMoveLerpSpeed = 0.1f;
            public float eyesScaleLerpSpeed = 0.1f;
            [Header("Eyelids")]
            public float2 randomTimeBlink = new(3f, 5f);
            public float blinkTime = 0.2f;
            [Header("Hands")]
            public float2 leftHandPosition = new(0f, 0f);
            public float2 rightHandPosition = new(0f, 0f);
            public float handsLerpSpeed = 0.1f;
            [Space]
            public AvatarRunData defaultData = AvatarRunData.Default;
        }
        
        public void Initialize()
        {
            _playerController.OnLevelLoaded += OnLevelLoaded;
            _playerController.OnLevelUnloaded += OnLevelUnloaded;
            _playerController.OnLevelSimulated += OnLevelSimulated;
            
            _interact.performed += InteractOnPerformed;
            _jump.performed += JumpOnPerformed;
            _sprint.performed += SprintOnPerformed;
        }
        public void Dispose()
        {
            _playerController.OnLevelLoaded -= OnLevelLoaded;
            _playerController.OnLevelUnloaded -= OnLevelUnloaded;
            _playerController.OnLevelSimulated -= OnLevelSimulated;
            
            _interact.performed -= InteractOnPerformed;
            _jump.performed -= JumpOnPerformed;
            _sprint.performed -= SprintOnPerformed;
        }

        private void OnLevelLoaded()
        {
            _avatarId = _inframeAvatar.CreateAvatar();
            _runData = _settings.defaultData;
        }
        private void OnLevelUnloaded()
        {
            _inframeAvatar.DestroyAvatar(_avatarId);
        }
        private void OnLevelSimulated()
        {
            var direction = _move.ReadValue<Vector2>().normalized;
            UpdateAvatar(direction);
            
            var avatarData = _inframeAvatar.GetAvatar(_avatarId);
            avatarData.SetRun(_runData, ref _playerController.LevelState);
        }
        
        private void InteractOnPerformed(InputAction.CallbackContext ctx)
        {
            Blink();
        }
        private void JumpOnPerformed(InputAction.CallbackContext ctx)
        {
            Dash();
        }
        private void SprintOnPerformed(InputAction.CallbackContext ctx)
        {
            Dash();
        }
        
        private bool _prevMove;
        
        private float _dashTime;
        private float _startTime;
        private float _stopTime;
        private float _blinkTime;
        
        public void UpdateAvatar(float2 direction)
        {
            var length = math.length(direction);
            
            var nextMove = length > 0;
            var startMove = nextMove && !_prevMove;
            var stopMove = !nextMove && _prevMove;
            _prevMove = nextMove;
            
            if (startMove) _startTime = Time.time;
            if (stopMove) _stopTime = Time.time;

            var deltaDashTime = Time.time - _dashTime;
            var deltaStartTime = Time.time - _startTime;
            var deltaStopTime = Time.time - _stopTime;
            var deltaBlinkTime = Time.time - _blinkTime;
            
            // Data
            _runData.showMask = _settings.showMask;
            
            var targetMoveAngle = math.atan2(direction.y, direction.x);
            var targetIdleAngle = math.round(_runData.avatarAngle / UtilsMath.HalfPI) * UtilsMath.HalfPI;

            if (_settings.dashTime >= deltaDashTime && deltaDashTime >= 0) // in dash
            {
                var dashDirection = nextMove ? direction : UtilsMath.GetVector(_runData.avatarAngle);
                _runData.avatarPosition += dashDirection * _settings.dashSpeed * Time.deltaTime;
            }
            else
            {
                _runData.avatarPosition += direction * _settings.moveSpeed * Time.deltaTime;
            }
            
            if (nextMove)
            {
                // if (startMove && UtilsMath.Approximately(_runData.avatarAngle, targetIdleAngle)) _runData.avatarAngle = targetMoveAngle;
                _runData.avatarAngle = UtilsMath.LerpRadians(_runData.avatarAngle, targetMoveAngle, _settings.rotateLerpSpeed);
                _runData.backgroundSquish = math.lerp(_runData.backgroundSquish, _settings.moveSquish, _settings.squishLerpSpeed);
                
                var currentDirection = UtilsMath.GetVector(_runData.avatarAngle);
                var targetEyesPosition = currentDirection * _settings.eyesMagnitude;
                var targetEyesScale = defaults.scale - math.abs(currentDirection) * _settings.eyesSquish;
                _runData.eyesPosition = math.lerp(_runData.eyesPosition, targetEyesPosition, _settings.eyesMoveLerpSpeed);
                _runData.eyesScale = math.lerp(_runData.eyesScale, targetEyesScale, _settings.eyesScaleLerpSpeed);
            }
            else
            {
                _runData.avatarAngle = UtilsMath.LerpRadians(_runData.avatarAngle, targetIdleAngle, _settings.rotateLerpSpeed);
                if (deltaStopTime > _settings.timeSquish)
                {
                    _runData.backgroundSquish = 0f;
                }
                else
                {
                    var squishTime = math.unlerp(0f, _settings.timeSquish, deltaStopTime);
                    var squishSpring = GetSquishSpring(squishTime, _settings.squishDecay, _settings.squishFreq);
                    _runData.backgroundSquish = _settings.moveSquish * squishSpring;
                }
                
                _runData.eyesPosition = math.lerp(_runData.eyesPosition, defaults.position, _settings.eyesMoveLerpSpeed);
                _runData.eyesScale = math.lerp(_runData.eyesScale, defaults.scale, _settings.eyesScaleLerpSpeed);
            }
            
            var leftHandTarget = _settings.leftHandPosition.RotateVector(_runData.avatarAngle);
            var rightHandTarget = _settings.rightHandPosition.RotateVector(_runData.avatarAngle);
            _runData.leftHandPosition = math.lerp(_runData.leftHandPosition, leftHandTarget, _settings.handsLerpSpeed);
            _runData.rightHandPosition = math.lerp(_runData.rightHandPosition, rightHandTarget, _settings.handsLerpSpeed);
            
            if (deltaBlinkTime > _settings.blinkTime)
            {
                _runData.leftUpperEyelid = _runData.rightUpperEyelid = 0f;
                _blinkTime = Time.time + Random.Range(_settings.randomTimeBlink.x, _settings.randomTimeBlink.y);
                BHLogger.Log<AvatarController>($"Auto blink, currentTime: {Time.time}, nextTime: {_blinkTime}");
            }
            else if (deltaBlinkTime >= 0f)
            {
                var t = math.unlerp(0f, _settings.blinkTime, deltaBlinkTime);
                t = UtilsMath.PingPong(t, 0.5f) * 2f;
                _runData.leftUpperEyelid = _runData.rightUpperEyelid = t;
            }
            
            // TODO hands
            // TODO emotes
        }

        public void Blink()
        {
            _blinkTime = Time.time;
            BHLogger.Log<AvatarController>($"Manual blink, time: {_blinkTime}");
        }
        public void Dash()
        {
            if (Time.time >= _dashTime + _settings.dashCooldown)
            {
                _dashTime = Time.time;
                BHLogger.Log<AvatarController>($"Dash, time: {_dashTime}");
            }
        }
        
        private static float GetSquishSpring(float x, float decay, float freq)
            => math.exp(-decay * x) * math.cos(freq * x);
    }
}