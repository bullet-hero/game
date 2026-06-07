using System.Runtime.CompilerServices;
using BH.GamePlayer.Models;
using BH.Services.Game.Models;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BH.Services.Game.Utils
{
    public class AvatarController
    {
        private readonly AvatarService.Settings _settings;
        private AvatarEmote _emote;
        public AvatarRunData RunData;
        
        private bool _prevMove;
        
        private float _dashTime;
        private bool _initialDashHasMove;
        private float2 _initialDashDirection;
        
        private float _damageTime;
        private float2 _knockoutDirection;
        
        private float _startTime;
        private float _stopTime;
        private float _blinkTime;
        
        public AvatarController(AvatarSettings avatarSettings)
        {
            _settings = avatarSettings.ControllerSettings;
            Reset(avatarSettings);
        }
        public void Reset(AvatarSettings avatarSettings)
        {
            RunData = avatarSettings.DefaultRunData;
            UpdateEmote(avatarSettings.FallbackEmote);
        }
        public void UpdateEmote(AvatarEmote emote)
        {
            _emote = emote;
        }
        
        public void Damage(PlayerCollisionResult collisionResult)
        {
            _damageTime = Time.time;
            
            var direction = RunData.avatarPosition - collisionResult.CollisionPoint;
            if (math.length(direction) <= math.EPSILON) // if invalid, otherwise NaN
                direction = UtilsMath.GetVector(Random.Range(0f, math.PI2));
            
            _knockoutDirection = math.normalize(direction);
        }
        public void Blink()
        {
            _blinkTime = Time.time;
            // BHLogger.Log<AvatarService>($"Manual blink, time: {_blinkTime}");
        }
        public void Dash(float2 direction)
        {
            if (Time.time >= _dashTime + _settings.dashCooldown)
            {
                _dashTime = Time.time;
                
                _initialDashHasMove = math.length(direction) > 0;
                _initialDashDirection = _initialDashHasMove ? float2.zero : UtilsMath.GetVector(RunData.avatarAngle);
                
                // BHLogger.Log<AvatarService>($"Dash, time: {_dashTime}");
            }
        }
        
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
            var deltaDamageTime = Time.time - _damageTime;
            var deltaStartTime = Time.time - _startTime;
            var deltaStopTime = Time.time - _stopTime;
            var deltaBlinkTime = Time.time - _blinkTime;
            
            RunData.showMask = _settings.showMask;
            _emote.Update(_emote, _settings.emoteEyelidsLerpSpeed);
            
            var inDamage = _settings.damageTime >= deltaDamageTime && deltaDamageTime >= 0;
            var inDash = _settings.dashTime >= deltaDashTime && deltaDashTime >= 0;
            var inDashEffect = _settings.dashEffectTime >= deltaDashTime && deltaDashTime >= 0;
            var squish = inDash ? _settings.dashSquish : _settings.moveSquish;
            var targetIdleAngle = math.round(RunData.avatarAngle / UtilsMath.HalfPI) * UtilsMath.HalfPI;

            GetTargetMove(direction, inDamage, inDash, nextMove, targetIdleAngle, length,
                out var targetDirection, out var targetSpeed);
            var targetMoveAngle = math.atan2(targetDirection.y, targetDirection.x);
            
            // Data
            RunData.avatarPosition += targetDirection * targetSpeed * Time.deltaTime;
            RunData.backgroundShadowOffset = _settings.backgroundShadowOffset;
            
            if (nextMove || inDash || inDamage)
            {
                RunData.avatarAngle = UtilsMath.LerpRadians(RunData.avatarAngle, targetMoveAngle, _settings.rotateLerpSpeed * Time.deltaTime);
                RunData.backgroundSquish = UtilsMath.Lerp01(RunData.backgroundSquish, squish, _settings.squishLerpSpeed * Time.deltaTime);
                
                var currentDirection = UtilsMath.GetVector(RunData.avatarAngle);
                var targetEyesPosition = currentDirection * _settings.eyesMagnitude;
                var targetEyesScale = defaults.scale;
                targetEyesScale -= _settings.eyesSquishX * math.abs(currentDirection.x);
                targetEyesScale -= _settings.eyesSquishY * math.abs(currentDirection.y);
                RunData.eyesPosition = UtilsMath.Lerp01(RunData.eyesPosition, targetEyesPosition, _settings.eyesMoveLerpSpeed * Time.deltaTime);
                RunData.eyesScale = UtilsMath.Lerp01(RunData.eyesScale, targetEyesScale, _settings.eyesScaleLerpSpeed * Time.deltaTime);

                RunData.renderMoveEffect = true;
                RunData.moveEffectStartVelocityMin = _settings.moveEffectStartVelocityMin.RotateVector(RunData.avatarAngle);
                RunData.moveEffectStartVelocityMax = _settings.moveEffectStartVelocityMax.RotateVector(RunData.avatarAngle);
            }
            else
            {
                RunData.avatarAngle = UtilsMath.LerpRadians(RunData.avatarAngle, targetIdleAngle, _settings.rotateLerpSpeed * Time.deltaTime);
                if (deltaStopTime > _settings.timeSquish)
                {
                    RunData.backgroundSquish = UtilsMath.Lerp01(RunData.backgroundSquish, 0f, _settings.squishLerpSpeed * Time.deltaTime);
                }
                else
                {
                    var squishTime = math.unlerp(0f, _settings.timeSquish, deltaStopTime);
                    var squishSpring = GetSquishSpring(squishTime, _settings.squishDecay, _settings.squishFreq);
                    RunData.backgroundSquish = squish * squishSpring;
                }
                
                RunData.eyesPosition = UtilsMath.Lerp01(RunData.eyesPosition, defaults.position, _settings.eyesMoveLerpSpeed * Time.deltaTime);
                RunData.eyesScale = UtilsMath.Lerp01(RunData.eyesScale, defaults.scale, _settings.eyesScaleLerpSpeed * Time.deltaTime);
                
                RunData.renderMoveEffect = false;
                RunData.moveEffectStartVelocityMin = float2.zero;
                RunData.moveEffectStartVelocityMax = float2.zero;
            }
            RunData.textsPosition = RunData.eyesPosition;
            RunData.textsAngle = RunData.eyesAngle;
            RunData.textsScale = RunData.eyesScale;

            if (inDashEffect)
            {
                RunData.renderDashEffect = true;
                RunData.dashEffectStartVelocityMin = _settings.dashEffectStartVelocityMin.RotateVector(RunData.avatarAngle);
                RunData.dashEffectStartVelocityMax = _settings.dashEffectStartVelocityMax.RotateVector(RunData.avatarAngle);
            }
            else
            {
                RunData.renderDashEffect = false;
                RunData.dashEffectStartVelocityMin = float2.zero;
                RunData.dashEffectStartVelocityMax = float2.zero;
            }
            
            var leftHandTarget = _settings.leftHandPosition.RotateVector(RunData.avatarAngle);
            var rightHandTarget = _settings.rightHandPosition.RotateVector(RunData.avatarAngle);
            RunData.leftHandPosition = UtilsMath.Lerp01(RunData.leftHandPosition, leftHandTarget, _settings.handsLerpSpeed * Time.deltaTime);
            RunData.rightHandPosition = UtilsMath.Lerp01(RunData.rightHandPosition, rightHandTarget, _settings.handsLerpSpeed * Time.deltaTime);
            
            if (deltaBlinkTime > _settings.blinkTime)
            {
                RunData.leftUpperEyelid = _emote.leftUpperEyelid;
                RunData.rightUpperEyelid = _emote.rightUpperEyelid;
                
                _blinkTime = Time.time + Random.Range(_settings.randomTimeBlink.x, _settings.randomTimeBlink.y);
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
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float GetSquishSpring(float x, float decay, float freq) => math.exp(-decay * x) * math.cos(freq * x);
    }
}