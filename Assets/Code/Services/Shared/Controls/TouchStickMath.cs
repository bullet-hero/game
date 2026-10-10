using Unity.Mathematics;

namespace BH.Services.Shared.Controls
{
    // The stick's deflection, separate from TouchscreenDriver so it is testable. Travel is a PIXEL distance
    // (a thumb moves the same distance on any aspect) while the positions around it are screen fractions.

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
