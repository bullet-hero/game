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

    // THE ONE PLACE the author's half and the player's half of a texture decision meet, and the only
    // place either half is interpreted. The author says what is true of the PICTURE (TextureResource's
    // Kind/Alpha/Sampling/Compression/WrapU/WrapV, carried here as a TextureAuthoring), the player
    // says what this device does with pictures (UserSettings.Graphics.Textures), and neither can
    // express the other's half - which is what keeps a level playing the same on every device while a
    // device still gets to protect itself.
    //
    // RESOLUTION ORDER IS LOAD BEARING: player first, author second, header veto third, cross-field
    // consistency last. What the author's half may do to the player's differs per axis, and the three
    // cases are the whole design rather than three special cases:
    //
    // - A MEMORY axis (compression) the author may only REFUSE, never demand, and may never touch at
    //   all in the case of the size cap - that one is what bounds the worst case a hostile or careless
    //   level can inflict, and a scaled-down image is still the image.
    // - A LOOK axis (sampling) the author WINS outright, because it costs the device nothing either
    //   way: point and bilinear sampling are the same silicon, so there is no budget for a player to
    //   protect and the level's own appearance is the only thing at stake. The player's Filtering
    //   still decides how a SMOOTHED image blends between mip levels, which genuinely is a device
    //   question.
    // - A COMPOSITION axis (wrap, per axis) has no player half at all: what lies outside an image is
    //   the level's own business, and no device has an opinion about it. Mirrored across the split,
    //   the compression encoder's EFFORT is the player's alone - the result is the same size in the
    //   same format either way, so all it costs is the player's own loading time.
    //
    // A KIND NO LONGER VETOES ANYTHING BY ITSELF EXCEPT MIP-MAPS. It SEEDS the two axes that used to
    // be folded into it - PixelArt seeds Sharp and a compression refusal, Gradient seeds a compression
    // refusal - so every level authored before they existed resolves exactly as it did, while an
    // author who wants one of those answers without the other can now say so. The mip veto stays with
    // the kind because a lower mip level IS a blurred copy, which is the one thing PixelArt exists to
    // forbid; refusing mips is not "preserve this image" in general, it trades aliasing for memory.
    //
    // ACCEPTED COST OF A COMPRESSION REFUSAL: an author who refuses it everywhere quadruples a phone's
    // texture memory, which is exactly what "an author may not author a device's memory budget" exists
    // to prevent. That was already reachable through Gradient and is now reachable honestly; the size
    // cap is the only remaining backstop, and it does hold. This is a price, not an oversight.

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

            // The author may only ever REFUSE this one, and Auto is where the kind's old veto lives on
            // as a seed. Refusing costs memory and is the author's to spend; demanding it back where
            // the player turned it off is not, which is why Allow reads the player's answer rather
            // than replacing it.
            var compress = ResolveCompression(settings?.Compression ?? TextureCompressionMode.Auto,
                device, authoring.Compression, kind);

            if (compress && header.IsValid && Mathf.Min(header.Width, header.Height) < MinCompressedSide)
                compress = false;

            var highQuality = ResolveCompressionQuality(
                settings?.CompressionQuality ?? TextureCompressionQuality.Auto, kind);

            // Sharp or soft is a LOOK and costs the same either way, so the author wins outright here
            // - the opposite direction from compression above, and the reason the two are separate
            // axes. What the player keeps is the flavour of soft: whether a smoothed image blends
            // between mip levels, which is a real device cost.
            var filter = ResolveFilter(settings?.Filtering ?? TextureFilterMode.Auto, mipmaps);
            filter = ApplySampling(filter, authoring.Sampling, kind);

            // Trilinear with no mip chain IS bilinear as far as the GPU is concerned. Folding that in
            // here rather than leaving it implicit is what keeps the editor's readout - which prints
            // the plan - from stating something the hardware never did.
            if (!mipmaps && filter == FilterMode.Trilinear) filter = FilterMode.Bilinear;

            // NOT keyed to Sampling, and that is the point of the two being separate members: refusing
            // to be AVERAGED while being scaled down is a property of pixel art alone, and a sharp
            // graphic reduced from 4096 to 1024 must still average or fifteen pixels in sixteen are
            // gone with no mip chain able to repair it. Sharp says how the result is DRAWN.
            var resample = kind == TextureKind.PixelArt ? FilterMode.Point : FilterMode.Bilinear;

            // The header proves a file CANNOT be transparent; the author is the only one who can say
            // an alpha channel that exists goes unused, since proving it needs every pixel read. The
            // claim therefore sits OUTSIDE the header's validity guard - inside it, Opaque would
            // silently do nothing on exactly the containers this reader cannot answer for, which is
            // where it is worth the most.
            var dropAlpha = authoring.Alpha == TextureAlpha.Opaque;

            return new TextureLoadPlan(compress, highQuality, maxSide, mipmaps, filter, resample,
                ResolveWrap(authoring.WrapU), ResolveWrap(authoring.WrapV), dropAlpha);
        }

        // The author's claim is asked FIRST and only ever narrows: Refuse ends it, Allow and Auto both
        // fall through to what the device wanted. The difference between those two is which answer the
        // kind's own seed gets to give - Allow is an author saying "never mind what this looks like,
        // pack it", which is the direction that gives memory BACK and is therefore always safe.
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

        // Pixel art because a block format smears exactly the hard edges it is made of, a gradient
        // because BC1 stores two 5:6:5 endpoints per 4x4 block and bands a ramp however carefully it
        // is encoded. These two are the veto TextureCompressionKind was split out of, kept as a seed
        // so no level authored before that axis existed changed by one texture.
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