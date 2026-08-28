using BH.GamePlayer.Models;
using System.Runtime.CompilerServices;
using BH.Shared;
using Unity.Mathematics;

namespace BH.GamePlayer.Utils
{
    // WHERE THE AVATAR ENDS UP AFTER ONE FRAME, AND THE ONLY PLACE THAT ANSWERS IT. Services.Shared's
    // AvatarController owns everything an avatar LOOKS like - the squish spring, the eyes, the hands,
    // the emote blend - and calls this for the one thing that is not a look: its position.
    //
    // THE SPLIT EXISTS BECAUSE A SECOND CONSUMER APPEARED. The warm bot bakes a route before the run
    // and then VERIFIES it by replaying the avatar frame by frame against the real collision pass; a
    // verifier stepping the avatar with its own copy of this arithmetic is a verifier that certifies
    // a route the game will not actually fly. So there is one copy, and the bake and the game both
    // call it - exactly the reason GetSpeedScale below was already shared with the reflex bot.
    //
    // IT LIVES IN GamePlayer RATHER THAN BESIDE AvatarController because the dependency runs that
    // way: Services.Shared references this assembly and not the reverse, so the bake (which is
    // native, jobs-bound and therefore this assembly's) could never have reached upward for it.
    //
    // IT TAKES PLAIN VALUES, NOT AN AvatarInput. That type is Services.Shared's, and pulling it down
    // here would drag the whole avatar layer with it for two fields.

    /// <summary> One frame of avatar movement: the same step the player's avatar takes. </summary>
    public static class AvatarStepMath
    {
        // WELL UNDER WHAT A PLAYER CAN SEE and well over the noise a resting stick, a moving camera or
        // a pointer between two pixels produces. The avatar is about 0.5 across.

        /// <summary> How close to a target counts as standing on it, in world units. </summary>
        public const float ArrivedDistance = 0.01f;

        /// <summary> What every speed the avatar has is multiplied by: the level's own Speed track,
        /// times as much of the player's size as <paramref name="sizeSpeedInfluence"/> lets through. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GetSpeedScale(float size, float speed, float sizeSpeedInfluence)
            => math.lerp(1f, size, math.saturate(sizeSpeedInfluence)) * speed;

        // THE THREE BRANCHES ARE ORDERED, AND THE ORDER IS THE MEANING OF "UNCONTROLLED". A hit takes
        // movement away, so it outranks every other branch, the dash included - a dash that still
        // steered during a knockback would let the player cancel their own knockback with a button.

        /// <summary> Which way the avatar is driven this frame, and how fast, before scaling. </summary>
        public static void GetTargetMove(in AvatarStepState state, float2 direction, bool moving,
            float length, in AvatarStepSpeeds speeds, out float2 targetDirection, out float targetSpeed)
        {
            if (state.InDamage)
            {
                targetDirection = state.KnockoutDirection;
                targetSpeed = speeds.KnockoutSpeed;
                return;
            }

            if (!state.InDash)
            {
                targetDirection = direction;
                targetSpeed = speeds.MoveSpeed;
                return;
            }

            if (moving)
            {
                targetDirection = direction;
                targetSpeed = speeds.DashSpeed;
                return;
            }

            targetDirection = BHMath.GetVector(state.IdleAngle);
            targetSpeed = state.InitialDashHasMove ? speeds.DashSpeed * length : speeds.DashSpeed;
        }

