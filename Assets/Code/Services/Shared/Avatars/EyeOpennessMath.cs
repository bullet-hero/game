using System.Runtime.CompilerServices;
using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // The eye closes itself; there is no lid. A square lid overhangs a non-square body and paints the body's
    // colour onto the level. Lost: the straight lid edge. Docs/Issues/AVATAR_HUD_HISTORY.md

    /// <summary>
    /// Closing an eye by squashing it: the two lid amounts become a vertical scale and an offset.
    /// </summary>
    public static class EyeOpennessMath
    {
        // The still edge is the point: each amount closes from its own side, neither mentioning the other
        // (tests pin it).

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
