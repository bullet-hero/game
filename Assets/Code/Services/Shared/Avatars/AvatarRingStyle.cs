using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // CODE RATHER THAN THE SKIN, AND DELIBERATELY SO FOR NOW. Every other colour the avatar wears
    // lives in AvatarSkinState because a player will eventually choose it; these three do not,
    // because the skin format itself (BH.SDK.Models.AvatarSkin, an empty placeholder) is post-1.0
    // work. Putting them in AvatarSettings.asset instead would buy nothing and cost a hand-filled
    // colour per field in a file that already overrides the whole struct - and an asset field left
    // at its zero value is a transparent black ring nobody can see and nobody can explain.
    //
    // WHEN SKINS LAND, these become AvatarSkinState fields and the defaults below are what they
    // default to. The ping colour is the one that must become per-player: it is the answer to
    // "which of these is me" in a room full of avatars, so a shared default is only correct while
    // there is exactly one player.
    //
    // WHY WHITE. The ring has to read over whatever a level draws and over whatever body a skin
    // paints, and it carries no meaning of its own that a hue could express - unlike the damage
    // colour, which is red because a hit is red. Hue would also collide with the body: the shipped
    // avatar is blue across 213-263 degrees and a custom one can be anything, so the only axis
    // reliably free is lightness. THE SPENT SEGMENT IS DARK RATHER THAN TRANSPARENT, and that was
    // the first thing to fail in front of the author: a white dot at a quarter alpha over a pale
    // body is a white dot, so the ring read as full at every health. Opacity says "this is faint",
    // which is not the statement; near-black against white says "this one is gone" on any body and
    // over any level. The player's own opacity slider multiplies BOTH, so it stays a volume control
    // over the whole ring rather than the thing that encodes health.

    /// <summary>
    /// Colours of the avatar's three rings, until the skin format exists to carry them.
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
