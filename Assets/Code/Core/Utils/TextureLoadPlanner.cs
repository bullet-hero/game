using BH.Core.Models;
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

        /// <summary> How the finished texture is sampled when it is drawn. </summary>
        public readonly FilterMode Filter;

        // SAMPLING AND RESAMPLING ARE TWO QUESTIONS, and they were one member only while the sole
        // producer of Point was TextureKind.PixelArt. Reducing an image by averaging is what keeps a
        // photograph from aliasing - a single tap from 4096 to 1024 keeps one pixel in sixteen and
        // throws the rest away, which the mip chain then cannot repair because the detail is gone.
        // Sampling the finished texture with hard edges afterwards is a look. A player asking for
        // Point everywhere is asking for the second, and answering the first with it would quietly
        // ruin every large image on the one device where the size cap always bites.
        //
        // So this member is the AUTHOR's alone. Only PixelArt resamples with Point, because refusing
        // to be averaged is what that kind MEANS; nothing a player sets reaches it.

        /// <summary> How the image is filtered while it is being resized. </summary>
        public readonly FilterMode Resample;

        /// <summary> What the image does past its own edges. </summary>
        public readonly TextureWrapMode Wrap;

        /// <summary> The author's claim that this image's alpha channel goes unused. The decoder ORs
        /// it with what the file itself proves. </summary>
        public readonly bool DropAlpha;

        // No default parameter values, deliberately: a defaulted DropAlpha is a call site silently
        // opting out of the author's own claim, and a defaulted Resample is one opting out of the
        // split above. Every caller states all eight.
        public TextureLoadPlan(bool compress, bool compressHighQuality, int maxSide, bool mipmaps,
            FilterMode filter, FilterMode resample, TextureWrapMode wrap, bool dropAlpha)
        {
            Compress = compress;
            CompressHighQuality = compressHighQuality;
            MaxSide = maxSide;
            Mipmaps = mipmaps;
            Filter = filter;
            Resample = resample;
            Wrap = wrap;
            DropAlpha = dropAlpha;
        }

        /// <summary> What an image loads as when nothing is known about it - no cap, no compression,
        /// no mips, smoothed, clamped. Exactly how every image loaded before any of this existed.
        /// </summary>
        public static TextureLoadPlan Untouched => new(false, false, 0, false, FilterMode.Bilinear,
            FilterMode.Bilinear, TextureWrapMode.Clamp, false);

        public override string ToString()
            => $"compress={Compress}{(Compress && CompressHighQuality ? " (hq)" : string.Empty)}, " +
               $"maxSide={(MaxSide > 0 ? MaxSide.ToString() : "none")}, mips={Mipmaps}, " +
               $"filter={Filter}, resample={Resample}, wrap={Wrap}, dropAlpha={DropAlpha}";
    }

    // THE ONE PLACE the author's half and the player's half of a texture decision meet, and the only
    // place either half is interpreted. The author says what is true of the PICTURE (TextureResource's
    // Kind/Alpha/Wrap, carried here as a TextureAuthoring), the player says what this device does with
    // pictures (UserSettings.Graphics.Textures), and neither can express the other's half - which is
    // what keeps a level playing the same on every device while a device still gets to protect itself.
    //
    // RESOLUTION ORDER IS LOAD BEARING: player first, kind veto second, header veto third, cross-field
    // consistency last. A kind may VETO a destructive transform and may SEED an Auto; it may never
    // override an explicit player choice, and it may never touch the size cap - that one is what
    // bounds the worst case a hostile or careless level can inflict, and a scaled-down image is still
    // the image.
    //
    // TWO AXES HAVE NO SECOND HALF AT ALL, in opposite directions. Wrap is the author's alone: what
    // lies outside an image is composition, and no device has an opinion about it. The compression
    // encoder's effort is the player's alone: the result is the same size in the same format either
    // way, so the only thing it costs is the player's own loading time.
    //
    // ACCEPTED COST OF Gradient: two of five kinds now refuse compression, and unlike pixel art - which
    // is small by nature, and which MinCompressedSide already exempts - a gradient is a large backdrop
    // by nature. An author who classifies every image Gradient quadruples a phone's texture memory,
    // which is exactly what "an author may not author a device's memory budget" exists to prevent. The
    // size cap is the only remaining backstop, and it does hold. This is a price, not an oversight.

    /// <summary>
    /// Turns an author's <see cref="TextureAuthoring"/> and a player's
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
        public static TextureLoadPlan Resolve(in TextureAuthoring authoring,
            TexturesGraphicsSettings settings, in ImageHeader header)
            => Resolve(authoring, settings, header, TextureDevice.Current);

        /// <summary> The plan for an image on a stated device. </summary>
        public static TextureLoadPlan Resolve(in TextureAuthoring authoring,
            TexturesGraphicsSettings settings, in ImageHeader header, in TextureDevice device)
        {
            var kind = authoring.Kind;

            var maxSide = ResolveMaxSide(settings?.SizeLimit ?? TextureSizeLimit.Auto, device);
            var compress = ResolveCompression(settings?.Compression ?? TextureCompressionMode.Auto, device);
            var mipmaps = ResolveMipmaps(settings?.Mipmaps ?? TextureMipmapMode.Auto);

            // Pixel art refuses every lossy lever outright, and a gradient refuses the one that bands
            // it. Both keep the cap: an image too large for the device is not playable at all, which
            // no artistic intent improves.
            if (kind is TextureKind.PixelArt or TextureKind.Gradient) compress = false;
            if (kind == TextureKind.PixelArt) mipmaps = false;

            if (compress && header.IsValid && Mathf.Min(header.Width, header.Height) < MinCompressedSide)
                compress = false;

            var highQuality = ResolveCompressionQuality(
                settings?.CompressionQuality ?? TextureCompressionQuality.Auto, kind);

            var filter = ResolveFilter(settings?.Filtering ?? TextureFilterMode.Auto, mipmaps);
            if (kind == TextureKind.PixelArt) filter = FilterMode.Point;

            // Trilinear with no mip chain IS bilinear as far as the GPU is concerned. Folding that in
            // here rather than leaving it implicit is what keeps the editor's readout - which prints
            // the plan - from stating something the hardware never did.
            if (!mipmaps && filter == FilterMode.Trilinear) filter = FilterMode.Bilinear;

            var resample = kind == TextureKind.PixelArt ? FilterMode.Point : FilterMode.Bilinear;

            // The header proves a file CANNOT be transparent; the author is the only one who can say
            // an alpha channel that exists goes unused, since proving it needs every pixel read. The
            // claim therefore sits OUTSIDE the header's validity guard - inside it, Opaque would
            // silently do nothing on exactly the containers this reader cannot answer for, which is
            // where it is worth the most.
            var dropAlpha = authoring.Alpha == TextureAlpha.Opaque;

            return new TextureLoadPlan(compress, highQuality, maxSide, mipmaps, filter, resample,
                ResolveWrap(authoring.Wrap), dropAlpha);
        }

        private static bool ResolveCompression(TextureCompressionMode mode, in TextureDevice device)
            => mode switch
            {
                TextureCompressionMode.Off => false,
                TextureCompressionMode.On => true,
                _ => device.IsMobile,
            };

        // Auto is treated as Graphic rather than as Photo: nobody said what the picture is, so the
        // careful encoder is the one to use. It costs load time, never quality. This is the one place
        // a player setting's Auto reads the author's half, and it may only ever SEED it - Fast and
        // High are explicit choices and win outright.
        private static bool ResolveCompressionQuality(TextureCompressionQuality quality, TextureKind kind)
            => quality switch
            {
                TextureCompressionQuality.Fast => false,
                TextureCompressionQuality.High => true,
                _ => kind != TextureKind.Photo,
            };

        private static bool ResolveMipmaps(TextureMipmapMode mode)
            => mode switch
            {
                TextureMipmapMode.Off => false,
                TextureMipmapMode.On => true,
                _ => true,
            };

        private static FilterMode ResolveFilter(TextureFilterMode mode, bool mipmaps)
            => mode switch
            {
                TextureFilterMode.Point => FilterMode.Point,
                TextureFilterMode.Bilinear => FilterMode.Bilinear,
                TextureFilterMode.Trilinear => FilterMode.Trilinear,
                _ => mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear,
            };

        // Written as a switch rather than a cast even though the values line up, for the reason
        // DisplayModeUtils gives: a cast is a silent dependency on an enum this project does not own.
        private static TextureWrapMode ResolveWrap(TextureWrapKind wrap)
            => wrap switch
            {
                TextureWrapKind.Repeat => TextureWrapMode.Repeat,
                TextureWrapKind.Mirror => TextureWrapMode.Mirror,
                _ => TextureWrapMode.Clamp,
            };

        private static int ResolveMaxSide(TextureSizeLimit limit, in TextureDevice device)
            => limit switch
            {
                TextureSizeLimit.Unlimited => 0,
                TextureSizeLimit.Side512 => 512,
                TextureSizeLimit.Side1024 => 1024,
                TextureSizeLimit.Side2048 => 2048,
                TextureSizeLimit.Side4096 => 4096,
                TextureSizeLimit.Side8192 => 8192,
                _ => device.IsMobile ? AutoMaxSideMobile : AutoMaxSideDesktop,
            };
    }
}