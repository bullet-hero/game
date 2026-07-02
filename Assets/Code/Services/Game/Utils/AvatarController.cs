using System.ComponentModel;
using System.Runtime.CompilerServices;
using BH.Core.Models;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.Services.Game.Models;
using BH.Services.Game.Services;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;
using Random = UnityEngine.Random;

namespace BH.Services.Game.Utils
{
    public class AvatarController
    {
        private readonly AvatarSettings _avatarSettings;
        private readonly LevelPlayer _player;
        private readonly PlayerService _playerService;
        private readonly GameCycleService _gameCycleService;
        private readonly AvatarService.Settings _settings;
        
        private bool _customEmote;
        private AvatarEmote _emote;
        private AvatarEmote _targetEmote;
        public AvatarRunData RunData;
        
        private bool _prevMove;
        
        private TimePoint _dashTime;
        private bool _initialDashHasMove;
        // private float2 _initialDashDirection;
        
        private TimePoint _damageTime;
        private float2 _knockoutDirection;
        
        // private TimePoint _startTime;
        private TimePoint _stopTime;
        private TimePoint _blinkTime;
        
        public AvatarController(AvatarSettings avatarSettings, LevelPlayer player,
            PlayerService playerService, GameCycleService gameCycleService)
        {
            _avatarSettings = avatarSettings;
            _player = player;
            _playerService = playerService;
            _gameCycleService = gameCycleService;
            _settings = avatarSettings.ControllerSettings;
            
            Reset();
        }
        public void Reset()
        {
            RunData = _avatarSettings.DefaultRunData;
            _emote = _avatarSettings.FallbackEmote;

            _dashTime = TimePoint.Invalid;
            _damageTime = TimePoint.Invalid;
            _stopTime = TimePoint.Invalid;
            _blinkTime = TimePoint.Invalid;
            
            ResetEmote();
        }
        public void SetEmote(AvatarEmote emote)
        {
            _customEmote = true;
            _targetEmote = emote;
        }
        public void ResetEmote()
        {
            _customEmote = false;
            _targetEmote = _avatarSettings.FallbackEmote;
            UpdateDefaultEmote();
        }
        
        public void Damage(PlayerCollisionResult collisionResult)
        {
            _damageTime = new TimePoint(_playerService.PlayerTime);
            RunData.damageEffectPosition = RunData.avatarPosition;
            
            var direction = RunData.avatarPosition - collisionResult.CollisionPoint;
            if (math.length(direction) <= math.EPSILON) // if invalid, otherwise NaN
                direction = UtilsMath.GetVector(Random.Range(0f, math.PI2));
            
            _knockoutDirection = math.normalize(direction);
        }
        public void Blink()
        {
            _blinkTime = new TimePoint(_playerService.PlayerTime);
            // BHLogger.Log<AvatarService>($"Manual blink, time: {_blinkTime}");
        }
        public void Dash(float2 direction)
        {
            var time = _playerService.PlayerTime;
            if (_dashTime.InCooldown(time, _settings.dashCooldown))
                return;
            
            _dashTime = new TimePoint(time);
            _initialDashHasMove = math.length(direction) > 0;
            // _initialDashDirection = _initialDashHasMove ? float2.zero : UtilsMath.GetVector(RunData.avatarAngle);
            // BHLogger.Log<AvatarService>($"Dash, time: {_dashTime}");
        }
        
