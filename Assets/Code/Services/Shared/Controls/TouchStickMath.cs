using Unity.Mathematics;

namespace BH.Services.Shared.Controls
{
    // The on-screen stick's one piece of arithmetic, pulled out of TouchscreenDriver so it can be tested
    // without a touchscreen: everything else in that driver is finger bookkeeping against the Input
    // System, and the deflection is the part a player actually feels.
    //
    // Travel is a PIXEL distance by design: a thumb moves the same physical distance whatever the
    // screen's aspect is, so this one measurement stays in pixels while the positions around it are
    // screen fractions.

    /// <summary>
    /// How far an on-screen stick reads as deflected, from its origin and the finger on it.
    /// </summary>
    public static class TouchStickMath
    {
        /// <summary> The stick's deflection, [-1, 1] per axis and never longer than 1: the finger's
        /// distance from the origin measured in pixels, divided by the travel it takes to reach full
        /// deflection. Positions are screen fractions with y up. </summary>
        public static float2 Deflection(float2 positionFraction, float2 originFraction,
            float2 screenSize, float travelPixels)
        {
            var travel = math.max(travelPixels, math.EPSILON);
            var offset = (positionFraction - originFraction) * screenSize / travel;

            return math.lengthsq(offset) > 1f ? math.normalize(offset) : offset;
        }
    }
}
