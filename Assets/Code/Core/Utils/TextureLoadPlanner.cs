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

        // Sampling and resampling are two questions: averaging is what keeps a large image from aliasing (a
        // single tap from 4096 to 1024 keeps one pixel in sixteen). So this member is the AUTHOR's alone, and
        // only PixelArt resamples with Point; a player's global Point must never reach it.

        /// <summary> How the image is filtered while it is being resized. </summary>
        public readonly FilterMode Resample;

        /// <summary> What the image does past its left and right edges. </summary>
        public readonly TextureWrapMode WrapU;

        /// <summary> What the image does past its top and bottom edges. </summary>
        public readonly TextureWrapMode WrapV;

        /// <summary> The author's claim that this image's alpha channel goes unused. The decoder ORs
        /// it with what the file itself proves. </summary>
        public readonly bool DropAlpha;

        // No default parameter values, deliberately: a defaulted DropAlpha is a call site silently
        // opting out of the author's own claim, and a defaulted Resample is one opting out of the
        // split above. Every caller states all nine.
        public TextureLoadPlan(bool compress, bool compressHighQuality, int maxSide, bool mipmaps,
            FilterMode filter, FilterMode resample, TextureWrapMode wrapU, TextureWrapMode wrapV,
            bool dropAlpha)
        {
            Compress = compress;
            CompressHighQuality = compressHighQuality;
            MaxSide = maxSide;
            Mipmaps = mipmaps;
            Filter = filter;
            Resample = resample;
            WrapU = wrapU;
            WrapV = wrapV;
            DropAlpha = dropAlpha;
        }

        /// <summary> What an image loads as when nothing is known about it - no cap, no compression,
        /// no mips, smoothed, clamped. Exactly how every image loaded before any of this existed.
        /// </summary>
        public static TextureLoadPlan Untouched => new(false, false, 0, false, FilterMode.Bilinear,
            FilterMode.Bilinear, TextureWrapMode.Clamp, TextureWrapMode.Clamp, false);

        public override string ToString()
            => $"compress={Compress}{(Compress && CompressHighQuality ? " (hq)" : string.Empty)}, " +
               $"maxSide={(MaxSide > 0 ? MaxSide.ToString() : "none")}, mips={Mipmaps}, " +
               $"filter={Filter}, resample={Resample}, " +
               $"wrap={WrapU}{(WrapU == WrapV ? string.Empty : "/" + WrapV)}, dropAlpha={DropAlpha}";
    }

    // The one place the author's and the player's half meet; the resolution ORDER is load-bearing (player,
    // author, header veto, consistency) and what the author may do differs per axis. A kind seeds, never
    // vetoes, except mips. Docs/Architecture/TEXTURE_LOADING.md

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
            var mipmaps = ResolveMipmaps(settings?.Mipmaps ?? TextureMipmapMode.Auto);

            // The one veto a kind still owns on its own behalf: a lower mip level is a blurred copy,
            // which is exactly what pixel art exists to forbid. It keeps the cap, like every kind - an
            // image too large for the device is not playable at all, which no artistic intent improves.
            if (kind == TextureKind.PixelArt) mipmaps = false;

            // The author may only ever REFUSE this one; Auto is where the kind's old veto lives on as a seed.
            // Allow reads the player's answer rather than replacing it.
            var compress = ResolveCompression(settings?.Compression ?? TextureCompressionMode.Auto,
                device, authoring.Compression, kind);

            if (compress && header.IsValid && Mathf.Min(header.Width, header.Height) < MinCompressedSide)
                compress = false;

            var highQuality = ResolveCompressionQuality(
                settings?.CompressionQuality ?? TextureCompressionQuality.Auto, kind);

            // Sharp or soft is a LOOK and costs the same either way, so the author wins outright (the
            // opposite of compression); the player keeps whether a smoothed image blends between mips.
            var filter = ResolveFilter(settings?.Filtering ?? TextureFilterMode.Auto, mipmaps);
            filter = ApplySampling(filter, authoring.Sampling, kind);

            // Trilinear with no mip chain IS bilinear as far as the GPU is concerned. Folding that in
            // here rather than leaving it implicit is what keeps the editor's readout - which prints
            // the plan - from stating something the hardware never did.
            if (!mipmaps && filter == FilterMode.Trilinear) filter = FilterMode.Bilinear;

            // NOT keyed to Sampling: refusing to be AVERAGED while scaled down is a property of pixel art
            // alone, and a sharp graphic reduced from 4096 to 1024 must still average. Sharp says how it is
            // DRAWN.
            var resample = kind == TextureKind.PixelArt ? FilterMode.Point : FilterMode.Bilinear;

            // The header proves a file CANNOT be transparent; only the author can say an existing alpha goes
            // unused. The claim sits OUTSIDE the header's validity guard, or Opaque would do nothing exactly
            // on the containers the reader cannot answer for.
            var dropAlpha = authoring.Alpha == TextureAlpha.Opaque;

            return new TextureLoadPlan(compress, highQuality, maxSide, mipmaps, filter, resample,
                ResolveWrap(authoring.WrapU), ResolveWrap(authoring.WrapV), dropAlpha);
        }

        // The author's claim is asked FIRST and only narrows: Refuse ends it, Allow and Auto fall through to
        // the device's wish. Allow gives memory BACK, so it is always safe.
        private static bool ResolveCompression(TextureCompressionMode mode, in TextureDevice device,
            TextureCompressionKind claim, TextureKind kind)
        {
            if (claim == TextureCompressionKind.Refuse) return false;
            if (claim == TextureCompressionKind.Auto && SeedsRefusal(kind)) return false;

            return mode switch
            {
                TextureCompressionMode.Off => false,
                TextureCompressionMode.On => true,
                _ => device.IsMobile,
            };
        }

        // Pixel art, because a block format smears hard edges; a gradient, because BC1 bands a ramp (two
        // 5:6:5 endpoints per 4x4 block). A seed, so no level authored before the axis existed changed.
        private static bool SeedsRefusal(TextureKind kind)
            => kind is TextureKind.PixelArt or TextureKind.Gradient;

        // Sharp wins outright; Smooth wins outright and is the only thing that can UNDO a player's
        // global Point (it asks for trilinear and lets the mip fold below reduce it, rather than
        // guessing here); Auto is where the kind seeds, which is what pixel art used to do by itself.
        private static FilterMode ApplySampling(FilterMode filter, TextureSampling sampling,
            TextureKind kind)
            => sampling switch
            {
                TextureSampling.Sharp => FilterMode.Point,
                TextureSampling.Smooth => filter == FilterMode.Point ? FilterMode.Trilinear : filter,
                _ => kind == TextureKind.PixelArt ? FilterMode.Point : filter,
            };

        // Auto is treated as Graphic, not Photo: nobody said what the picture is, so the careful encoder
        // (costs load time, never quality). A player's Auto may only SEED the author's half; Fast/High win.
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