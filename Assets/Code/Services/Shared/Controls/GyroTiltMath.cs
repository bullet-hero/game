using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.Services.Shared.Controls
{
    // THE REST POSE IS ABSOLUTE: the phone lying flat, screen up, measured against gravity. There is no
    // calibration and no stored neutral point any more - both made "centre" mean however the phone
    // happened to be held at some earlier moment (a level start, a rotation), and players read the
    // resulting constant drift as a broken sensor. Gravity needs no integration and cannot drift, so an
    // up that comes from it is the same up on every frame of every session.
    //
    // The input is gravity in SCREEN space. The Input System rotates sensor values for the current
    // screen orientation itself (InputSettings.compensateForScreenOrientation, on by default), so x is
    // always the screen's right and y its top, whichever way the phone is turned - this type only ever
    // sees the result, which is also what makes it testable with no device at all.
    //
    // A gravity component is the SINE of the tilt about the other axis, so the span is a sine too:
    // Sensitivity 1 reaches full deflection at ControlsRules.DefaultTiltAngle, and sensitivity s at the
    // tilt whose sine is sin(DefaultTiltAngle) / s.

    /// <summary>
    /// A motion sensor's gravity reading, turned into a deflection in [-1, 1] per axis away from lying
    /// flat. Tilting the right edge down reads as +X, the top edge down as +Y - the way a marble on the
    /// screen would roll.
    /// </summary>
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
