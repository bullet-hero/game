using BH.SDK.Models.Enums.Settings;

namespace BH.Services.Shared.Utils
{
    // The order a settings dropdown OFFERS values in: Enum.GetValues sorts by NUMBER, which a file stores, so
    // an appended rung (Side512 = 5) breaks the ladder. A supplied list stops index == number: read via
    // LocalizedEnumDropdown.Value, write via SetValueWithoutNotify. Its own class so a test covers each enum.

    /// <summary> The order settings dropdowns offer each enum's values in. </summary>
    public static class SettingsEnumOrders
    {
        /// <summary> Off / on around the default, the shape every three-state device setting takes.
        /// </summary>
        public static readonly TextureCompressionMode[] TextureCompression =
        {
            TextureCompressionMode.Auto,
            TextureCompressionMode.Off,
            TextureCompressionMode.On,
        };

        /// <summary> The ladder itself: smallest to largest, with the two open-ended answers first.
        /// </summary>
        public static readonly TextureSizeLimit[] TextureSize =
        {
            TextureSizeLimit.Auto,
            TextureSizeLimit.Unlimited,
            TextureSizeLimit.Side512,
            TextureSizeLimit.Side1024,
            TextureSizeLimit.Side2048,
            TextureSizeLimit.Side4096,
            TextureSizeLimit.Side8192,
        };

        public static readonly TextureMipmapMode[] TextureMipmaps =
        {
            TextureMipmapMode.Auto,
            TextureMipmapMode.Off,
            TextureMipmapMode.On,
        };

        /// <summary> Sharpest to smoothest, which is how the difference reads on screen. </summary>
        public static readonly TextureFilterMode[] TextureFilter =
        {
            TextureFilterMode.Auto,
            TextureFilterMode.Point,
            TextureFilterMode.Bilinear,
            TextureFilterMode.Trilinear,
        };

        /// <summary> Cheapest first, since what this trades is the player's own loading time.
        /// </summary>
        public static readonly TextureCompressionQuality[] TextureCompressionQuality =
        {
            SDK.Models.Enums.Settings.TextureCompressionQuality.Auto,
            SDK.Models.Enums.Settings.TextureCompressionQuality.Fast,
            SDK.Models.Enums.Settings.TextureCompressionQuality.High,
        };
    }
}
