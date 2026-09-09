using System;
using System.Runtime.CompilerServices;
using BH.Core.Models;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Avatars;
using BH.SDK.Rules;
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

        // THE WHOLE MECHANISM IS ONE VALUE, AND IT IS THE SDK'S. This class owns everything the avatar
        // LOOKS like - the squish spring, the eyes, the hands, the emote blend - and nothing about where
        // it ends up. What sat here as two timers, two directions and a launch flag is AvatarMovement
        // now, which the warm bot's route verifier holds a copy of too: two copies of "is the dash still
        // going" is how a verifier starts certifying routes the game will not fly.

        private AvatarMovement _movement;

        // private TimePoint _startTime;
        private TimePoint _stopTime;
        private TimePoint _travelTime;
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
        public float CollisionRadius => RunData.avatarScale * AvatarRules.CollisionScale;

        // Taking damage is THREE stages, and only the first two are states this type holds - the third
        // is an EDGE, so nothing here runs for it and whoever needs it watches InDamage fall:
        //
        //   1. the hit itself       - Damage(), one call, records when and which way. See its own note.
        //   2. the uncontrolled fly - InDamage, the DamageTime window, where AvatarMovement drives the
        //                             knockback and ignores every input, dash included.
        //   3. control returns      - the frame InDamage goes false. There is no third method, because
        //                             there is nothing to remember: the ordinary branch simply applies
        //                             again from that frame on.
        //
        // The control layer is the one consumer that needs all three at once - it hides the in-world
        // cursor for the length of the window and puts it back under the avatar at the end, since the
        // avatar visibly refuses to chase it throughout. See Controls/CursorDamageGate.

        /// <summary> Whether the avatar is inside the uncontrolled knockback window - stage 2. </summary>
        public bool InDamage => _movement.InDamage(_gameData.PlayerTime.Time);

        // STAGE 3 IS AN EDGE AND THIS IS THE ONLY WAY TO SEE HOW LONG AGO IT WAS. `InDamage` covers
        // the knockback, during which every input is ignored - so a consumer that wants to act on
        // "I have just been hit" cannot use it: by the time it can act, the flag is already false.
        // TimePoint.Never sits far in the past, so this reads as an enormous number before the first
        // hit of a run and needs no separate "never" case.

        /// <summary> Seconds since the last hit landed, counting the knockback window. </summary>
        public float SinceDamage => _movement.SinceDamage(_gameData.PlayerTime.Time);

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
        public bool InDash => _movement.InDash(_gameData.PlayerTime.Time);

        /// <summary> Whether the avatar currently cannot be hit at all. </summary>
        public bool InInvulnerability => _movement.InInvulnerability(_gameData.PlayerTime.Time,
            AvatarRules.DashInvulnerabilityTime);

        /// <summary> Whether a dash asked for right now would be taken rather than swallowed - by
        /// the cooldown, or by not having been touchable since the last one. </summary>
        public bool CanDash => _movement.CanDash(_gameData.PlayerTime.Time);

        /// <summary> How long a dash keeps the avatar untouchable, in seconds. 0 means never. </summary>
        public float DashInvulnerabilityTime => AvatarRules.DashInvulnerabilityTime;

        /// <summary> The window test on its own, so it is reachable from a test that cannot build a
        /// LevelPlayer. A window of 0 means the feature is off, which IsActive alone would read as
        /// "invulnerable on the launch frame". </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsInvulnerable(float dashDelta, float window)
            => window > 0f && TimePoint.IsActive(dashDelta, window);

        /// <summary> Where the avatar is and what is currently moving it - the state the warm bot's
        /// verifier replays against. </summary>
        public AvatarMovement Movement => _movement;

        // TWO PLAIN COUNTERS RATHER THAN EVENTS, and they are the only thing in this type that is
        // not about moving an avatar. A dash is already decided here and a step is already measured
        // here, so a subscriber would be told what this object just computed - and it would have to
        // be torn down on a screen the player can leave mid-dash. Whoever wants the numbers reads
        // the delta across whatever window they care about instead.
        //
        // Reset zeroes them, so they are per-avatar rather than per-session; the run accumulator
        // rebases when it sees them go backwards for exactly that reason.

        /// <summary> Dashes actually taken - a dash swallowed by the cooldown does not count. </summary>
        public long DashCount { get; private set; }

        /// <summary> Distance travelled, in world units. </summary>
        public double DistanceMoved { get; private set; }

        public void Reset()
        {
            DashCount = 0L;
            DistanceMoved = 0.0;

            RunData = _avatarSettings.DefaultRunData;
            _emote = _avatarSettings.FallbackEmote;
            _movement = AvatarMovement.At(RunData.avatarPosition);

            _stopTime = TimePoint.Invalid;
            _travelTime = TimePoint.Invalid;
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
            RunData.damageEffectPosition = RunData.avatarPosition;

            // A ZERO DIRECTION IS PASSED THROUGH RATHER THAN REPLACED BY A RANDOM ONE. It used to draw
            // UnityEngine.Random.Range(0, 2pi) here for the case where the avatar stands exactly on the
            // collision point, which broke determinism on a path the bot corpus replays across sessions
            // (root CLAUDE.md, "Randomness is addressed, not drawn"). AvatarMovement normalizes what it
            // is given and treats a zero as "nowhere to be shoved", and the damage window, the effect
            // and the lost life all still happen either way.
            //
            // WHAT MAKES THAT RARE IS THE COLLISION POINT ITSELF, not anything here. It is the closest
            // point on the collider only while the avatar is OUTSIDE it; an avatar whose centre is
            // inside gets the object's own centre instead (CollisionCircleShapeJob, whose header is
            // the record). Without that this line read `position - position` for the entire interior
            // of every shape, so getting deep into a collider was the one case that produced no shove
            // at all - the opposite of what a knockback is for.
            _movement = _movement.Damage(_gameData.PlayerTime.Time,
                RunData.avatarPosition - collisionResult.CollisionPoint);
        }

        public void Blink()
        {
            _blinkTime = new TimePoint(_gameData.PlayerTime.Time);
            // BHLogger.Log<AvatarService>($"Manual blink, time: {_blinkTime}");
        }

        /// <summary> Starts a dash, unless <see cref="CanDash"/> swallows it. </summary>
        /// <returns> Whether the dash was actually taken - which is also when the i-frame window
        /// opened, so a caller reasoning about its own safety reads this rather than assuming. </returns>
        public bool Dash(float2 direction)
        {
            var time = _gameData.PlayerTime.Time;
            if (!_movement.CanDash(time))
                return false;

            DashCount++;
            _movement = _movement.StartDash(time, direction);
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
        // TRAVELLING IS A SPEED, NOT A NON-ZERO DISTANCE, and conflating the two is what made the
        // avatar twitch while following a baked route. `Moving` is true whenever there is any
        // distance left to the target at all, which for a target that is itself moving slowly means
        // a few hundredths of a unit a frame - so the avatar was declared to be MOVING while it
        // crawled, and every look driven off that ran at full strength: the trail was emitted at
        // walking velocity and stayed under the avatar rather than behind it, and the squish, the
        // eyes and the heading all snapped to their moving targets over a step nobody could see.
        //
        // Worse, the distance hovered around AvatarRules.ArrivedDistance, so the flag flipped at
        // frame rate - which restarted the stop-squish spring and blinked the trail several times a
        // second. That is the "дёрганье" this pair of constants removes.
        //
        // THE HOLD IS WHAT MAKES IT STABLE RATHER THAN MERELY QUIETER. A threshold alone moves the
        // flicker to a different speed instead of removing it; keeping the travelling state alive for
        // a few frames after the last one means a target briefly caught up with cannot blink
        // anything, while a genuine stop still lands inside a tenth of a second.

        /// <summary> Fraction of full walking speed that counts as travelling for the LOOK - the
        /// trail, the squish, the eyes and the heading. Below it the avatar still moves, in silence. </summary>
        private const float TravelSpeedThreshold = 0.2f;

        /// <summary> How long the travelling look survives after the last frame that earned it. </summary>
        private const float TravelHoldTime = 0.1f;

        public void UpdateAvatar(in AvatarInput input)
        {
            var time = _gameData.PlayerTime;
            var frameData = _player.LevelFrameState.FramePlayerData.Value;
            var controlsEnabled = frameData.Controls;

            var deltaDashTime = _movement.SinceDash(time.Time);
            var inDash = _movement.InDash(time.Time);

            // Stage 2, read through the property rather than restated here: the control layer asks
            // the same question a layer up, and two copies of the window test could drift apart.
            var inDamage = InDamage;
            var targetIdleAngle = math.round(RunData.avatarAngle / BHMath.HalfPI) * BHMath.HalfPI;

            // THE POSITION IS NOT COMPUTED IN THIS CLASS. AvatarMovement owns it, and the warm bot's
            // verifier steps a copy of that same value to replay a baked route against the real
            // collision pass - a verifier stepping the avatar with its own copy of the arithmetic
            // would certify a route the game will not actually fly. Everything below the call is the
            // LOOK of the avatar, which stays this class's own and goes nowhere.
            //
            // Size scales speed because a bigger avatar covers a bigger part of the screen per step,
            // so leaving its speed alone makes it feel slower the larger it gets, and the dodge it has
            // to make grows while the distance it can travel does not. AvatarRules.SizeSpeedInfluence
            // is what decides how much of that carries over.
            var speeds = AvatarStepSpeeds.Default(
                AvatarMovement.GetSpeedScale(frameData.Size, frameData.Speed));

            var hasTarget = controlsEnabled && input.HasTarget;
            var direction = controlsEnabled ? input.Direction : float2.zero;

            // RunData IS THE POSITION, and this line is what keeps that true. The step produces a
            // position, but it is not the last word on it: the avatar service clamps it into the
            // camera bounds afterwards (BaseAvatarService.ClampToCameraView), and a checkpoint
            // respawn writes it outright. Both write RunData, and neither knows this type exists - so
            // the movement value has to be re-seeded from RunData each frame rather than carrying its
            // own copy forward. Without it an avatar held against the edge of the screen keeps
            // walking in the value while standing still on screen, and every frame drifts further.
            _movement = _movement.Advance(RunData.avatarPosition);

            _movement = _movement.Step(hasTarget, input.Target, direction, targetIdleAngle, speeds,
                time.Time, time.DeltaTime, out var step);

            // THE FRAME IS COUNTED HERE AND NOWHERE ELSE, and this one line is what makes the gap
            // between the i-frames and the dash cooldown survive a low frame rate. The window exists
            // in seconds either way; what it needs is a frame to be SAMPLED inside it, since the
            // collision pass is a point sample that an invulnerable frame skips outright. See
            // AvatarMovement.ExposedSinceDash for what was wrong before it.
            //
            // AFTER THE STEP AND AFTER Dash, WHICH IS THE ORDER THAT MAKES IT HONEST: DriveAvatar
            // launches the dash before this method runs, so the launch frame is invulnerable when it
            // is observed - exactly as the avatar service will find it a moment later when it sizes
            // the collider off the same window at the same instant.
            //
            // Every screen that drives an avatar reaches this method (the game, the editor preview,
            // and the menu arena through their own services), which is why the call is here rather
            // than beside each caller collider sizing.
            _movement = _movement.Observe(time.Time, AvatarRules.DashInvulnerabilityTime);

            // Measured against what this frame's scaling actually allows, so a level that halves the
            // player's speed does not make every step read as a crawl - the fraction is of what the
            // avatar could be doing right now, not of the authored number.
            var walkSpeed = math.max(speeds.MoveSpeed * speeds.Scale, math.EPSILON);
            var travelling = step.Moving && step.TargetSpeed >= walkSpeed * TravelSpeedThreshold;

            if (travelling) _travelTime = new TimePoint(time.Time);

            var nextMove = travelling
                           || TimePoint.IsActive(_travelTime.GetDelta(time.Time), TravelHoldTime);
            // var startMove = nextMove && !_prevMove;
            var stopMove = !nextMove && _prevMove;
            _prevMove = nextMove;

            // if (startMove) _startTime = new TimePoint(time.Time);
            if (stopMove) _stopTime = new TimePoint(time.Time);

            var deltaDamageTime = _movement.SinceDamage(time.Time);
            // var deltaStartTime = _startTime.GetDelta(time.Time);
            var deltaStopTime = _stopTime.GetDelta(time.Time);
            var deltaBlinkTime = _blinkTime.GetDelta(time.Time);

            RunData.showMask = _settings.showMask;
            if (!_customEmote) UpdateDefaultEmote();
            _emote.MoveTo(_targetEmote, _settings.emoteEyelidsLerpSpeed);

            // The two windows below are shorter than the stages they sit beside and are not stages
            // themselves - they just flash on the hit and on the dash. inDamage was read before the
            // step, since the step is what it outranks.
            RunData.renderDamageEffect = TimePoint.IsActive(deltaDamageTime, _settings.damageEffectTime);
            RunData.renderDashEffect = TimePoint.IsActive(deltaDashTime, _settings.dashEffectTime);

            var squish = inDash ? _settings.dashSquish : _settings.moveSquish;
            var targetMoveAngle = step.MoveAngle;

            DistanceMoved += math.distance(RunData.avatarPosition, step.Position);

            RunData.avatarPosition = step.Position;
            RunData.backgroundShadowOffset = _settings.backgroundShadowOffset;

            RunData.avatarScale = frameData.Visible ? AvatarRules.AvatarScale * frameData.Size : 0f;

            if (nextMove || inDash || inDamage)
            {
                RunData.avatarAngle = BHMath.LerpRadians(RunData.avatarAngle, targetMoveAngle,
                    AvatarRules.RotateLerpSpeed * time.DeltaTime);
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
                    AvatarRules.RotateLerpSpeed * time.DeltaTime);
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
                _blinkTime = new TimePoint(time.Time + timeOffset);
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

        // KEPT AS A FORWARDER RATHER THAN MOVED, because it is called from outside: the reflex bot
        // reaches for it to make its own reach and the avatar's real step come out of one formula.
        // The formula itself now lives beside the step it scales.

        /// <summary> What every speed the avatar has is multiplied by: the level's own Speed track,
        /// times as much of the player's size as <paramref name="sizeSpeedInfluence"/> lets through. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetSpeedScale(float size, float speed, float sizeSpeedInfluence)
            => AvatarMovement.GetSpeedScale(size, speed, sizeSpeedInfluence);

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

        // EVERYTHING HERE IS COSMETIC, and that is now the membership test. The avatar's balance - its
        // speeds, its dash and knockback windows, its scale and its hitbox - moved to AvatarRules in the
        // SDK as constants, because two answers for one number is exactly what this class had: the asset
        // played dashTime 0.15 against a field initializer of 0.2, and knockoutSpeed 50 against 2. What
        // stays is what a designer may legitimately retune without changing what a level plays like.

        [Serializable]
        public class Settings
        {
            [AllowNesting, EnumFlags] public AvatarShowMask showMask = (AvatarShowMask)int.MaxValue;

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
        }
    }
}