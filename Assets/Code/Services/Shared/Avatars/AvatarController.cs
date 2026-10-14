using System;
using System.Runtime.CompilerServices;
using BH.Core.Models;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK;
using BH.SDK.Avatars;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using BH.Shared;
using BH.Shared.Utils;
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

        // The movement is ONE value, the SDK's AvatarMovement: this class owns only the LOOK. The warm bot's
        // verifier steps a copy of the same value, so two copies of the arithmetic would certify unflyable
        // routes.

        private AvatarMovement _movement;

        // Presence is the second value stepped here, apart from movement: a bot must never replay an arrival.

        private AvatarPresenceRamp _presenceRamp;
        private float _presence;

        // Whether this avatar animates is decided once, at arrival, and covers BOTH ends. Every caller passes
        // true today; the flag is for networked and tool-placed avatars (Docs/Plans/MULTIPLAYER_PLAN.md).

        private bool _animatePresence = true;

        // private TimePoint _startTime;
        private TimePoint _stopTime;
        private TimePoint _travelTime;
        private TimePoint _blinkTime;
        private TimePoint _pingTime;

        private bool _livesKnown;
        private int _lifeCount;
        private int _lifeLeft;

        // The shell lags the health on purpose (a hit lands, the way back is watched); one value, so no cell
        // tears unevenly.
        private float _wholeness = 1f;

        // The target the current animation is heading for, and the rate that lands it in exactly
        // BreakTime or RepairTime - recomputed only when the target moves, so every change of
        // health takes the same time whatever its size.
        private float _wholenessTarget = 1f;
        private float _wholenessRate;

        // DRAWN, not addressed: the tear pattern changes nothing about position, so a level seed buys
        // nothing.
        private uint _shatterSeed;

        public AvatarController(AvatarSettings avatarSettings, GameData gameData,
            LevelPlayer player, GameCycleService gameCycleService)
        {
            _avatarSettings = avatarSettings;
            _gameData = gameData;
            _player = player;
            _gameCycleService = gameCycleService;
            _settings = avatarSettings.ControllerSettings;

            Reset(true);
        }

        /// <summary> The avatar's own collision radius this frame - what it is hit with, what
        /// ClampToCameraView bounds it by, and what bounds the cursor. A HIDDEN avatar keeps it: hiding
        /// is not safety, the Collisions track is (see PlayerEvents.Visibilities). </summary>
        public float CollisionRadius => _bodyScale * AvatarRules.CollisionScale;

        // The body's scale with the level's Visibility left out: RunData.avatarScale is what is DRAWN.
        private float _bodyScale;

        // Damage is three stages; only the first two are states here, the third is the EDGE of InDamage
        // falling. Consumed by CursorDamageGate. Docs/Architecture/AVATAR_MOVEMENT.md

        /// <summary> Whether the avatar is inside the uncontrolled knockback window - stage 2. </summary>
        public bool InDamage => _movement.InDamage(_gameData.PlayerTime.Time);

        // Stage 3 is an edge: InDamage is already false when a consumer can act. TimePoint.Never reads as
        // huge.

        /// <summary> Seconds since the last hit landed, counting the knockback window. </summary>
        public float SinceDamage => _movement.SinceDamage(_gameData.PlayerTime.Time);

        // I-frames are a rule of the game (levels are authored around dashing through solids), with their own
        // window, not dashTime. Nothing here enforces it: the avatar services zero the collider radius.
        // Docs/Architecture/AVATAR_MOVEMENT.md

        /// <summary> Whether the avatar is inside its dash's movement window. </summary>
        public bool InDash => _movement.InDash(_gameData.PlayerTime.Time);

        // Arriving and leaving are untouchable HERE, not at scale zero: every frame between has a real
        // radius. All three avatar services size the collider off this one property. WarmBake deliberately
        // lacks this term.

        /// <summary> Whether the avatar currently cannot be hit at all. </summary>
        public bool InInvulnerability => _presenceRamp.IsRunning
                                         || _movement.InInvulnerability(_gameData.PlayerTime.Time,
                                             AvatarRules.DashInvulnerabilityTime);

        // Asks exactly what Dash asks, ramp included: a bot spends its press on this answer
        // (MOVEMENT_HISTORY.md s.17).

        /// <summary> Whether a dash asked for right now would be taken rather than swallowed - by
        /// the arrival, by the cooldown, or by not having been touchable since the last one. </summary>
        public bool CanDash => !_presenceRamp.IsRunning
                               && _movement.CanDash(_gameData.PlayerTime.Time);

        // Zero health is one cell's worth: an invisible avatar is a lost run. Set from the worn skin.

        /// <summary> How many cells the worn skin's body fills; health floors at one of them. </summary>
        public int FilledCellCount { get; set; } = AvatarSkin.ClassicSide * AvatarSkin.ClassicSide;

        // Fixed durations, not speeds: at a speed small changes were over before anyone saw them.

        /// <summary> How long any loss of health takes to show, in seconds. </summary>
        public const float BreakTime = 0.25f;

        /// <summary> How long any gain of health takes to rebuild, in seconds. </summary>
        public const float RepairTime = 0.6f;

        /// <summary> How long a dash keeps the avatar untouchable, in seconds. 0 means never. </summary>
        public float DashInvulnerabilityTime => AvatarRules.DashInvulnerabilityTime;

        /// <summary> The window test on its own, so it is reachable from a test that cannot build a
        /// LevelPlayer. A window of 0 means the feature is off, which IsActive alone would read as
        /// "invulnerable on the launch frame". </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsInvulnerable(float dashDelta, float window)
            => window > 0f && TimePoint.IsActive(dashDelta, window);

        // Facing is about the DRIVE direction only, never the speed travelled (a baked route's speed is the
        // route's; the warm bot walked sideways) and a zero direction holds the angle. MOVEMENT_HISTORY.md
        // s.16

        /// <summary> Which heading the avatar turns towards this frame: the way it is being driven,
        /// the angle it already holds while a stop is still settling, or the idle snap once it has
        /// stopped. </summary>
        public static float ResolveHeading(float2 driveDirection, float currentAngle, float idleAngle,
            bool travelling)
        {
            if (math.lengthsq(driveDirection) > 0f)
                return math.atan2(driveDirection.y, driveDirection.x);

            return travelling ? currentAngle : idleAngle;
        }

        /// <summary> Where the avatar is and what is currently moving it - the state the warm bot's
        /// verifier replays against. </summary>
        public AvatarMovement Movement => _movement;

        // Plain counters, not events: read the delta over any window. Reset zeroes them (the accumulator
        // rebases).

        /// <summary> Dashes actually taken - a dash swallowed by the cooldown does not count. </summary>
        public long DashCount { get; private set; }

        /// <summary> Distance travelled, in world units. </summary>
        public double DistanceMoved { get; private set; }

        /// <param name="animated"> Whether this avatar plays its arrival AND its departure. False
        /// puts it there whole and takes it away whole. </param>
        public void Reset(bool animated)
        {
            DashCount = 0L;
            DistanceMoved = 0.0;

            RunData = _avatarSettings.DefaultRunData;
            _emote = _avatarSettings.FallbackEmote;
            _movement = AvatarMovement.At(RunData.avatarPosition);

            _stopTime = TimePoint.Invalid;
            _travelTime = TimePoint.Invalid;
            _blinkTime = TimePoint.Invalid;
            _pingTime = TimePoint.Invalid;
            _shatterSeed = (uint)Random.Range(int.MinValue, int.MaxValue);
            _wholeness = 1f;
            _wholenessTarget = 1f;
            _wholenessRate = 0f;

            // Every way back into a run comes through Reset, so the spawn here makes the animation universal.
            Spawn(animated);

            ResetEmote();
        }

        // Arrives WITHOUT rebuilding the run (the editor preview toggle must not teleport the avatar). The
        // scale is zeroed here; the caller must push RunData at creation or the first frame comes from the
        // init data.

        /// <summary> Starts the avatar arriving, without touching anything else about the run. </summary>
        public void Spawn(bool animated)
        {
            _animatePresence = animated;
            _presence = animated ? 0f : 1f;

            if (animated) _presenceRamp.BeginSpawn();
            else _presenceRamp.Cancel(out _);

            _bodyScale = AvatarRules.AvatarScale * _presence;
            RunData.avatarScale = _bodyScale;
        }

        // What Reset cannot say: a death is not a fresh start. The avatar is not removed; its scale and
        // radius reach zero. Removal is multiplayer-shaped (Docs/Plans/MULTIPLAYER_PLAN.md).

        /// <summary> Starts the avatar compressing to a point - or takes it away at once, if it
        /// arrived without an animation. </summary>
        public void Despawn()
        {
            if (_animatePresence)
            {
                _presenceRamp.BeginDespawn();
                return;
            }

            _presenceRamp.Cancel(out _);
            _presence = 0f;
        }

        /// <summary> Whether the avatar has finished leaving and is drawing nothing. </summary>
        public bool IsDespawned => !_presenceRamp.IsRunning && _presence <= 0f;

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

        // Stage 1: the direction is captured ONCE (re-aimed it becomes a chase, and the source may be gone).

        /// <summary> Opens a damage window: the avatar is shoved away from the collision point and stops
        /// answering input until <see cref="InDamage"/> falls again. </summary>
        public void Damage(CollisionResult collisionResult)
        {
            RunData.damageEffectPosition = RunData.avatarPosition;

            // A zero direction is passed through, never replaced by a random one (the bot corpus replays this
            // path). It is rare: inside a collider the collision point is the object's centre.
            // AVATAR_MOVEMENT.md
            _movement = _movement.Damage(_gameData.PlayerTime.Time,
                RunData.avatarPosition - collisionResult.CollisionPoint);
        }

        // Unused until multiplayer: the ring it drives is the shield ring run backwards
        // (Docs/Plans/MULTIPLAYER_PLAN.md).

        /// <summary> Sends a ring out from the avatar in its own colour. </summary>
        public void Ping()
        {
            _pingTime = new TimePoint(_gameData.PlayerTime.Time);
        }

        // Health is pushed in, not read: this class does not know what a run is. Never called = no ring
        // drawn.

        /// <summary> What the hitbox ring counts: how many lives the run has and how many are left.
        /// A total of 0 is immortality - the ring is then the hitbox alone. </summary>
        public void SetLives(int lifeCount, int lifeLeft)
        {
            _livesKnown = true;
            _lifeCount = lifeCount;
            _lifeLeft = lifeLeft;
        }

        /// <summary> How visible the hitbox ring is, from the player's own setting. 0 hides it. </summary>
        public float HitboxOpacity { get; set; } = 1f;

        /// <summary> Whether the body comes apart cell by cell, or just fades. The player's own
        /// graphics setting; off, the grid collapses to one square (see AvatarData.SetBodyCells). </summary>
        public bool ShatterEffect { get; set; } = true;

        // The dash decides its own length: a cursor dash is the full dash scaled (DashFraction), refused with
        // no direction or a target too near. The reach is THIS frame's speed scale.
        // Docs/Architecture/AVATAR_MOVEMENT.md

        /// <summary> Starts a dash towards this frame's input, unless <see cref="CanDash"/> swallows
        /// it or there is nothing to dash towards. </summary>
        /// <returns> Whether the dash was actually taken - which is also when the i-frame window
        /// opened, so a caller reasoning about its own safety reads this rather than assuming. </returns>
        public bool Dash(in AvatarInput input)
        {
            var direction = input.GetDashDirection(RunData.avatarPosition);
            if (math.lengthsq(direction) <= math.EPSILON) return false;

            var fraction = 1f;

            if (input.HasTarget)
            {
                var frameData = _player.LevelFrameState.FramePlayerData.Value;
                var scale = AvatarMovement.GetSpeedScale(frameData.Size, frameData.Speed);
                var distance = math.length(input.Target - RunData.avatarPosition);

                fraction = AvatarMovement.ResolveDashFraction(distance,
                    AvatarMovement.GetDashReach(scale));

                if (fraction <= 0f) return false;
            }

            return Dash(fraction);
        }

        /// <summary> Starts a dash of a given fraction of a full one, unless <see cref="CanDash"/>
        /// swallows it. </summary>
        /// <returns> Whether the dash was actually taken. </returns>
        public bool Dash(float fraction)
        {
            // Refused for the same reason the steering is, and BEFORE CanDash so an arrival cannot
            // spend the dash the player is about to want: a dash launched here would move an avatar
            // the ramp has just declared unsteerable, along a direction nobody could see it take.
            if (_presenceRamp.IsRunning) return false;
            if (!TakesControl) return false;

            var time = _gameData.PlayerTime.Time;
            if (!_movement.CanDash(time))
                return false;

            DashCount++;
            _movement = _movement.StartDash(time, fraction);
            return true;
        }

        // A dash with no direction is not taken at all: a dash flying where the player did not choose cannot
        // be built on, however reproducible the angle. Same rule for cursor and direction input.

        // Cursor modes are a CHASE: a cursor becomes a direction plus a distance once, here. The step clamp
        // is skipped during a dash (it would shorten it), and a dash keeps its LAUNCH direction (re-aimed, it
        // oscillates around the cursor). Docs/Architecture/AVATAR_MOVEMENT.md

        // TODO add shattered effect for player health via future universal texture shader, feature mask
        // Travelling is a SPEED plus a hold tail, not a non-zero distance: the distance flickers around
        // ArrivedDistance and restarted the stop-squish spring. AVATAR_MOVEMENT.md

        /// <summary> Fraction of full walking speed that counts as travelling for the LOOK - the
        /// trail, the squish, the eyes and the heading. Below it the avatar still moves, in silence. </summary>
        private const float TravelSpeedThreshold = 0.2f;

        /// <summary> How long the travelling look survives after the last frame that earned it. </summary>
        private const float TravelHoldTime = 0.1f;

        /// <summary> Whether the level lets the player steer this frame: its Controls track is on and
        /// the avatar is not hidden. Off, the control core takes no press and shows no cursor. </summary>
        public bool TakesControl
        {
            get
            {
                var frameData = _player.LevelFrameState.FramePlayerData.Value;
                return frameData.Controls && frameData.Visible;
            }
        }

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

            // The heading only: which way a STOPPED avatar faces (nearest quarter turn). ResolveHeading.
            var targetIdleAngle = math.round(RunData.avatarAngle / BHMath.HalfPI) * BHMath.HalfPI;

            // The position is AvatarMovement's, not computed here (the warm bot verifier steps the same
            // value). Size scales speed (AvatarRules.SizeSpeedInfluence); everything below the call is the
            // LOOK.
            var speeds = AvatarStepSpeeds.Default(
                AvatarMovement.GetSpeedScale(frameData.Size, frameData.Speed));

            // Arriving and leaving answer no command: what is blocked is the COMMAND, not the physics, and an
            // in-flight knockback is left alone. A hidden avatar answers none either. AVATAR_MOVEMENT.md
            var steerable = controlsEnabled && frameData.Visible && !_presenceRamp.IsRunning;

            var hasTarget = steerable && input.HasTarget;
            var direction = steerable ? input.Direction : float2.zero;

            // RunData IS the position: the avatar service clamps it and a respawn writes it, so re-seed each
            // frame.
            _movement = _movement.Advance(RunData.avatarPosition);

            _movement = _movement.Step(hasTarget, input.Target, direction, speeds,
                time.Time, time.DeltaTime, out var step);

            // Counted here and nowhere else, AFTER the step and AFTER Dash (the launch frame is invulnerable
            // when observed). Every screen driving an avatar reaches this method.
            // AvatarMovement.ExposedSinceDash
            _movement = _movement.Observe(time.Time, AvatarRules.DashInvulnerabilityTime);

            // DeltaTime is REAL seconds: an arrival takes SpawnTime at any run speed and freezes with a
            // pause.
            if (_presenceRamp.Step(time.DeltaTime, out var presence, out _)) _presence = presence;

            // Published because InframeCursorService (Services.Root) cannot see the driving controller.
            _gameData.AvatarPresence = _presence;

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

            // A DASH LOOKS AS LONG AS IT IS. Its planned length is DashFraction, so the trail's launch
            // speed and the tint follow it - from a floor, not from zero, or the shortest dash of
            // all would be a dash nobody can see happen.
            var dashStrength = GetDashEffectStrength(_movement.DashFraction, _settings.dashEffectMinStrength);

            // FULL FOR THE DASH, THEN A FADE. Measured from the launch like the trail beside it, so
            // it needs no state of its own; SinceDash reads enormous before the first dash of a run,
            // which lands on zero without a case.
            RunData.dashTint = dashStrength * (inDash
                ? 1f
                : 1f - math.saturate((deltaDashTime - _movement.DashDuration)
                                     / math.max(_settings.dashTintFadeTime, math.EPSILON)));

            var squish = inDash ? _settings.dashSquish : _settings.moveSquish;
            var targetAngle = ResolveHeading(step.TargetDirection, RunData.avatarAngle,
                targetIdleAngle, nextMove);

            DistanceMoved += math.distance(RunData.avatarPosition, step.Position);

            RunData.avatarPosition = step.Position;
            RunData.backgroundShadowOffset = _settings.backgroundShadowOffset;

            // MULTIPLIED IN RATHER THAN ASSIGNED, so the level keeps its say: a level that shrinks
            // the player through its own Player Size track still shrinks it while the spawn plays,
            // and one that hides the player outright wins over an arrival that is still running.
            _bodyScale = AvatarRules.AvatarScale * frameData.Size * _presence;
            RunData.avatarScale = frameData.Visible ? _bodyScale : 0f;

            // Turned once, outside the branch: facing is not gated on travel speed. See ResolveHeading.
            RunData.avatarAngle = BHMath.LerpRadians(RunData.avatarAngle, targetAngle,
                AvatarRules.RotateLerpSpeed * time.DeltaTime);

            if (nextMove || inDash || inDamage)
            {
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
                    (_settings.dashEffectStartVelocityMin * dashStrength).RotateVector(RunData.avatarAngle);
                RunData.dashEffectStartVelocityMax =
                    (_settings.dashEffectStartVelocityMax * dashStrength).RotateVector(RunData.avatarAngle);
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

            // The blink is still an AMOUNT; EyeOpennessMath turns the pair into the eye's scale and offset.
            float leftUpperLid;
            float rightUpperLid;

            if (deltaBlinkTime > _settings.blinkTime)
            {
                leftUpperLid = _emote.leftUpperEyelid;
                rightUpperLid = _emote.rightUpperEyelid;

                var timeOffset = Random.Range(_settings.randomTimeBlink.x, _settings.randomTimeBlink.y);
                _blinkTime = new TimePoint(time.Time + timeOffset);
            }
            else if (deltaBlinkTime >= 0f)
            {
                var t = math.unlerp(0f, _settings.blinkTime, deltaBlinkTime);
                t = BHMath.PingPong(t, 0.5f) * 2f;
                leftUpperLid = math.max(t, _emote.leftUpperEyelid);
                rightUpperLid = math.max(t, _emote.rightUpperEyelid);
            }
            else
            {
                leftUpperLid = _emote.leftUpperEyelid;
                rightUpperLid = _emote.rightUpperEyelid;
            }

            ApplyEyeOpenness(leftUpperLid, _emote.leftLowerEyelid,
                _avatarSettings.InitData.leftEyeTransform, out RunData.leftEyeScale, out RunData.leftEyePosition);
            ApplyEyeOpenness(rightUpperLid, _emote.rightLowerEyelid,
                _avatarSettings.InitData.rightEyeTransform, out RunData.rightEyeScale, out RunData.rightEyePosition);

            UpdateRings(time);

            RunData.leftEyeText = _emote.leftEyeText;
            RunData.rightEyeText = _emote.rightEyeText;
            RunData.textLeftTop = _emote.textLeftTop;
            RunData.textLeftBottom = _emote.textLeftBottom;
            RunData.textRightTop = _emote.textRightTop;
            RunData.textRightBottom = _emote.textRightBottom;
        }

        // The eye's authored size is the scale the offset is measured in, so retuning the eye cannot drift.

        private static void ApplyEyeOpenness(float openTop, float openBottom, RectTransform2D eyeTransform,
            out float2 scale, out float2 position)
        {
            scale = new float2(1f, EyeOpennessMath.Visible(openTop, openBottom));
            position = new float2(0f, EyeOpennessMath.OffsetY(openTop, openBottom, eyeTransform.size.y));
        }

        // All rings and the shell, driven by state this class keeps. The hitbox ring is silent until a screen
        // speaks: a segment count of 0 draws nothing.

        private void UpdateRings(TimeData time)
        {
            var segmentCount = _livesKnown ? HitboxRingMath.SegmentCount(_lifeCount) : 0;

            RunData.hitboxSegmentCount = segmentCount;
            RunData.hitboxLitCount = HitboxRingMath.LitCount(_lifeCount, _lifeLeft, segmentCount);
            RunData.hitboxSegmentSize = HitboxRingMath.SegmentSize(segmentCount);

            var opacity = math.saturate(HitboxOpacity);
            RunData.hitboxLitColor = WithOpacity(AvatarRingStyle.HitboxLit, opacity);
            RunData.hitboxDimColor = WithOpacity(AvatarRingStyle.HitboxDim, opacity);

            UpdateWholeness(time);

            // The grace window, not the knockback: DamageTimeout is what decides whether the next
            // collision costs a life, so it is the number the ring has to be telling the truth about.
            RunData.renderShieldRing = RingSweepMath.TryGetProgress(SinceDamage,
                AvatarRules.DamageTimeout, out var shieldT);
            RunData.shieldRingRadius = RingSweepMath.Radius(shieldT,
                RingSweepMath.ShieldStartRadius, RingSweepMath.ShieldEndRadius);
            RunData.shieldRingColor = WithOpacity(AvatarRingStyle.Shield, RingSweepMath.Fade(shieldT));

            RunData.renderPingRing = RingSweepMath.TryGetProgress(_pingTime.GetDelta(time.Time),
                RingSweepMath.PingDuration, out var pingT);
            RunData.pingRingRadius = RingSweepMath.Radius(pingT,
                RingSweepMath.PingStartRadius, RingSweepMath.PingEndRadius);
            RunData.pingRingColor = WithOpacity(AvatarRingStyle.Ping, RingSweepMath.Fade(pingT));
        }

        // HOW MUCH SHELL THE RUN HAS EARNED, before the easing: all of it while nothing can be
        // spent, otherwise the fraction of lives still in hand, floored at one filled cell so the
        // avatar never vanishes entirely - the skeleton ring is what shows through, not the level.

        private void UpdateWholeness(TimeData time)
        {
            var alive = _livesKnown && _lifeCount > 0
                ? math.saturate(_lifeLeft / (float)_lifeCount)
                : 1f;
            var target = math.lerp(ShatterGridMath.MinWholeness(FilledCellCount), 1f, alive);

            // A constant rate, not a lerp (a lerp crawls at the end); the rate is fixed when the target
            // moves.
            if (target != _wholenessTarget)
            {
                _wholenessTarget = target;
                var duration = target < _wholeness ? BreakTime : RepairTime;
                _wholenessRate = math.abs(target - _wholeness) / duration;
            }

            _wholeness = BHMath.MoveTowards(_wholeness, target, _wholenessRate * time.DeltaTime);

            RunData.wholeness = _wholeness;
            RunData.shatterEffect = ShatterEffect;
            RunData.shatterSeed = _shatterSeed;
        }

        private static float4 WithOpacity(float4 color, float opacity)
            => new(color.x, color.y, color.z, color.w * opacity);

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

        /// <summary> How strong a dash's trail and tint are for a dash of <paramref name="dashFraction"/>
        /// of a full one: <paramref name="minStrength"/> at the shortest dash, 1 at a full one. </summary>
        public static float GetDashEffectStrength(float dashFraction, float minStrength)
            => math.lerp(math.saturate(minStrength), 1f,
                math.saturate(math.unlerp(AvatarRules.MinDashFraction, 1f, dashFraction)));

        // Cosmetic only: the balance lives in AvatarRules (two answers for one number had drifted).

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

            /// <summary> How long the body takes to lose the dash tint once the dash ends. </summary>
            public float dashTintFadeTime = 0.15f;

            /// <summary> How strong the dash trail and tint are for the shortest dash there is, as a
            /// fraction of a full dash's. A full dash is 1; everything between is linear in
            /// <see cref="AvatarMovement.DashFraction"/>. </summary>
            public float dashEffectMinStrength = 0.3f;

            // The asset's values, 1.8x the originals so the trail is left behind the avatar. Slowing the
            // whole emission instead (speed x0.6, lifetime x1.7) looked worse. AVATAR_HUD_HISTORY.md
            public float2 dashEffectStartVelocityMin = new(-14.4f, 7.2f);
            public float2 dashEffectStartVelocityMax = new(-18f, -7.2f);
            public float damageEffectTime = 0.1f;
            [Header("Emotes")] public float emoteEyelidsLerpSpeed = 0.1f;
        }
    }
}