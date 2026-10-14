using BH.SDK.Models;
using BH.SDK.Models.Values;

namespace BH.Services.Shared.Avatars
{
    // Gamma-space lerps: the colour path is pass-through. The damage burst stays the default red - it is a
    // signal, not decoration (Docs/Issues/AVATAR_HUD_HISTORY.md).

    /// <summary> What picking colours in the Avatar screen writes: the body colours and eyes as picked,
    /// the rest derived from the first two body colours. A hand-written file never passes through this.
    /// </summary>
    public static class AvatarSkinDerivation
    {
        /// <summary> How far the hands are lifted from colour 0 towards white. </summary>
        public const float HandsLift = 0.35f;

        /// <summary> The alpha of both trails. </summary>
        public const float TrailAlpha = 0.6f;

        /// <summary> How far the dash tint goes from colour 0 towards colour 1. </summary>
        public const float DashBodyShift = 0.4f;

        /// <summary> Derives hands, trails and the dash tint from <paramref name="skin"/>'s body colours, and
        /// puts the shadow and the damage burst back to their defaults. </summary>
        public static void FromColors(AvatarSkin skin)
        {
            var first = skin.Colors[0];
            var second = skin.Colors[skin.Colors.Count > 1 ? 1 : 0];

            skin.Hands = Lerp(first, new Color4Value(1f, 1f, 1f, first.A), HandsLift);
            skin.MoveEffect = new Color4Value(first.R, first.G, first.B, TrailAlpha);
            skin.DashEffect = new Color4Value(second.R, second.G, second.B, TrailAlpha);
            skin.DashBody = Lerp(first, second, DashBodyShift);
            skin.Shadow = AvatarSkinDefaults.Shadow();
            skin.DamageEffect = AvatarSkinDefaults.DamageEffect();
        }

        private static Color4Value Lerp(Color4Value a, Color4Value b, float t) => new(
            a.R + (b.R - a.R) * t,
            a.G + (b.G - a.G) * t,
            a.B + (b.B - a.B) * t,
            a.A + (b.A - a.A) * t);
    }
}