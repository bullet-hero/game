using System;
using System.Runtime.CompilerServices;
using BH.Core.Models;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK;
using BH.SDK.Avatars;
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

        // THE WHOLE MECHANISM IS ONE VALUE, AND IT IS THE SDK'S. This class owns everything the avatar
        // LOOKS like - the squish spring, the eyes, the hands, the emote blend - and nothing about where
        // it ends up. What sat here as two timers, two directions and a launch flag is AvatarMovement
        // now, which the warm bot's route verifier holds a copy of too: two copies of "is the dash still
        // going" is how a verifier starts certifying routes the game will not fly.

        private AvatarMovement _movement;

        // PRESENCE IS THE SECOND VALUE THIS TYPE STEPS, and it is kept apart from AvatarMovement on
        // purpose: that one is where the avatar IS, this one is whether it is here at all. They have
        // different owners downstream - a bot replays the movement and must never replay an arrival
        // animation - and different clocks would be the only thing they share.

        private AvatarPresenceRamp _presenceRamp;
        private float _presence;

        // WHETHER THIS AVATAR ANIMATES AT ALL IS DECIDED ONCE, AT ITS ARRIVAL, and it covers BOTH
        // ends: an avatar that popped into existence should not fade out of it, and one that was
        // simply there should not have to be watched leaving. So it is a property of the avatar
        // rather than an argument to each half, which is also the shape a networked one needs -
        // a remote player joining mid-run is animated, a whole lobby restored after a reconnect is
        // not, and neither wants to be asked twice.
        //
        // Every caller in the game passes true today. The flag exists for the cases that are coming
        // (see Docs/Plans/MULTIPLAYER_PLAN.md) and for the one that is already imaginable: an avatar
        // placed by a tool, where the arrival is an animation nobody asked to watch.

        private bool _animatePresence = true;

        // private TimePoint _startTime;
        private TimePoint _stopTime;
        private TimePoint _travelTime;
        private TimePoint _blinkTime;
        private TimePoint _pingTime;

        private bool _livesKnown;
        private int _lifeCount;
        private int _lifeLeft;

        // THE SHELL LAGS THE HEALTH ON PURPOSE, and the two directions are not the same speed:
        // coming apart is a hit and should land, coming back is a reward and should be watched.
        // Easing it here rather than in AvatarData is what keeps the animation ONE value - every
        // cell reads the same wholeness, so nothing can tear unevenly in time.
        private float _wholeness = 1f;

        // The target the current animation is heading for, and the rate that lands it in exactly
        // BreakTime or RepairTime - recomputed only when the target moves, so every change of
        // health takes the same time whatever its size.
        private float _wholenessTarget = 1f;
        private float _wholenessRate;

        // DRAWN, NOT ADDRESSED, and this is the one place in the project where that is right: the
        // tear pattern changes nothing about where the avatar is or what it collides with, so the
        // level's seed would only buy a body that breaks identically on every attempt. It is rerolled
        // in Reset, i.e. once per death, restart and respawn - the author's call, and the same thing
        // the blink timer above already does with UnityEngine.Random.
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

        // ARRIVING AND LEAVING ARE UNTOUCHABLE, and it has to be said HERE rather than left to the
        // scale reaching zero. Zero is only the LAST instant of a departure and the FIRST of an
        // arrival; every frame in between carries a real, shrinking radius, so an avatar that is
        // visibly a quarter of its size would still be killed by content it is standing in - which
        // is exactly the moment a checkpoint puts it back into a busy screen.
        //
        // Every screen that owns an avatar reads this one property to size its collider
        // (GameAvatarService, EditorAvatarService, MenuAvatarService all write
        // `InInvulnerability ? 0f : radius`), so one term here covers all three. GameCycleService's
        // own BlockDamage still covers the seconds AFTER the arrival lands - the two answer
        // different halves and neither replaces the other.
        //
        // WarmBake keeps its own copy of the dash window and deliberately does NOT gain this one: a
        // bake replays MOVEMENT, and an avatar in a bake never arrives or leaves.

        /// <summary> Whether the avatar currently cannot be hit at all. </summary>
        public bool InInvulnerability => _presenceRamp.IsRunning
                                         || _movement.InInvulnerability(_gameData.PlayerTime.Time,
                                             AvatarRules.DashInvulnerabilityTime);

        // IT ASKS EXACTLY WHAT Dash ASKS, RAMP INCLUDED, and the third term is not a nicety: this
        // property is what a BOT reads before deciding a dash is available, and Dash refuses one
        // while the arrival is playing without saying so. WarmBotDriver.ConsumeDash marks the slot's
        // press SPENT the moment it believes the dash was taken, so a route dashing across its first
        // slot - which is every route, since a run starts with SpawnTime of arrival and a checkpoint
        // respawn starts another - lost that dash for good and walked into what it was meant to
        // cross. That is the same failure the cooldown already caused once, from a second source.

        /// <summary> Whether a dash asked for right now would be taken rather than swallowed - by
        /// the arrival, by the cooldown, or by not having been touchable since the last one. </summary>
        public bool CanDash => !_presenceRamp.IsRunning
                               && _movement.CanDash(_gameData.PlayerTime.Time);

        // WHAT IS LEFT OF THE BODY AT ZERO HEALTH: ONE CELL. Not nothing - an avatar a player cannot
        // see is not a difficulty setting, it is a lost run - but not the handful of cells 0.15 used
        // to leave either, which read as health still in hand. With ghost cells the square is always
        // drawn, so one lit cell (the last in the tear order, which ShatterGridMath keeps fully lit
        // while anything is left) is enough to say "this is the last of it".
        // A skin's own minimum takes over the moment the skin format exists to carry one.

        /// <summary> How whole a body at zero health still is - one cell's worth. </summary>
        public const float MinWholeness = 1f / ShatterGridMath.CellCount;

        // FIXED DURATIONS RATHER THAN SPEEDS (2026-09-28). At a speed, a hit on a three-life run moved
        // a third of the body in 0.06 s and a one-life heal crawled no slower than a full respawn, so
        // small changes were over before anyone saw them. Every change now takes the same time: a hit
        // a little longer than its own knockback, a rebuild long enough to watch.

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

        // WHICH WAY THE AVATAR FACES IS A QUESTION ABOUT THE DIRECTION IT IS DRIVEN IN, AND ABOUT
        // NOTHING ELSE - not about how fast, which is what it used to be read off and what made the
        // WARM BOT WALK SIDEWAYS. That bot steers by TARGET, and AvatarMovement.Step reports the
        // speed actually TRAVELLED for a target: an avatar following a baked route lands on its
        // target every frame, so the number it reports is the ROUTE's own speed. A plan that crosses
        // the screen in a bar of music moves well under TravelSpeedThreshold of walking speed, the
        // travelling look therefore read "standing still" for most of a run, and the heading was
        // being lerped towards targetIdleAngle - a quarter-turn snap with no relation to where the
        // avatar was going. It slid along its route facing an axis.
        //
        // THE ZERO DIRECTION IS THE SHARPER HALF OF THE SAME BUG. AvatarStepResult.MoveAngle is
        // atan2(0, 0) = 0 when nothing is driving the avatar, i.e. "facing right" rather than "no
        // answer" - and TravelHoldTime keeps the travelling branch alive for a tenth of a second
        // after the last moving frame, so every arrival, on a route and on a cursor alike, yanked
        // the heading towards +X at RotateLerpSpeed. Holding the current angle is what "no answer"
        // has to mean; the idle snap belongs to an avatar that has actually stopped.
        //
        // The drive direction rather than Moving, because a dash launched from a standstill has a
        // direction (its idle vector) while Moving is false, and it must face the way it is thrown.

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

            // EVERY WAY BACK INTO A RUN COMES THROUGH HERE - a level starting, the pause menu's
            // Restart, a checkpoint respawn - so putting the spawn on Reset is what makes the
            // animation universal without any of those three learning it exists. It also reaches
            // the editor's preview player and the menu arena, which drive this same controller.
            Spawn(animated);

            ResetEmote();
        }

        // ARRIVING WITHOUT BEING REBUILT. Reset is "start this run again" and does far more than
        // begin an arrival - it drops the position, the timers and the emote - which is right for a
        // level starting and wrong for an avatar that is merely being SHOWN again. The editor's
        // preview toggle is exactly that case: turning it back on must not teleport the avatar to
        // the origin, so it takes this one.
        //
        // THE SCALE IS ZEROED HERE AND THAT IS HALF A BUG FIX. RunData carries the settings' own
        // default scale until the first UpdateAvatar runs, and the avatar is created and DRAWN
        // before that - so an arrival used to spend its first frame at full size in whatever pose
        // the init data holds, then snap. Starting at nothing means the first frame drawn is
        // nothing; the other half is the caller pushing RunData into the avatar the moment it is
        // created, since otherwise that first frame comes from the init data rather than from here.

        /// <summary> Starts the avatar arriving, without touching anything else about the run. </summary>
        public void Spawn(bool animated)
        {
            _animatePresence = animated;
            _presence = animated ? 0f : 1f;

            if (animated) _presenceRamp.BeginSpawn();
            else _presenceRamp.Cancel(out _);

            RunData.avatarScale = AvatarRules.AvatarScale * _presence;
        }

        // THE ONE THING RESET CANNOT SAY. A death is not a fresh start - the avatar has to leave
        // before anything comes back - so it is its own call, made by whoever owns the run
        // (Services.Game's GameAvatarService, off GameCycleService.GameDeath).
        //
        // What it does NOT do is remove the avatar: the inframe objects stay, at a scale that
        // reaches zero, and CollisionRadius reaches zero with them - CircleCollisionData.IsValid
        // requires a radius above zero, so a departed avatar skips the whole narrowphase rather
        // than merely being ignored by it. Removing it for real is the multiplayer-shaped version
        // of this feature and is written down in Docs/Plans/MULTIPLAYER_PLAN.md instead of guessed at
        // here.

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

        // NOTHING CALLS THIS YET, and that is the whole of its current job: the ping answers "which
        // of these avatars is me", which is not a question a single-player screen can ask. It is
        // built now because the ring it drives is the shield ring run backwards - the two are one
        // sweep in opposite directions (RingSweepMath) - so leaving it out would have meant writing
        // half a mechanism and coming back for the other half. See Docs/Plans/MULTIPLAYER_PLAN.md.

        /// <summary> Sends a ring out from the avatar in its own colour. </summary>
        public void Ping()
        {
            _pingTime = new TimePoint(_gameData.PlayerTime.Time);
        }

        // HEALTH IS PUSHED IN RATHER THAN READ OUT, because this class has no business knowing what
        // a run is: GameCycleService owns the life count on the game screen, the editor preview
        // refills it every frame so its avatar cannot die, and the menu arena has none at all. All
        // three simply say what the ring should show, and a screen that never says anything shows
        // no ring (SetLives is never called -> the count stays 0 -> AvatarData draws nothing).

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

        // THE DASH DECIDES ITS OWN LENGTH, AND THE WHOLE OF THAT DECISION IS HERE. A direction
        // player asks for a full dash; a cursor player asks for one that ENDS ON THE CURSOR, which is
        // the same dash scaled down - travel, i-frames and cooldown together
        // (AvatarMovement.DashFraction). Both are refused the same way when there is nothing to dash
        // towards: no direction at all, or a target too near to be worth a dash
        // (AvatarRules.MinDashFraction, the arrival radius). A refusal is silent and costs nothing - no cooldown, no
        // window, no statistic - because the press was never a dash.
        //
        // THE REACH IS THIS FRAME'S, not the constant: the level's Player Size and Speed tracks scale
        // every speed the avatar has, so the same cursor distance is a different fraction of a dash on
        // a level that animates them. It is read through the same GetSpeedScale the step uses a moment
        // later, so the fraction and the travel can never disagree.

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

            var time = _gameData.PlayerTime.Time;
            if (!_movement.CanDash(time))
                return false;

            DashCount++;
            _movement = _movement.StartDash(time, fraction);
            return true;
        }

        // A DASH WITH NO DIRECTION IS NO LONGER TAKEN AT ALL, and what stood here is worth the
        // epitaph because it was two fixes deep. In a CURSOR mode the avatar chases a point; dashing
        // while standing ON that point gave the dash nothing to aim along, and the avatar was thrown
        // out at dash speed along its idle angle and hauled straight back to the cursor at dash
        // speed - a dash fighting the thing that asked for it. The first fix gave it a real direction
        // instead of special-casing the branch, and since UnityEngine.Random is the defect
        // AvatarController.Damage was cured of, that direction was ADDRESSED rather than drawn: the
        // run's seed hashed against the dash's own ordinal, arbitrary to a player and identical to a
        // replay.
        //
        // IT IS GONE BECAUSE THE QUESTION IS GONE. Dash now refuses a press with no direction and a
        // target too near to dash to, which is the same rule for both inputs and the one a player can
        // actually predict - a dash that flies somewhere the player did not choose is exactly what a
        // high-skill player cannot build on, however reproducible the angle is. With it went the
        // HashRandom channel, one of the two places this class drew a number at all.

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

            // THE HEADING ONLY, and it stopped being a step input when the dash lost its launch
            // direction: a dash is steered frame by frame now, so there is no standstill dash left
            // for an idle angle to aim. What it still answers is which way a STOPPED avatar faces -
            // ResolveHeading snaps to the nearest quarter turn rather than leaving the body at
            // whatever angle the last step left it.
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

            // ARRIVING AND LEAVING ANSWER NO COMMAND, and that is the third thing the ramp gates
            // after the scale and the hitbox. An avatar being put into a level is not yet the
            // player's to steer and one compressing to a point is no longer theirs; either way an
            // input that still moved it would let a held stick drag a body that is visibly not
            // there yet, and on the death route it would let the player walk their own corpse.
            //
            // WHAT IS BLOCKED IS THE COMMAND, NOT THE PHYSICS. A knockback and a dash supply
            // directions of their own (see GetTargetMove's branch order), and neither can start
            // here: the whole ramp is invulnerable, so no hit lands, and Dash refuses below. An
            // in-flight knockback is left alone deliberately - Reset rebuilds the movement value
            // anyway, so the only way to be inside one is to have been shoved a moment before
            // dying, which is exactly the motion that should carry.
            var steerable = controlsEnabled && !_presenceRamp.IsRunning;

            var hasTarget = steerable && input.HasTarget;
            var direction = steerable ? input.Direction : float2.zero;

            // RunData IS THE POSITION, and this line is what keeps that true. The step produces a
            // position, but it is not the last word on it: the avatar service clamps it into the
            // camera bounds afterwards (BaseAvatarService.ClampToCameraView), and a checkpoint
            // respawn writes it outright. Both write RunData, and neither knows this type exists - so
            // the movement value has to be re-seeded from RunData each frame rather than carrying its
            // own copy forward. Without it an avatar held against the edge of the screen keeps
            // walking in the value while standing still on screen, and every frame drifts further.
            _movement = _movement.Advance(RunData.avatarPosition);

            _movement = _movement.Step(hasTarget, input.Target, direction, speeds,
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

            // Stepped beside Observe and for the same reason: this is the one place every consumer
            // of the avatar passes through once per simulated frame. DeltaTime is REAL seconds here
            // (PlayData's inframe clock takes raw Time.deltaTime, unbent by speedModifier), so an
            // arrival takes SpawnTime whatever speed the run was launched at - and freezes with a
            // pause, since a stopped clock reports a zero delta.
            if (_presenceRamp.Step(time.DeltaTime, out var presence, out _)) _presence = presence;

            // PUBLISHED BECAUSE THE CURSOR IS NOT THE AVATAR'S TO REACH. InframeCursorService lives
            // in Services.Root and belongs to no screen, so it cannot see whichever controller is
            // driving - but a pointer at full size beside an avatar that is not there yet is the
            // thing that reads as wrong. GameData is where the avatar already publishes the other
            // per-frame fact everything shares, its clock.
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
            RunData.dashTint = dashStrength * (inDash ? 1f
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
            RunData.avatarScale = frameData.Visible
                ? AvatarRules.AvatarScale * frameData.Size * _presence
                : 0f;

            // THE HEADING IS TURNED ONCE, OUTSIDE THE BRANCH, because it answers a different question
            // from the one the branch asks. Everything below is the TRAVELLING LOOK - the trail, the
            // squish, the eyes - which is rightly gated on how fast the avatar is going; which way it
            // FACES is not, and reading it off the same gate is what made the warm bot walk sideways.
            // See ResolveHeading.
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

            // THE BLINK IS STILL AN AMOUNT, the eyelids are what is gone: the same three branches
            // produce the same "how far shut is the upper lid" they always did, and the only change
            // is where it lands - EyeOpennessMath turns the pair of amounts into the eye's own
            // scale and offset instead of into a rectangle drawn over it. See that type for why.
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

        // THE EYE'S AUTHORED SIZE IS THE SCALE THE OFFSET IS MEASURED IN, and taking it from the
        // init data rather than from a constant is what keeps this working when the eye is retuned:
        // the pair is authored at 0.25 x 0.35 today and the author's own note is that the eye layout
        // is tuned finely, so a hard-coded height here would silently drift from it.

        private static void ApplyEyeOpenness(float openTop, float openBottom, RectTransform2D eyeTransform,
            out float2 scale, out float2 position)
        {
            scale = new float2(1f, EyeOpennessMath.Visible(openTop, openBottom));
            position = new float2(0f, EyeOpennessMath.OffsetY(openTop, openBottom, eyeTransform.size.y));
        }

        // ALL THREE RINGS AND THE SHELL IN ONE PLACE, because all of them are driven by state this
        // class already keeps: the shield off the damage AvatarMovement recorded, the ping off its
        // own point, the hitbox and the shell off the life count a screen pushed in. None of them
        // reads a clock of its own.
        //
        // THE HITBOX RING IS SILENT UNTIL A SCREEN SPEAKS. A segment count of 0 draws nothing, and
        // that is what an avatar nobody told about lives gets - rather than a ring of twelve dots
        // asserting an immortality the screen never claimed.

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
        // spent, otherwise the fraction of lives still in hand, floored at MinWholeness so the
        // avatar never vanishes entirely - the skeleton ring is what shows through, not the level.

        private void UpdateWholeness(TimeData time)
        {
            var alive = _livesKnown && _lifeCount > 0
                ? math.saturate(_lifeLeft / (float)_lifeCount)
                : 1f;
            var target = math.lerp(MinWholeness, 1f, alive);

            // MOVES AT A CONSTANT RATE RATHER THAN EASING IN. A lerp towards the target covers most
            // of the distance at once and then crawls, so the last cells drifted back for a second
            // after the rest had already landed - the author's words, it slowed down too much at the
            // end. MoveTowards has no such tail and arrives in a time the constants below state
            // outright.
            //
            // Two durations, and the longer one is the way back: a shell rebuilding itself is the
            // thing worth looking at. The rate is fixed when the target moves, so the whole change -
            // one life or all of them - lands in exactly that time.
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

            /// <summary> How long the body takes to lose the dash tint once the dash ends. </summary>
            public float dashTintFadeTime = 0.15f;

            /// <summary> How strong the dash trail and tint are for the shortest dash there is, as a
            /// fraction of a full dash's. A full dash is 1; everything between is linear in
            /// <see cref="AvatarMovement.DashFraction"/>. </summary>
            public float dashEffectMinStrength = 0.3f;

            // THE ASSET'S VALUES, AND 1.8x THE ONES THEY STARTED AT (x1.5, then x1.2). A dash
            // covers five times a walk's ground and its trail was leaving at barely more than the
            // walk's, so the particles fell out of the avatar instead of being left behind it.
            //
            // SLOWING THE WHOLE EMISSION WAS TRIED AND REVERTED - speed x0.6 against lifetime x1.7,
            // which keeps speed-times-lifetime (the reach a viewer actually reads) almost exactly
            // and only stretches how long the trail is legible. It looked worse, so the numbers are
            // back where they were; noted here so the next person weighing it knows it has been
            // seen rather than overlooked.
            //
            // An initializer that disagrees with the asset is the second answer AvatarRules' own
            // header is about, which is why these are copied rather than left at older numbers.
            public float2 dashEffectStartVelocityMin = new(-14.4f, 7.2f);
            public float2 dashEffectStartVelocityMax = new(-18f, -7.2f);
            public float damageEffectTime = 0.1f;
            [Header("Emotes")] public float emoteEyelidsLerpSpeed = 0.1f;
        }
    }
}