        // TODO add shattered effect for player health via future universal texture shader, feature mask
        public void UpdateAvatar(float2 direction)
        {
            var time = _playerService.PlayerTime;
            if (!_player.LevelFrameState.FramePlayerData.Value.Controls)
                direction = float2.zero;
            var length = math.length(direction);
            
            var nextMove = length > 0;
            // var startMove = nextMove && !_prevMove;
            var stopMove = !nextMove && _prevMove;
            _prevMove = nextMove;
            
            // if (startMove) _startTime = new TimePoint(time);
            if (stopMove) _stopTime = new TimePoint(time);

            var deltaDashTime = _dashTime.GetDelta(time);
            var deltaDamageTime = _damageTime.GetDelta(time);
            // var deltaStartTime = _startTime.GetDelta(time);
            var deltaStopTime = _stopTime.GetDelta(time);
            var deltaBlinkTime = _blinkTime.GetDelta(time);
            
            RunData.showMask = _settings.showMask;
            if (!_customEmote) UpdateDefaultEmote();
            _emote.MoveTo(_targetEmote, _settings.emoteEyelidsLerpSpeed);

            var inDamage = TimePoint.IsActive(deltaDamageTime, _settings.damageTime);
            var inDash = TimePoint.IsActive(deltaDashTime, _settings.dashTime);
            RunData.renderDamageEffect = TimePoint.IsActive(deltaDamageTime, _settings.damageEffectTime);
            RunData.renderDashEffect = TimePoint.IsActive(deltaDashTime, _settings.dashEffectTime);
            
            var squish = inDash ? _settings.dashSquish : _settings.moveSquish;
            var targetIdleAngle = math.round(RunData.avatarAngle / UtilsMath.HalfPI) * UtilsMath.HalfPI;
            GetTargetMove(direction, inDamage, inDash, nextMove, targetIdleAngle, length,
                out var targetDirection, out var targetSpeed);
            var targetMoveAngle = math.atan2(targetDirection.y, targetDirection.x);
            
            // Data
            RunData.avatarPosition += targetDirection * targetSpeed * time.DeltaTime;
            RunData.backgroundShadowOffset = _settings.backgroundShadowOffset;

            var visible = _player.LevelFrameState.FramePlayerData.Value.Visible;
            var radius = _player.LevelFrameState.FramePlayerData.Value.Radius;
            RunData.avatarScale = visible ? _settings.avatarScale * radius : 0f;
            
            if (nextMove || inDash || inDamage)
            {
                RunData.avatarAngle = UtilsMath.LerpRadians(RunData.avatarAngle, targetMoveAngle, _settings.rotateLerpSpeed * time.DeltaTime);
                RunData.backgroundSquish = UtilsMath.Lerp01(RunData.backgroundSquish, squish, _settings.squishLerpSpeed * time.DeltaTime);
                
                var currentDirection = UtilsMath.GetVector(RunData.avatarAngle);
                var targetEyesPosition = currentDirection * _settings.eyesMagnitude;
                var targetEyesScale = defaults.scale;
                targetEyesScale -= _settings.eyesSquishX * math.abs(currentDirection.x);
                targetEyesScale -= _settings.eyesSquishY * math.abs(currentDirection.y);
                RunData.eyesPosition = UtilsMath.Lerp01(RunData.eyesPosition, targetEyesPosition, _settings.eyesMoveLerpSpeed * time.DeltaTime);
                RunData.eyesScale = UtilsMath.Lerp01(RunData.eyesScale, targetEyesScale, _settings.eyesScaleLerpSpeed * time.DeltaTime);

                RunData.renderMoveEffect = true;
                RunData.moveEffectStartVelocityMin = _settings.moveEffectStartVelocityMin.RotateVector(RunData.avatarAngle);
                RunData.moveEffectStartVelocityMax = _settings.moveEffectStartVelocityMax.RotateVector(RunData.avatarAngle);
            }
            else
            {
                RunData.avatarAngle = UtilsMath.LerpRadians(RunData.avatarAngle, targetIdleAngle, _settings.rotateLerpSpeed * time.DeltaTime);
                if (deltaStopTime > _settings.timeSquish)
                {
                    RunData.backgroundSquish = UtilsMath.Lerp01(RunData.backgroundSquish, 0f, _settings.squishLerpSpeed * time.DeltaTime);
                }
                else
                {
                    var squishTime = math.unlerp(0f, _settings.timeSquish, deltaStopTime);
                    var squishSpring = GetSquishSpring(squishTime, _settings.squishDecay, _settings.squishFreq);
                    RunData.backgroundSquish = squish * squishSpring;
                }
                
                RunData.eyesPosition = UtilsMath.Lerp01(RunData.eyesPosition, defaults.position, _settings.eyesMoveLerpSpeed * time.DeltaTime);
                RunData.eyesScale = UtilsMath.Lerp01(RunData.eyesScale, defaults.scale, _settings.eyesScaleLerpSpeed * time.DeltaTime);
                
                RunData.renderMoveEffect = false;
                RunData.moveEffectStartVelocityMin = float2.zero;
                RunData.moveEffectStartVelocityMax = float2.zero;
            }
            RunData.textsPosition = RunData.eyesPosition;
            RunData.textsAngle = RunData.eyesAngle;
            RunData.textsScale = RunData.eyesScale;

            if (RunData.renderDashEffect)
            {
                RunData.dashEffectStartVelocityMin = _settings.dashEffectStartVelocityMin.RotateVector(RunData.avatarAngle);
                RunData.dashEffectStartVelocityMax = _settings.dashEffectStartVelocityMax.RotateVector(RunData.avatarAngle);
            }
            else
            {
                RunData.dashEffectStartVelocityMin = float2.zero;
                RunData.dashEffectStartVelocityMax = float2.zero;
            }
            
            var leftHandTarget = _settings.leftHandPosition.RotateVector(RunData.avatarAngle);
            var rightHandTarget = _settings.rightHandPosition.RotateVector(RunData.avatarAngle);
            RunData.leftHandPosition = UtilsMath.Lerp01(RunData.leftHandPosition, leftHandTarget, _settings.handsLerpSpeed * time.DeltaTime);
            RunData.rightHandPosition = UtilsMath.Lerp01(RunData.rightHandPosition, rightHandTarget, _settings.handsLerpSpeed * time.DeltaTime);
            
            if (deltaBlinkTime > _settings.blinkTime)
            {
                RunData.leftUpperEyelid = _emote.leftUpperEyelid;
                RunData.rightUpperEyelid = _emote.rightUpperEyelid;

                var timeOffset = Random.Range(_settings.randomTimeBlink.x, _settings.randomTimeBlink.y);
                _blinkTime = new TimePoint(time, timeOffset);
            }
            else if (deltaBlinkTime >= 0f)
            {
                var t = math.unlerp(0f, _settings.blinkTime, deltaBlinkTime);
                t = UtilsMath.PingPong(t, 0.5f) * 2f;
                RunData.leftUpperEyelid = math.max(t, _emote.leftUpperEyelid);
                RunData.rightUpperEyelid = math.max(t, _emote.rightUpperEyelid);
            }
            else
            {
                RunData.leftUpperEyelid = _emote.leftUpperEyelid;
                RunData.rightUpperEyelid = _emote.rightUpperEyelid;
            }
            RunData.leftLowerEyelid = _emote.leftLowerEyelid;
            RunData.rightLowerEyelid = _emote.rightLowerEyelid;
            
            RunData.leftEyeText = _emote.leftEyeText;
            RunData.rightEyeText = _emote.rightEyeText;
            RunData.textLeftTop = _emote.textLeftTop;
            RunData.textLeftBottom = _emote.textLeftBottom;
            RunData.textRightTop = _emote.textRightTop;
            RunData.textRightBottom = _emote.textRightBottom;
        }

