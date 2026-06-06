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
            public AvatarShowMask showMask = (AvatarShowMask)int.MaxValue;
            [Header("Body")]
            public float moveSpeed = 10f;
            public float dashSpeed = 50f;
            public float rotateLerpSpeed = 0.3f;
            public float dashTime = 0.2f;
            public float dashCooldown = 0.5f;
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
            [Header("Emotes")]
            public AvatarEmote emote = AvatarEmote.Default;
            public float emoteEyelidsLerpSpeed = 0.1f;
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

        private AvatarEmote _targetEmote;
        private bool _prevMove;
        
        private float _dashTime;
        private bool _initialDashHasMove;
        private float2 _initialDashDirection;
        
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
            
            _runData.showMask = _settings.showMask;
            _targetEmote.Update(_settings.emote, _settings.emoteEyelidsLerpSpeed);
            
            var inDash = _settings.dashTime >= deltaDashTime && deltaDashTime >= 0;
            var inDashEffect = _settings.dashEffectTime >= deltaDashTime && deltaDashTime >= 0;
            var squish = inDash ? _settings.dashSquish : _settings.moveSquish;
            var targetIdleAngle = math.round(_runData.avatarAngle / UtilsMath.HalfPI) * UtilsMath.HalfPI;

            float2 targetDirection;
            float targetSpeed;
            if (inDash)
            {
                if (nextMove)
                {
                    targetDirection = direction;
                    targetSpeed = _settings.dashSpeed;
                }
                else if (_initialDashHasMove)
                {
                    targetDirection = UtilsMath.GetVector(targetIdleAngle);
                    targetSpeed = _settings.dashSpeed * length;
                }
                else
                {
                    targetDirection = UtilsMath.GetVector(targetIdleAngle);
                    targetSpeed = _settings.dashSpeed;
                }
            }
            else
            {
                targetDirection = direction;
                targetSpeed = _settings.moveSpeed;
            }
            var targetMoveAngle = math.atan2(targetDirection.y, targetDirection.x);
            
            // Data
            _runData.avatarPosition += targetDirection * targetSpeed * Time.deltaTime;
            _runData.backgroundShadowOffset = _settings.backgroundShadowOffset;
            
            if (nextMove || inDash)
            {
                // if (startMove && UtilsMath.Approximately(_runData.avatarAngle, targetIdleAngle)) _runData.avatarAngle = targetMoveAngle;
                _runData.avatarAngle = UtilsMath.LerpRadians(_runData.avatarAngle, targetMoveAngle, _settings.rotateLerpSpeed);
                _runData.backgroundSquish = math.lerp(_runData.backgroundSquish, squish, _settings.squishLerpSpeed);
                
                var currentDirection = UtilsMath.GetVector(_runData.avatarAngle);
                var targetEyesPosition = currentDirection * _settings.eyesMagnitude;
                var targetEyesScale = defaults.scale;
                targetEyesScale -= _settings.eyesSquishX * math.abs(currentDirection.x);
                targetEyesScale -= _settings.eyesSquishY * math.abs(currentDirection.y);
                _runData.eyesPosition = math.lerp(_runData.eyesPosition, targetEyesPosition, _settings.eyesMoveLerpSpeed);
                _runData.eyesScale = math.lerp(_runData.eyesScale, targetEyesScale, _settings.eyesScaleLerpSpeed);

                _runData.renderMoveEffect = true;
                _runData.moveEffectStartVelocityMin = _settings.moveEffectStartVelocityMin.RotateVector(_runData.avatarAngle);
                _runData.moveEffectStartVelocityMax = _settings.moveEffectStartVelocityMax.RotateVector(_runData.avatarAngle);
            }
            else
            {
                _runData.avatarAngle = UtilsMath.LerpRadians(_runData.avatarAngle, targetIdleAngle, _settings.rotateLerpSpeed);
                if (deltaStopTime > _settings.timeSquish)
                {
                    _runData.backgroundSquish = math.lerp(_runData.backgroundSquish, 0f, _settings.squishLerpSpeed);
                }
                else
                {
                    var squishTime = math.unlerp(0f, _settings.timeSquish, deltaStopTime);
                    var squishSpring = GetSquishSpring(squishTime, _settings.squishDecay, _settings.squishFreq);
                    _runData.backgroundSquish = squish * squishSpring;
                }
                
                _runData.eyesPosition = math.lerp(_runData.eyesPosition, defaults.position, _settings.eyesMoveLerpSpeed);
                _runData.eyesScale = math.lerp(_runData.eyesScale, defaults.scale, _settings.eyesScaleLerpSpeed);
                
                _runData.renderMoveEffect = false;
                _runData.moveEffectStartVelocityMin = float2.zero;
                _runData.moveEffectStartVelocityMax = float2.zero;
            }
            _runData.textsPosition = _runData.eyesPosition;
            _runData.textsAngle = _runData.eyesAngle;
            _runData.textsScale = _runData.eyesScale;

            if (inDashEffect)
            {
                _runData.renderDashEffect = true;
                _runData.dashEffectStartVelocityMin = _settings.dashEffectStartVelocityMin.RotateVector(_runData.avatarAngle);
                _runData.dashEffectStartVelocityMax = _settings.dashEffectStartVelocityMax.RotateVector(_runData.avatarAngle);
            }
            else
            {
                _runData.renderDashEffect = false;
                _runData.dashEffectStartVelocityMin = float2.zero;
                _runData.dashEffectStartVelocityMax = float2.zero;
            }
            
            var leftHandTarget = _settings.leftHandPosition.RotateVector(_runData.avatarAngle);
            var rightHandTarget = _settings.rightHandPosition.RotateVector(_runData.avatarAngle);
            _runData.leftHandPosition = math.lerp(_runData.leftHandPosition, leftHandTarget, _settings.handsLerpSpeed);
            _runData.rightHandPosition = math.lerp(_runData.rightHandPosition, rightHandTarget, _settings.handsLerpSpeed);
            
            if (deltaBlinkTime > _settings.blinkTime)
            {
                _runData.leftUpperEyelid = _targetEmote.leftUpperEyelid;
                _runData.rightUpperEyelid = _targetEmote.rightUpperEyelid;
                
                _blinkTime = Time.time + Random.Range(_settings.randomTimeBlink.x, _settings.randomTimeBlink.y);
                // BHLogger.Log<AvatarController>($"Auto blink, currentTime: {Time.time}, nextTime: {_blinkTime}");
            }
            else if (deltaBlinkTime >= 0f)
            {
                var t = math.unlerp(0f, _settings.blinkTime, deltaBlinkTime);
                t = UtilsMath.PingPong(t, 0.5f) * 2f;
                _runData.leftUpperEyelid = math.max(t, _targetEmote.leftUpperEyelid);
                _runData.rightUpperEyelid = math.max(t, _targetEmote.rightUpperEyelid);
            }
            else
            {
                _runData.leftUpperEyelid = _targetEmote.leftUpperEyelid;
                _runData.rightUpperEyelid = _targetEmote.rightUpperEyelid;
            }
            _runData.leftLowerEyelid = _targetEmote.leftLowerEyelid;
            _runData.rightLowerEyelid = _targetEmote.rightLowerEyelid;
            
            _runData.leftEyeText = _targetEmote.leftEyeText;
            _runData.rightEyeText = _targetEmote.rightEyeText;
            _runData.textLeftTop = _targetEmote.textLeftTop;
            _runData.textLeftBottom = _targetEmote.textLeftBottom;
            _runData.textRightTop = _targetEmote.textRightTop;
            _runData.textRightBottom = _targetEmote.textRightBottom;
        }

        public void Blink()
        {
            _blinkTime = Time.time;
            // BHLogger.Log<AvatarController>($"Manual blink, time: {_blinkTime}");
        }
        public void Dash()
        {
            if (Time.time >= _dashTime + _settings.dashCooldown)
            {
                _dashTime = Time.time;
                
                var direction = (float2)_move.ReadValue<Vector2>().normalized;
                _initialDashHasMove = math.length(direction) > 0;
                _initialDashDirection = _initialDashHasMove ? float2.zero : UtilsMath.GetVector(_runData.avatarAngle);
                
                // BHLogger.Log<AvatarController>($"Dash, time: {_dashTime}");
            }
        }
        
        private static float GetSquishSpring(float x, float decay, float freq)
            => math.exp(-decay * x) * math.cos(freq * x);
    }
}