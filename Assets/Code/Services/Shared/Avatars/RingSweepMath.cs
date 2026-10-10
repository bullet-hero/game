using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // Two rings, one motion, opposite directions: the shield contracts onto the body, the ping expands away.
    // A circular progress bar is not drawable (no clipping). LOCAL space, as HitboxRingMath.

    /// <summary>
    /// The contracting shield ring and the expanding ping ring: one sweep, run in either direction.
    /// </summary>
    public static class RingSweepMath
    {
        /// <summary> Where the shield ring starts, outside the body and clear of the hands. </summary>
        public const float ShieldStartRadius = 1.2f;

        /// <summary> Where it lands: the body's own rim. </summary>
        public const float ShieldEndRadius = 0.5f;

        /// <summary> Where a ping begins, at the body's rim. </summary>
        public const float PingStartRadius = 0.5f;

        /// <summary> How far it travels before it is gone. </summary>
        public const float PingEndRadius = 2f;

        /// <summary> How long a ping takes, in seconds. </summary>
        public const float PingDuration = 0.6f;

        // NOTHING HERE READS A CLOCK. The caller owns the elapsed time (AvatarController holds both
        // as TimePoints), so a test can walk the whole sweep without a LevelPlayer - which is the
        // same split AvatarController.IsInvulnerable already makes for the dash window.

        /// <summary> Whether a sweep that started <paramref name="elapsed"/> seconds ago is still
        /// running, and how far through it is. A duration of 0 switches the sweep off. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetProgress(float elapsed, float duration, out float t)
        {
            if (duration <= 0f || elapsed < 0f || elapsed >= duration)
            {
                t = 0f;
                return false;
            }

            t = elapsed / duration;
            return true;
        }

        /// <summary> The radius at <paramref name="t"/>, which is monotonic and hits both bounds exactly. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Radius(float t, float fromRadius, float toRadius)
            => math.lerp(fromRadius, toRadius, math.saturate(t));

        // FADES OUT RATHER THAN IN, both ways round: a shield that is about to expire and a ping
        // that has travelled its distance are the same statement, and starting either at full alpha
        // is what makes the first frame of it the loudest one.

        /// <summary> Alpha multiplier at <paramref name="t"/>: full at the start, nothing at the end. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Fade(float t) => 1f - math.saturate(t);
    }
}
