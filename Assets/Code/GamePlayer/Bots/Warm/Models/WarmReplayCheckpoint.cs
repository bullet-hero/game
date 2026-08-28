using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // THE VERIFIER'S OWN AVATAR, AND IT IS DELIBERATELY NOT AvatarController. That type lives three
    // assemblies above this one, owns a clock it reads out of GameData, and spends most of its lines
    // on a squish spring, an eye tween and an emote blend - none of which move anything. What the two
    // share is AvatarStepMath, which IS the movement, and that is the whole of what a verifier needs
    // to be honest.
    //
    // IT IS A VALUE, NOT AN OBJECT, because a repair pass REWINDS: the bake keeps one of these per
    // slot boundary and restores it wholesale when a window is re-planned. A mutable controller would
    // have to be unwound field by field, and the first field anyone forgot would make the replay
    // disagree with itself across a repair - which is precisely the class of bug a verifier must not
    // have.
    //
    // TIME IS THE LEVEL'S, IN SECONDS, so every window here is compared exactly as AvatarController
    // compares its own: TimePoint.IsActive is `window >= delta && delta >= 0`, restated below rather
    // than reached for, since that type is private to a class in another assembly.

    /// <summary> The replayed avatar's whole state at one point of a verification pass. </summary>
    public readonly struct WarmReplayCheckpoint
    {
        /// <summary> Long enough ago that no window can still be open - what "never dashed" reads as,
        /// with no separate case anywhere. </summary>
        private const float Never = -1e9f;

        /// <summary> Where the replayed avatar stands. </summary>
        public readonly float2 Position;

        /// <summary> Level time the current dash started at. </summary>
        public readonly float DashStarted;

        /// <summary> The direction that dash was launched with; unit, or zero. </summary>
        public readonly float2 DashDirection;

        /// <summary> Whether it was launched with a direction rather than from a standstill. </summary>
        public readonly bool DashHadMove;

        /// <summary> Level time the last COUNTED hit landed at. </summary>
        public readonly float DamagedAt;

        /// <summary> Which way that hit shoved the avatar; unit, or zero. </summary>
        public readonly float2 KnockoutDirection;

        private WarmReplayCheckpoint(float2 position, float dashStarted, float2 dashDirection,
            bool dashHadMove, float damagedAt, float2 knockoutDirection)
        {
            Position = position;
            DashStarted = dashStarted;
            DashDirection = dashDirection;
            DashHadMove = dashHadMove;
            DamagedAt = damagedAt;
            KnockoutDirection = knockoutDirection;
        }

        /// <summary> An avatar standing at the start of the level, having done nothing yet. </summary>
        public static WarmReplayCheckpoint At(float2 position)
            => new(position, Never, float2.zero, false, Never, float2.zero);

        /// <summary> The same avatar, one step further on. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public WarmReplayCheckpoint Advance(float2 position)
            => new(position, DashStarted, DashDirection, DashHadMove, DamagedAt, KnockoutDirection);

        /// <summary> The same avatar, having just launched a dash. </summary>
        public WarmReplayCheckpoint StartDash(float time, float2 direction)
        {
            var length = math.length(direction);
            var hasMove = length > math.EPSILON;
            return new WarmReplayCheckpoint(Position, time,
                hasMove ? direction / length : float2.zero, hasMove, DamagedAt, KnockoutDirection);
        }

        // A HIT IS AN EVENT WITH A DURATION, NOT A FRAME, and reproducing that is what makes the
        // replay's count mean the same thing as the game's. GameCycleService.ProcessDamage takes ONE
        // life and then blocks damage for DamageTimeout - a whole second - so a level that parks the
        // avatar inside a wall for a second and a half costs it one life, not ninety. The replay
        // counted every frame of the overlap and reported 25 to 31 hits where the run took 3, which
        // sent the repair machinery chasing phantoms with its whole budget.
        //
        // THE SHOVE IS REPRODUCED TOO, exactly as AvatarController.Damage aims it: away from the
        // collision point, captured once. It was left out on the grounds that a knockback invalidates
        // every frame after it - which is true and is the point. The real avatar IS thrown, so a
        // replay that keeps following the route measures a position the game will never be in.

        /// <summary> The same avatar, having just been hit and shoved. </summary>
        public WarmReplayCheckpoint Damage(float time, float2 direction)
        {
            var length = math.length(direction);
            return new WarmReplayCheckpoint(Position, DashStarted, DashDirection, DashHadMove,
                time, length > math.EPSILON ? direction / length : float2.zero);
        }

        /// <summary> Inside the dash's movement window. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool InDash(float time, float dashTime) => IsActive(time - DashStarted, dashTime);

        // A DASH GRANTS i-FRAMES, AND THE VERIFIER HAS TO HONOUR THEM OR IT LIES IN THE ONE DIRECTION
        // THAT MATTERS. Levels here are authored around crossing a solid obstacle by dashing through
        // it - a rule of the game, not a detail - and the live avatar service stops asking the
        // collision pass about an i-framed avatar at all. A verifier that kept asking would report a
        // hit on every deliberate crossing and send the repair pass chasing a route around something
        // the player is meant to go straight through.

        /// <summary> Untouchable right now. A window of 0 switches i-frames off entirely, which is
        /// what a level authored against solid obstacles needs - so it must not read as
        /// invulnerable on the launch frame. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Invulnerable(float time, float window)
            => window > 0f && IsActive(time - DashStarted, window);

        /// <summary> Whether a dash asked for now would be taken rather than swallowed. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CanDash(float time, float cooldown) => time >= DashStarted + cooldown;

        /// <summary> Inside the knockback: the avatar is flying and answers no input. The same
        /// window AvatarController calls InDamage. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool InDamage(float time, float damageTime) => IsActive(time - DamagedAt, damageTime);

        /// <summary> Whether another collision right now would be IGNORED, exactly as
        /// GameCycleService ignores one inside its own timeout. This is what makes a replayed hit
        /// count mean the same thing as a played one. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool DamageBlocked(float time, float timeout) => IsActive(time - DamagedAt, timeout);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsActive(float delta, float window) => window >= delta && delta >= 0f;
    }
}
