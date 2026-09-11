using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // THE EYE CLOSES ITSELF; THERE IS NO EYELID. What this replaces was a Square.Fill child of each
    // eye, painted in the BODY's colour and grown over the eye from the top - i.e. the eye was never
    // closed, it was COVERED by a rectangle that happened to match what was behind it. That only
    // works where the body is behind it, and the lid's corners are square while the body is any
    // shape a skin likes: every part of a lid that overhangs the silhouette paints the body's colour
    // onto the level instead, as two square notches stuck to the avatar. No lid size avoids it, and
    // custom skins make it certain.
    //
    // Squashing the eye has nothing to overhang, works for an eye of any form (the eye is a
    // hard-coded Circle.Fill today and becomes a skin field the moment skins land), and costs four
    // fewer inframe objects per avatar - which matters once every player in a room has one.
    //
    // WHAT IS LOST is the straight lid edge: the eye goes elliptical rather than being sliced by a
    // horizontal line. That is what JSAB and Afterbeat both do. A TILTED lid is not lost because
    // there was none - every eyelid transform in AvatarSettings.asset carries rotation 0 and
    // AvatarEmote has no angle field at all; a future tilt is a rotation on the eye itself.

    /// <summary>
    /// Closing an eye by squashing it: the two lid amounts become a vertical scale and an offset.
    /// </summary>
    public static class EyeOpennessMath
    {
        // THE STILL EDGE IS THE WHOLE POINT, and it is what makes this read as a lid rather than as
        // a shrinking eye: the upper amount leaves the BOTTOM edge exactly where it was and the
        // lower amount leaves the TOP edge where it was, so either one alone closes from its own
        // side and the two together meet in the middle. Both edges fall out of the pair below
        // algebraically - bottom is (openBottom - 0.5) * height and top is (0.5 - openTop) * height,
        // neither mentioning the other amount - which is exactly what the tests pin.

        /// <summary> How much of the eye's height is still showing, in [0, 1]. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Visible(float openTop, float openBottom)
            => math.saturate(1f - math.saturate(openTop) - math.saturate(openBottom));

        /// <summary> Where the remaining sliver sits, relative to the eye's own centre. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float OffsetY(float openTop, float openBottom, float eyeHeight)
            => (math.saturate(openBottom) - math.saturate(openTop)) * 0.5f * eyeHeight;
    }
}
