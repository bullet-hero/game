using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // Code, not the skin: the hitbox ring IS the hitbox and no skin may hide it. White because the ring has
    // no meaning a hue could express; a spent segment is near-black, not transparent. AVATAR_HUD_HISTORY.md

    /// <summary>
    /// Colours of the avatar's three rings - the same for every skin.
    /// </summary>
    public static class AvatarRingStyle
    {
        /// <summary> A hitbox segment backed by a life still in hand. </summary>
        public static readonly float4 HitboxLit = new(1f, 1f, 1f, 1f);

        /// <summary> A hitbox segment whose life is spent - the ring stays whole, the segment goes dark. </summary>
        public static readonly float4 HitboxDim = new(0.11f, 0.11f, 0.13f, 1f);

        /// <summary> The ring that contracts while the damage grace runs. </summary>
        public static readonly float4 Shield = new(1f, 1f, 1f, 0.9f);

        /// <summary> The identifying pulse. Per-player the moment more than one avatar exists. </summary>
        public static readonly float4 Ping = new(1f, 1f, 1f, 0.9f);
    }
}
