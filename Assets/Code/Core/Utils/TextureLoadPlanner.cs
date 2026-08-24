using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.Graphics;
using UnityEngine;

namespace BH.Core.Utils
{
    /// <summary>
    /// What the device this build runs on is like, as far as loading an image is concerned. Split
    /// out so the planner is testable without a phone.
    /// </summary>
    public readonly struct TextureDevice
    {
        public readonly bool IsMobile;

        public TextureDevice(bool isMobile)
        {
            IsMobile = isMobile;
        }

        /// <summary> The device actually running. </summary>
        public static TextureDevice Current => new(Application.isMobilePlatform);
    }

    /// <summary>
    /// The resolved decision for ONE image: everything <see cref="TextureDecoder"/> needs and
    /// nothing about where the image came from.
    /// </summary>
    public readonly struct TextureLoadPlan
    {
        /// <summary> Pack into a GPU-compressed format after decoding. </summary>
        public readonly bool Compress;

        /// <summary> Dither while compressing - slower, fewer artefacts. Ignored by the ETC
        /// encoders mobile platforms use. </summary>
        public readonly bool CompressHighQuality;

        /// <summary> Largest side allowed in memory, or 0 for no cap. </summary>
        public readonly int MaxSide;

        /// <summary> Build a mip chain. </summary>
        public readonly bool Mipmaps;

        /// <summary> How the image is sampled - the one purely artistic member here. </summary>
        public readonly FilterMode Filter;

        public TextureLoadPlan(bool compress, bool compressHighQuality, int maxSide, bool mipmaps,
            FilterMode filter)
        {
            Compress = compress;
            CompressHighQuality = compressHighQuality;
            MaxSide = maxSide;
            Mipmaps = mipmaps;
            Filter = filter;
        }

        /// <summary> What an image loads as when nothing is known about it - no cap, no compression,
        /// no mips, smoothed. Exactly how every image loaded before any of this existed. </summary>
        public static TextureLoadPlan Untouched => new(false, false, 0, false, FilterMode.Bilinear);

        public override string ToString()
            => $"compress={Compress}{(Compress && CompressHighQuality ? " (hq)" : string.Empty)}, " +
               $"maxSide={(MaxSide > 0 ? MaxSide.ToString() : "none")}, mips={Mipmaps}, filter={Filter}";
    }

    // THE ONE PLACE the author's half and the player's half of a texture decision meet, and the only
    // place either half is interpreted. The author says what the picture IS (TextureResource.Kind),
    // the player says what this device does with pictures (UserSettings.Graphics.Textures), and
    // neither can express the other's half - which is what keeps a level playing the same on every
    // device while a device still gets to protect itself.
    //
    // Where they disagree the CONTENT wins, and only in the restricting direction: pixel art is
    // never compressed and never mip-mapped however the player set those, because both destroy what
    // the kind exists to state, while nothing an author writes can make a device spend more memory
    // than the player allowed. The size cap is the one lever no kind may refuse - it is what bounds
    // the worst case a hostile or careless level can inflict, and a scaled-down image is still the
    // image.

    /// <summary>
    /// Turns an author's <see cref="TextureKind"/> and a player's
    /// <see cref="TexturesGraphicsSettings"/> into the one plan for loading a given image.
    /// </summary>
    public static class TextureLoadPlanner
    {
        /// <summary> Cap when the player left the size limit on Auto. </summary>
        public const int AutoMaxSideMobile = 2048;
        public const int AutoMaxSideDesktop = 4096;

        // Below this, compression is all cost and no benefit: a 32-pixel icon saves a few kilobytes
        // while its hard edges are exactly what a 4x4 block format smears, and small images are the
        // ones drawn at their own size where that smear is visible pixel for pixel.
        public const int MinCompressedSide = 64;

        /// <summary> The plan for an image, on the device this is running on. </summary>
        public static TextureLoadPlan Resolve(TextureKind kind, TexturesGraphicsSettings settings,
            in ImageHeader header)
            => Resolve(kind, settings, header, TextureDevice.Current);

        /// <summary> The plan for an image on a stated device. </summary>
        public static TextureLoadPlan Resolve(TextureKind kind, TexturesGraphicsSettings settings,
            in ImageHeader header, in TextureDevice device)
        {
            var maxSide = ResolveMaxSide(settings?.SizeLimit ?? TextureSizeLimit.Auto, device);
            var compress = ResolveCompression(settings?.Compression ?? TextureCompressionMode.Auto, device);
            var mipmaps = ResolveMipmaps(settings?.Mipmaps ?? TextureMipmapMode.Auto);

            // Pixel art refuses both of the lossy levers outright - see the header. It keeps the cap:
            // an image too large for the device is not playable at all, which no artistic intent
            // improves.
            if (kind == TextureKind.PixelArt)
            {
                compress = false;
                mipmaps = false;
            }

            if (compress && header.IsValid && Mathf.Min(header.Width, header.Height) < MinCompressedSide)
                compress = false;

            // Auto is treated as Graphic rather than as Photo: nobody said what the picture is, so
            // the careful encoder is the one to use. It costs load time, never quality.
            var highQuality = kind != TextureKind.Photo;

            var filter = kind == TextureKind.PixelArt ? FilterMode.Point : FilterMode.Bilinear;

            return new TextureLoadPlan(compress, highQuality, maxSide, mipmaps, filter);
        }

        private static bool ResolveCompression(TextureCompressionMode mode, in TextureDevice device)
            => mode switch
            {
                TextureCompressionMode.Off => false,
                TextureCompressionMode.On => true,
                _ => device.IsMobile,
            };

        private static bool ResolveMipmaps(TextureMipmapMode mode)
            => mode switch
            {
                TextureMipmapMode.Off => false,
                TextureMipmapMode.On => true,
                _ => true,
            };

        private static int ResolveMaxSide(TextureSizeLimit limit, in TextureDevice device)
            => limit switch
            {
                TextureSizeLimit.Unlimited => 0,
                TextureSizeLimit.Side1024 => 1024,
                TextureSizeLimit.Side2048 => 2048,
                TextureSizeLimit.Side4096 => 4096,
                _ => device.IsMobile ? AutoMaxSideMobile : AutoMaxSideDesktop,
            };
    }
}
