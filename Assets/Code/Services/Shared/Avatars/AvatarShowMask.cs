using System;

namespace BH.Services.Shared.Avatars
{
    [Flags]
    public enum AvatarShowMask
    {
        Background = 1 << 0,
        Eyes = 1 << 1,
        Eyelids = 1 << 2,
        EyeTexts = 1 << 3,
        Hands = 1 << 4,
        CornerTexts = 1 << 5,
        Shadows = 1 << 6,
    }
}