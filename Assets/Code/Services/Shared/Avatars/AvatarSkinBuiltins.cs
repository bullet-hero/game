using BH.SDK.Models;
using BH.SDK.Models.Primitives;

namespace BH.Services.Shared.Avatars
{
    /// <summary> The skins the game carries without a file. </summary>
    public static class AvatarSkinBuiltins
    {
        /// <summary> The classic avatar - a fresh instance each time, since a model is mutable. </summary>
        public static AvatarSkin Classic => new() { Id = AvatarSkinId.Classic, Name = "Classic" };
    }
}