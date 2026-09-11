using System;

namespace BH.Services.Shared.Avatars
{
    [Flags]
    public enum AvatarShowMask
    {
        Background = 1 << 0,
        Eyes = 1 << 1,
        EyeTexts = 1 << 2,
        Hands = 1 << 3,
        CornerTexts = 1 << 4,
        Shadows = 1 << 5,
        HitboxRing = 1 << 6,
        ShieldRing = 1 << 7,
        PingRing = 1 << 8,
    }
}