using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.Services.Shared.Controls
{
    // The rest pose is ABSOLUTE: the phone flat, screen up, against gravity (no calibration). The input is
    // gravity in SCREEN space (the Input System rotates it). A component is a SINE, so sensitivity s reaches
    // full deflection at the tilt whose sine is sin(DefaultTiltAngle) / s.

    /// <summary> A gravity reading to a deflection in [-1, 1] per axis away from lying flat. Right edge down
    /// is +X, top edge down +Y (a marble rolling on the screen). </summary>
    public static class GyroTiltMath
    {
        /// <summary> Deflection for one gravity reading at a given sensitivity. Zero while the phone
        /// lies flat or the reading is empty. </summary>
        public static float2 Tilt(float3 gravity, float sensitivity)
        {
            var length = math.length(gravity);
            if (length < math.EPSILON) return float2.zero;

            // Normalized first: an accelerometer fallback reports gravity plus the hand's own motion, and
            // neither sensor promises a unit (g or m/s^2) - only the direction is the measurement.
            var down = gravity / length;
            var planar = down.xy;

            // Screen facing the floor: past 90 degrees the sine starts shrinking again, which would read
            // as the tilt easing off while the player keeps turning. Past that point the answer is simply
            // "all the way", in whichever direction the phone went over.
            if (down.z > 0f)
            {
                var planarLength = math.length(planar);
                return planarLength < math.EPSILON ? float2.zero : planar / planarLength;
            }

            var span = math.sin(math.radians(ControlsRules.DefaultTiltAngle))
                       / math.max(sensitivity, ControlsRules.MinSensitivity);
            return math.clamp(planar / span, -1f, 1f);
        }
    }
}