        private void GetTargetMove(float2 direction, bool inDamage, bool inDash, bool nextMove, float targetIdleAngle,
            float length, out float2 targetDirection, out float targetSpeed)
        {
            if (inDamage)
            {
                targetDirection = _knockoutDirection;
                targetSpeed = _settings.knockoutSpeed;
            }
            else if (inDash)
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
        }

        private void UpdateDefaultEmote()
        {
            var invProgress = 1f - _gameCycleService.GetAliveProgress();
            var upperEyelid = math.lerp(0f, _settings.deadUpperEyelid, invProgress);
            var lowerEyelid = math.lerp(0f, _settings.deadLowerEyelid, invProgress);
            
            _targetEmote.leftUpperEyelid = upperEyelid;
            _targetEmote.rightUpperEyelid = upperEyelid;
            _targetEmote.leftLowerEyelid = lowerEyelid;
            _targetEmote.rightLowerEyelid = lowerEyelid;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float GetSquishSpring(float x, float decay, float freq) => math.exp(-decay * x) * math.cos(freq * x);

        private struct TimePoint
        {
            public float Time;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TimePoint(TimeData timeData)
            {
                Time = timeData.Time;
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TimePoint(TimeData timeData, float timeOffset)
            {
                Time = timeData.Time + timeOffset;
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public TimePoint(float time)
            {
                Time = time;
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Reset()
            {
                Time = 0f;
            }
            
            public static TimePoint Default => new(0f);
            public static TimePoint Invalid => new(int.MinValue);
            
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public float GetDelta(TimeData timeData)
            {
                return timeData.Time - Time;
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool InCooldown(TimeData timeData, float cooldown)
            {
                return timeData.Time < Time + cooldown;
            }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static bool IsActive(float deltaTime, float timeActive)
            {
                return timeActive >= deltaTime && deltaTime >= 0;
            }
        }
    }
}