        // TWO PROPERTIES HERE EACH FIX A REAL BUG AND LOOK LIKE NOTHING:
        //
        // A DASH KEEPS THE DIRECTION IT WAS LAUNCHED WITH rather than re-aiming at the target every
        // frame. A target is a point the avatar is already closing on, so a re-aimed dash reverses the
        // moment it overshoots and spends the rest of dashTime oscillating around it, covering nothing
        // - which made a cursor dash useless against the one burst its direction-mode twin gives.
        //
        // ARRIVING IS A SNAP ONTO THE TARGET, not a step of exactly the remaining distance. The two
        // look identical and are not: `position += dir * dist` where `dir = toTarget / dist` leaves a
        // rounding residue about one float epsilon wide, which is the same order as the "is there any
        // distance left" test - so a held, motionless target alternated between "moving" and "stopped"
        // every frame and the avatar sat there flickering its squish, its eyes and its move trail.
        //
        // The step clamp is deliberately SKIPPED during a dash: a dash covers dashSpeed * dashTime by
        // design, and clamping it to the distance left would make a dash with the target nearby do
        // nothing at all, destroying the fixed dash distance the whole balance is built on.

        /// <summary> Advances <paramref name="state"/> by one frame against this frame's control. </summary>
        public static AvatarStepResult Step(in AvatarStepState state, bool hasTarget, float2 target,
            float2 direction, in AvatarStepSpeeds speeds, float deltaTime)
        {
            var length = math.length(direction);
            var distanceToTarget = 0f;
            var arrived = false;

            if (hasTarget && state.InDash && state.InitialDashHasMove)
            {
                direction = state.DashDirection;
                length = 1f;
            }
            else if (hasTarget)
            {
                var toTarget = target - state.Position;
                distanceToTarget = math.length(toTarget);

                // Inside the arrival radius the avatar IS on its target: no direction, which also
                // means Moving stays false - and that is the visible half of the fix above, since the
                // twitch was never the position moving but everything driven off "am I moving".
                arrived = distanceToTarget <= ArrivedDistance;

                direction = !arrived && distanceToTarget > math.EPSILON
                    ? toTarget / distanceToTarget
                    : float2.zero;
                length = math.length(direction);
            }

            var moving = length > 0f;

            GetTargetMove(state, direction, moving, length, speeds,
                out var targetDirection, out var targetSpeed);

            // Both scalings land on targetSpeed rather than on the three settings they come from, so
            // walking, dashing and the knockback a hit gives are scaled by exactly the same number - a
            // dash that kept its own speed while the walk was halved would cover a distance the whole
            // dashSpeed/dashTime balance was never tuned for.
            targetSpeed *= speeds.Scale;

            var step = targetSpeed * deltaTime;

            // IT APPROACHES AT THE SPEED THE DISTANCE NEEDS, NOT AT FULL SPEED WITH THE OVERSHOOT
            // CLAMPED OFF AFTERWARDS, and the POSITION is identical either way - the snap below
            // already lands exactly on the target. What changes is what everything else is told.
            //
            // TargetSpeed used to read full walking speed for a step of a hundredth of a unit,
            // because "how fast am I driven" was answered by the setting rather than by the travel.
            // The avatar's own move trail is emitted at that velocity, so during the small steps a
            // followed route is made of, the particles were launched as if the avatar were sprinting
            // while the avatar barely moved - and they sat on top of it instead of trailing behind
            // it. AvatarController reads this back to decide whether the avatar is TRAVELLING at all.
            //
            // The knockback and the dash are excluded on purpose: both cover a distance the balance
            // is built on rather than closing on a point, and throttling either to what is left in
            // front of it is exactly the bug the dash's own comment above describes.
            if (hasTarget && !state.InDash && !state.InDamage && moving && step > distanceToTarget)
            {
                targetSpeed = deltaTime > 0f ? distanceToTarget / deltaTime : 0f;
                step = distanceToTarget;
            }

            // An avatar that has already arrived falls through to the ordinary line, where its own
            // direction is zero and the step adds nothing - while a knockback, which sets a direction
            // of its own, still moves. Following the last hundredth of a unit would be chasing noise.
            var position = hasTarget && !state.InDash && !arrived && distanceToTarget <= step
                ? target
                : state.Position + targetDirection * step;

            return new AvatarStepResult(position, targetDirection, targetSpeed, moving, arrived);
        }
    }
}
