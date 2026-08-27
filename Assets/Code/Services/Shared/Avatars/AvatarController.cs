using System;
using System.Runtime.CompilerServices;
using BH.Core.Models;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.Shared;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BH.Services.Shared.Avatars
{
    public class AvatarController
    {
        private readonly AvatarSettings _avatarSettings;
        private readonly GameData _gameData;
        private readonly LevelPlayer _player;
        private readonly GameCycleService _gameCycleService;
        private readonly Settings _settings;

        private bool _customEmote;
        private AvatarEmote _emote;
        private AvatarEmote _targetEmote;
        public AvatarRunData RunData;

        private bool _prevMove;

        /// <summary> How close to a cursor counts as standing on it, in world units. Well under what a
        /// player can see (the avatar is ~0.5 across) and well over the noise a resting stick, a moving
        /// camera or a pointer between two pixels can produce. </summary>
        private const float ArrivedDistance = 0.01f;

        private TimePoint _dashTime;
        private bool _initialDashHasMove;
        private float2 _dashDirection;

        private TimePoint _damageTime;
        private float2 _knockoutDirection;

        // private TimePoint _startTime;
        private TimePoint _stopTime;
        private TimePoint _blinkTime;

        public AvatarController(AvatarSettings avatarSettings, GameData gameData,
            LevelPlayer player, GameCycleService gameCycleService)
        {
            _avatarSettings = avatarSettings;
            _gameData = gameData;
            _player = player;
            _gameCycleService = gameCycleService;
            _settings = avatarSettings.ControllerSettings;

            Reset();
        }

        /// <summary> The avatar's own collision radius this frame - what ClampToCameraView bounds it by,
        /// and what the control cursor is bounded by so it can never ask for a place the avatar is not
        /// allowed to stand. Zero while the avatar is hidden, exactly as its own clamp reads it. </summary>
        public float CollisionRadius => RunData.avatarScale * _settings.collisionScale;

        // Taking damage is THREE stages, and only the first two are states this type holds - the third
        // is an EDGE, so nothing here runs for it and whoever needs it watches InDamage fall:
        //
        //   1. the hit itself       - Damage(), one call, records when and which way. See its own note.
        //   2. the uncontrolled fly - InDamage, the [damageTime] window, where GetTargetMove drives the
        //                             knockback and ignores every input, dash included.
        //   3. control returns      - the frame InDamage goes false. There is no third method, because
        //                             there is nothing to remember: the ordinary branch simply applies
        //                             again from that frame on.
        //
        // The control layer is the one consumer that needs all three at once - it hides the in-world
        // cursor for the length of the window and puts it back under the avatar at the end, since the
        // avatar visibly refuses to chase it throughout. See Controls/CursorDamageGate.

        /// <summary> Whether the avatar is inside the uncontrolled knockback window - stage 2. </summary>
        public bool InDamage
            => TimePoint.IsActive(_damageTime.GetDelta(_gameData.PlayerTime), _settings.damageTime);

        // STAGE 3 IS AN EDGE AND THIS IS THE ONLY WAY TO SEE HOW LONG AGO IT WAS. `InDamage` covers
        // the knockback, during which every input is ignored - so a consumer that wants to act on
        // "I have just been hit" cannot use it: by the time it can act, the flag is already false.
        // TimePoint.Invalid sits at int.MinValue, so this reads as an enormous number before the first
        // hit of a run and needs no separate "never" case.

        /// <summary> Seconds since the last hit landed, counting the knockback window. </summary>
        public float SinceDamage => _damageTime.GetDelta(_gameData.PlayerTime);

        // A dash grants i-frames, and that is a rule of the game rather than a detail of this type:
        // levels are authored around crossing a solid obstacle by dashing through it, which the speed
        // alone could only ever achieve by tunnelling past a thin one between two collision samples.
        //
        // The window is its OWN setting rather than dashTime, because "how far a dash travels" and "how
        // long you are safe" are two feel decisions and tuning one must not silently retune the other -
        // a window longer than the dash is a landing grace, and a window of 0 is the global off switch.
        //
        // Nothing here ENFORCES it. What consumes it is the avatar service, which stops asking the
        // collision pass about an avatar that is not there to be hit; CircleCollisionData.IsValid's
        // Radius > 0 test is the mechanism, and it is cheaper than a verdict GameCycleService would
        // have to reach - an i-framed frame skips the whole CollisionCircleShapeJob dispatch. It also
        // keeps GameCycleService.DamageTimeout what it is, a debounce on the RESPONSE, which has to
        // keep receiving the collision it is debouncing.

        /// <summary> Whether the avatar is inside its dash's movement window. </summary>
        public bool InDash
            => TimePoint.IsActive(_dashTime.GetDelta(_gameData.PlayerTime), _settings.dashTime);

        /// <summary> Whether the avatar currently cannot be hit at all. </summary>
        public bool InInvulnerability
            => IsInvulnerable(_dashTime.GetDelta(_gameData.PlayerTime), _settings.dashInvulnerabilityTime);

        /// <summary> Whether a dash asked for right now would be taken rather than swallowed by the
        /// cooldown. </summary>
        public bool CanDash => !_dashTime.InCooldown(_gameData.PlayerTime, _settings.dashCooldown);

        /// <summary> How long a dash keeps the avatar untouchable, in seconds. 0 means never. </summary>
        public float DashInvulnerabilityTime => _settings.dashInvulnerabilityTime;

        /// <summary> The window test on its own, so it is reachable from a test that cannot build a
        /// LevelPlayer. A window of 0 means the feature is off, which IsActive alone would read as
        /// "invulnerable on the launch frame". </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsInvulnerable(float dashDelta, float window)
            => window > 0f && TimePoint.IsActive(dashDelta, window);

        public void Reset()
        {
            RunData = _avatarSettings.DefaultRunData;
            _emote = _avatarSettings.FallbackEmote;
            _dashDirection = float2.zero;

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

        // Stage 1: the moment of the hit, and the only frame anything about it is measured. The
        // direction is captured ONCE rather than re-aimed per frame for two reasons - a shove re-aimed
        // at its source every frame becomes a chase, and the source is ordinary level content that may
        // be gone a frame later, leaving nothing to aim away from.

        /// <summary> Opens a damage window: the avatar is shoved away from the collision point and stops
        /// answering input until <see cref="InDamage"/> falls again. </summary>
        public void Damage(CollisionResult collisionResult)
        {
            _damageTime = new TimePoint(_gameData.PlayerTime);
            RunData.damageEffectPosition = RunData.avatarPosition;

            var direction = RunData.avatarPosition - collisionResult.CollisionPoint;
            if (math.length(direction) <= math.EPSILON) // if invalid, otherwise NaN
                direction = BHMath.GetVector(Random.Range(0f, math.PI2));

            _knockoutDirection = math.normalize(direction);
        }

        public void Blink()
        {
            _blinkTime = new TimePoint(_gameData.PlayerTime);
            // BHLogger.Log<AvatarService>($"Manual blink, time: {_blinkTime}");
        }

        /// <summary> Starts a dash, unless the cooldown swallows it. </summary>
        /// <returns> Whether the dash was actually taken - which is also when the i-frame window
        /// opened, so a caller reasoning about its own safety reads this rather than assuming. </returns>
        public bool Dash(float2 direction)
        {
            var time = _gameData.PlayerTime;
            if (_dashTime.InCooldown(time, _settings.dashCooldown))
                return false;

            var length = math.length(direction);

            _dashTime = new TimePoint(time);
            _initialDashHasMove = length > 0;
            _dashDirection = _initialDashHasMove ? direction / length : float2.zero;
            // BHLogger.Log<AvatarService>($"Dash, time: {_dashTime}");
            return true;
        }

        // Cursor modes are a CHASE, not a snap: the avatar drives towards the cursor at its ordinary
        // moveSpeed and lags behind a fast mouse. Everything below the first few lines is therefore
        // unchanged from the direction-only version - a cursor is turned into a direction plus a
        // distance here, once, and the rest of the method never learns which mode produced it.
        //
        // The step clamp (never move further than the remaining distance) is what makes the avatar stop
        // ON the cursor instead of oscillating around it, and it is deliberately SKIPPED during a dash:
        // a dash covers dashSpeed * dashTime by design, and clamping it to the distance left would make
        // a dash with the cursor nearby do nothing at all - which also destroys the fixed dash distance
        // the whole dashSpeed/dashTime balance is built on.
        //
        // Skipping the clamp is not enough on its own, which is why a dash keeps the direction it was
        // LAUNCHED with instead of re-aiming at the cursor every frame: the cursor is a point the avatar
        // is already closing on, so a re-aimed dash reverses the moment it overshoots and spends the rest
        // of dashTime oscillating around it, covering nothing. That made a cursor dash useless - the very
        // thing the direction-mode dash it has to match does in one burst.

        // TODO add shattered effect for player health via future universal texture shader, feature mask
        public void UpdateAvatar(in AvatarInput input)
        {
            var time = _gameData.PlayerTime;
            var frameData = _player.LevelFrameState.FramePlayerData.Value;
            var controlsEnabled = frameData.Controls;

            var deltaDashTime = _dashTime.GetDelta(time);
            var inDash = TimePoint.IsActive(deltaDashTime, _settings.dashTime);

            var direction = controlsEnabled ? input.Direction : float2.zero;
            var length = math.length(direction);

            var hasTarget = controlsEnabled && input.HasTarget;
            var distanceToTarget = 0f;
            var arrived = false;

            if (hasTarget && inDash && _initialDashHasMove)
            {
                direction = _dashDirection;
                length = 1f;
            }
            else if (hasTarget)
            {
                var toTarget = input.Target - RunData.avatarPosition;
                distanceToTarget = math.length(toTarget);

                // Inside the arrival radius the avatar IS on its target: no direction, which also means
                // nextMove stays false - and that is the visible half of the fix, since the twitch was
                // never the position moving but the squish spring, the eye tween and the move trail
                // restarting on every frame that claimed movement.
                arrived = distanceToTarget <= ArrivedDistance;

                direction = !arrived && distanceToTarget > math.EPSILON
                    ? toTarget / distanceToTarget
                    : float2.zero;
                length = math.length(direction);
            }

            var nextMove = length > 0;
            // var startMove = nextMove && !_prevMove;
            var stopMove = !nextMove && _prevMove;
            _prevMove = nextMove;

            // if (startMove) _startTime = new TimePoint(time);
            if (stopMove) _stopTime = new TimePoint(time);

            var deltaDamageTime = _damageTime.GetDelta(time);
            // var deltaStartTime = _startTime.GetDelta(time);
            var deltaStopTime = _stopTime.GetDelta(time);
            var deltaBlinkTime = _blinkTime.GetDelta(time);

            RunData.showMask = _settings.showMask;
            if (!_customEmote) UpdateDefaultEmote();
            _emote.MoveTo(_targetEmote, _settings.emoteEyelidsLerpSpeed);

            // Stage 2, read through the property rather than restated here: the control layer asks the
            // same question a layer up, and two copies of the window test could drift apart. The effect
            // beside it is a shorter window of its own and is not a stage - it just flashes on the hit.
            var inDamage = InDamage;
            RunData.renderDamageEffect = TimePoint.IsActive(deltaDamageTime, _settings.damageEffectTime);
            RunData.renderDashEffect = TimePoint.IsActive(deltaDashTime, _settings.dashEffectTime);

            var squish = inDash ? _settings.dashSquish : _settings.moveSquish;
            var targetIdleAngle = math.round(RunData.avatarAngle / BHMath.HalfPI) * BHMath.HalfPI;
            GetTargetMove(direction, inDamage, inDash, nextMove, targetIdleAngle, length,
                out var targetDirection, out var targetSpeed);
            var targetMoveAngle = math.atan2(targetDirection.y, targetDirection.x);

            // Both scalings land on targetSpeed rather than on the three settings they come from, so
            // walking, dashing and the knockback a hit gives are scaled by exactly the same number -
            // a dash that kept its own speed while the walk was halved would cover a distance the
            // whole dashSpeed/dashTime balance was never tuned for.
            //
            // Size scales speed because a bigger avatar covers a bigger part of the screen per step,
            // so leaving its speed alone makes it feel slower the larger it gets, and the dodge it
            // has to make grows while the distance it can travel does not. sizeSpeedInfluence is what
            // decides how much of that carries over - it is a feel setting, not a rule of the format,
            // which is why it lives on the avatar and not in ValueRules.
            targetSpeed *= GetSpeedScale(frameData.Size, frameData.Speed, _settings.sizeSpeedInfluence);

            // Data
            var step = targetSpeed * time.DeltaTime;

            // Arriving is a SNAP onto the target, not a step of exactly the remaining distance. The two
            // look identical and are not: `position += dir * dist` where `dir = toTarget / dist` leaves a
            // rounding residue of about one float epsilon, which is the same order as the "is there any
            // distance left" test below it - so a held, motionless cursor alternated between "moving" and
            // "stopped" every frame, and the avatar sat there flickering its squish, its eyes and its
            // move trail. Landing exactly on the target makes the next frame's distance exactly zero.
            //
            // An avatar that has already arrived falls through to the ordinary line below, where its own
            // direction is zero and the step adds nothing - while a knockback, which sets a direction of
            // its own, still moves. Following the last hundredth of a unit would be chasing noise.
            if (hasTarget && !inDash && !arrived && distanceToTarget <= step)
                RunData.avatarPosition = input.Target;
            else RunData.avatarPosition += targetDirection * step;
            RunData.backgroundShadowOffset = _settings.backgroundShadowOffset;

            RunData.avatarScale = frameData.Visible ? _settings.avatarScale * frameData.Size : 0f;

            if (nextMove || inDash || inDamage)
            {
                RunData.avatarAngle = BHMath.LerpRadians(RunData.avatarAngle, targetMoveAngle,
                    _settings.rotateLerpSpeed * time.DeltaTime);
                RunData.backgroundSquish = BHMath.Lerp01(RunData.backgroundSquish, squish,
                    _settings.squishLerpSpeed * time.DeltaTime);

                var currentDirection = BHMath.GetVector(RunData.avatarAngle);
                var targetEyesPosition = currentDirection * _settings.eyesMagnitude;
                var targetEyesScale = defaults.scale;
                targetEyesScale -= _settings.eyesSquishX * math.abs(currentDirection.x);
                targetEyesScale -= _settings.eyesSquishY * math.abs(currentDirection.y);
                RunData.eyesPosition = BHMath.Lerp01(RunData.eyesPosition, targetEyesPosition,
                    _settings.eyesMoveLerpSpeed * time.DeltaTime);
                RunData.eyesScale = BHMath.Lerp01(RunData.eyesScale, targetEyesScale,
                    _settings.eyesScaleLerpSpeed * time.DeltaTime);

                RunData.renderMoveEffect = true;
                RunData.moveEffectStartVelocityMin =
                    _settings.moveEffectStartVelocityMin.RotateVector(RunData.avatarAngle);
                RunData.moveEffectStartVelocityMax =
                    _settings.moveEffectStartVelocityMax.RotateVector(RunData.avatarAngle);
            }
            else
            {
                RunData.avatarAngle = BHMath.LerpRadians(RunData.avatarAngle, targetIdleAngle,
                    _settings.rotateLerpSpeed * time.DeltaTime);
                if (deltaStopTime > _settings.timeSquish)
                {
                    RunData.backgroundSquish = BHMath.Lerp01(RunData.backgroundSquish, 0f,
                        _settings.squishLerpSpeed * time.DeltaTime);
                }
                else
                {
                    var squishTime = math.unlerp(0f, _settings.timeSquish, deltaStopTime);
                    var squishSpring = GetSquishSpring(squishTime, _settings.squishDecay, _settings.squishFreq);
                    RunData.backgroundSquish = squish * squishSpring;
                }

                RunData.eyesPosition = BHMath.Lerp01(RunData.eyesPosition, defaults.position,
                    _settings.eyesMoveLerpSpeed * time.DeltaTime);
                RunData.eyesScale = BHMath.Lerp01(RunData.eyesScale, defaults.scale,
                    _settings.eyesScaleLerpSpeed * time.DeltaTime);

                RunData.renderMoveEffect = false;
                RunData.moveEffectStartVelocityMin = float2.zero;
                RunData.moveEffectStartVelocityMax = float2.zero;
            }

            RunData.textsPosition = RunData.eyesPosition;
            RunData.textsAngle = RunData.eyesAngle;
            RunData.textsScale = RunData.eyesScale;

            if (RunData.renderDashEffect)
            {
                RunData.dashEffectStartVelocityMin =
                    _settings.dashEffectStartVelocityMin.RotateVector(RunData.avatarAngle);
                RunData.dashEffectStartVelocityMax =
                    _settings.dashEffectStartVelocityMax.RotateVector(RunData.avatarAngle);
            }
            else
            {
                RunData.dashEffectStartVelocityMin = float2.zero;
                RunData.dashEffectStartVelocityMax = float2.zero;
            }

            var leftHandTarget = _settings.leftHandPosition.RotateVector(RunData.avatarAngle);
            var rightHandTarget = _settings.rightHandPosition.RotateVector(RunData.avatarAngle);
            RunData.leftHandPosition = BHMath.Lerp01(RunData.leftHandPosition, leftHandTarget,
                _settings.handsLerpSpeed * time.DeltaTime);
            RunData.rightHandPosition = BHMath.Lerp01(RunData.rightHandPosition, rightHandTarget,
                _settings.handsLerpSpeed * time.DeltaTime);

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
                t = BHMath.PingPong(t, 0.5f) * 2f;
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

        /// <summary> What every speed the avatar has is multiplied by: the level's own Speed track,
        /// times as much of the player's size as <paramref name="sizeSpeedInfluence"/> lets through. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetSpeedScale(float size, float speed, float sizeSpeedInfluence)
            => math.lerp(1f, size, math.saturate(sizeSpeedInfluence)) * speed;

        private void GetTargetMove(float2 direction, bool inDamage, bool inDash, bool nextMove, float targetIdleAngle,
            float length, out float2 targetDirection, out float targetSpeed)
        {
            // Stage 2 outranks every other branch, the dash included, and that ordering is the whole
            // meaning of "uncontrolled": a hit takes movement away, so a dash that still steered during
            // it would let the player cancel their own knockback by pressing a button.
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
                    targetDirection = BHMath.GetVector(targetIdleAngle);
                    targetSpeed = _settings.dashSpeed * length;
                }
                else
                {
                    targetDirection = BHMath.GetVector(targetIdleAngle);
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
        private static float GetSquishSpring(float x, float decay, float freq) =>
            math.exp(-decay * x) * math.cos(freq * x);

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

        [Serializable]
        public class Settings
        {
            [AllowNesting, EnumFlags] public AvatarShowMask showMask = (AvatarShowMask)int.MaxValue;
            public float avatarScale = 0.5f;
            public float collisionScale = 0.5f;
            [Header("Body")] public float moveSpeed = 10f;

            /// <summary> How much of the player's size carries into its speed: 0 keeps a giant and a
            /// dot moving at the same pace, 1 makes speed exactly proportional to size. </summary>
            [Range(0f, 1f)] public float sizeSpeedInfluence = 1f;

            public float dashSpeed = 50f;
            public float rotateLerpSpeed = 0.3f;
            public float dashTime = 0.2f;
            public float dashCooldown = 0.5f;

            /// <summary> How long a dash makes the avatar untouchable, measured from the frame it was
            /// launched. 0 switches i-frames off entirely, which is what a level authored against
            /// solid obstacles needs. </summary>
            public float dashInvulnerabilityTime = 0.2f;

            [Header("Health")] public float deadUpperEyelid = 0.4f;
            public float deadLowerEyelid = 0.3f;
            [Header("Squish")] public float moveSquish = 0.15f;
            public float dashSquish = 0.35f;
            public float squishLerpSpeed = 0.15f;
            public float timeSquish = 0.3f;
            public float squishDecay = 0.01f;
            public float squishFreq = 11f;
            [Header("Eyes")] public float2 eyesMagnitude = new(0.175f, 0.2f);
            public float2 eyesSquishX = new(0.2f, 0.1f);
            public float2 eyesSquishY = new(0.1f, 0.2f);
            public float eyesMoveLerpSpeed = 0.25f;
            public float eyesScaleLerpSpeed = 0.25f;
            [Header("Eyelids")] public float2 randomTimeBlink = new(3f, 5f);
            public float blinkTime = 0.2f;
            [Header("Hands")] public float2 leftHandPosition = new(-0.25f, 0.55f);
            public float2 rightHandPosition = new(-0.25f, -0.55f);
            public float handsLerpSpeed = 0.1f;
            [Header("Shadows")] public float2 backgroundShadowOffset = new(0.1f, -0.1f);
            [Header("Effects")] public float2 moveEffectStartVelocityMin = new(-2f, 2f);
            public float2 moveEffectStartVelocityMax = new(-4f, -2f);
            public float dashEffectTime = 0.4f;
            public float2 dashEffectStartVelocityMin = new(-2f, 2f);
            public float2 dashEffectStartVelocityMax = new(-4f, -2f);
            public float damageEffectTime = 0.1f;
            [Header("Emotes")] public float emoteEyelidsLerpSpeed = 0.1f;
            [Header("Collision")] public float knockoutSpeed = 2f;
            public float damageTime = 0.3f;
        }
    }
}