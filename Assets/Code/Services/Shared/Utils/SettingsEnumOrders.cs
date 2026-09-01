using BH.SDK.Models.Enums.Settings;

namespace BH.Services.Shared.Utils
{
    // WHAT ORDER A SETTINGS DROPDOWN OFFERS ITS VALUES IN, for the enums whose declaration order is
    // not the order a player should read them in.
    //
    // LocalizedEnumDropdown falls back to Enum.GetValues when it is handed no list, and that orders
    // by NUMERIC VALUE - which is fine only while an enum's numbers happen to be the ladder. A
    // member's number is what a settings FILE stores, so a new rung is always appended
    // (TextureSizeLimit.Side512 = 5, Side8192 = 6) and the numbers stop being the ladder the moment
    // one is. Without an explicit list the size dropdown reads 512 after 4096.
    //
    // Handing over a list also changes how the value is read BACK, and the two go together or the
    // screen breaks: with the fallback, an index into the offered list equals the member's number by
    // coincidence, which is what made `(TextureSizeLimit)field.index` correct. It stops being correct
    // at the instant an order is supplied. Every dropdown listed here therefore reads through
    // LocalizedEnumDropdown.Value and writes through SetValueWithoutNotify, never through index.
    //
    // It is a class of its own so the arrays can be TESTED - SettingsValues needs a live UI Toolkit
    // panel and is out of EditMode's reach entirely, while "does this list cover its enum exactly
    // once" is the actual regression: the day someone appends Side16384 and forgets this file, the
    // dropdown silently stops offering it.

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
