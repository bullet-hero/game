using System.Text;
using UnityEngine;

namespace BH.Core.Utils
{
    /// <summary>
    /// The words a <see cref="TextureLoadReport"/> line needs that are not numbers or format names.
    /// Supplied by the caller so this file resolves no localization of its own.
    /// </summary>
    public readonly struct TextureReportLabels
    {
        public readonly string NotLoaded;
        public readonly string UnknownSource;
        public readonly string Mips;
        public readonly string AlphaDropped;

        public TextureReportLabels(string notLoaded, string unknownSource, string mips,
            string alphaDropped)
        {
            NotLoaded = notLoaded;
            UnknownSource = unknownSource;
            Mips = mips;
            AlphaDropped = alphaDropped;
        }

        /// <summary> Plain English, for a log line and for tests. </summary>
        public static TextureReportLabels Default
            => new("not loaded", "unknown source", "mips", "alpha dropped");
    }

    /// <summary>
    /// What one image actually became, as facts rather than as a plan: the file's own header on one
    /// side, the texture that is now in memory on the other.
    /// </summary>
    public readonly struct TextureLoadFacts
    {
        /// <summary> What the file said, or an invalid header when it could not be read. </summary>
        public readonly ImageHeader Source;

        /// <summary> False when the image is not in memory at all - it failed to load, or its level
        /// is not open. Every other field is meaningless then. </summary>
        public readonly bool Loaded;

        public readonly int Width;
        public readonly int Height;
        public readonly TextureFormat Format;
        public readonly int MipCount;
        public readonly FilterMode Filter;
        public readonly TextureWrapMode WrapU;
        public readonly TextureWrapMode WrapV;

        public TextureLoadFacts(in ImageHeader source, bool loaded, int width, int height,
            TextureFormat format, int mipCount, FilterMode filter, TextureWrapMode wrapU,
            TextureWrapMode wrapV)
        {
            Source = source;
            Loaded = loaded;
            Width = width;
            Height = height;
            Format = format;
            MipCount = mipCount;
            Filter = filter;
            WrapU = wrapU;
            WrapV = wrapV;
        }

        /// <summary> The facts for an image that is not in memory. </summary>
        public static TextureLoadFacts Unloaded(in ImageHeader source)
            => new(source, false, 0, 0, default, 0, FilterMode.Bilinear, TextureWrapMode.Clamp,
                TextureWrapMode.Clamp);

        /// <summary> Whether the decode gave up the alpha channel the file could have carried. Read
        /// off the two sides rather than remembered, which is what makes it impossible to be
        /// stale. </summary>
        public bool AlphaDropped
            => Loaded && Source.IsValid && Source.HasAlpha && !FormatHasAlpha(Format);

        private static bool FormatHasAlpha(TextureFormat format)
            => format switch
            {
                TextureFormat.RGB24 or TextureFormat.RGB565 or TextureFormat.DXT1
                    or TextureFormat.ETC_RGB4 or TextureFormat.ETC2_RGB or TextureFormat.BC4
                    or TextureFormat.BC6H or TextureFormat.RGB9e5Float => false,
                _ => true,
            };
    }

    // WHAT AN IMAGE BECAME IS DERIVED, NEVER STORED. Every failure mode this exists to surface is
    // silent on screen: a level that quietly loaded at half its authored resolution, one whose images
    // quietly stayed uncompressed because the format was unsupported, and - since an author can now
    // declare an image opaque - one whose transparency was thrown away on a claim that was wrong.
    // All three look exactly like a level that loaded normally.
    //
    // A REPORT COULD HAVE BEEN RECORDED AT DECODE TIME AND THREADED BACK through the loaders,
    // ResourceManager and the registries, and was not: every reimport, settings change and level
    // reload would then be a chance for the stored copy to disagree with the texture it describes,
    // which is the one thing a diagnostic must never do. Both halves are already in hand wherever the
    // question is asked - the file is on disk and the texture is in TextureRegistry - so this reads
    // them and formats. Nothing is cached.
    //
    // It takes no Texture2D and no Profiler, which is what makes it testable at all: the caller
    // extracts the handful of numbers, and the memory figure is a formula rather than a platform's
    // own answer. That figure is therefore an ESTIMATE of the ideal layout and says so - a driver is
    // free to pad a row - but it is comparable between two images, which is what an author is
    // actually asking.

    /// <summary> Turns what an image became into one line an author can read. </summary>
    public static class TextureLoadReport
    {
        /// <summary> One line describing the image, or the "not loaded" label when there is none.
        /// </summary>
        public static string Describe(in TextureLoadFacts facts, in TextureReportLabels labels)
        {
            if (!facts.Loaded) return labels.NotLoaded;

            var builder = new StringBuilder();

            if (facts.Source.IsValid)
                builder.Append(facts.Source.Width).Append('x').Append(facts.Source.Height)
                    .Append(' ').Append(facts.Source.Format).Append(" → ");
            else
                builder.Append(labels.UnknownSource).Append(" → ");

            builder.Append(facts.Width).Append('x').Append(facts.Height)
                .Append(' ').Append(facts.Format);

            if (facts.MipCount > 1)
                builder.Append(" · ").Append(facts.MipCount).Append(' ').Append(labels.Mips);

            builder.Append(" · ").Append(FormatMemory(
                EstimateMemory(facts.Width, facts.Height, facts.Format, facts.MipCount)));

            // One wrap when the axes agree, both when they do not: an author who tiled along one
            // axis only has to be able to see that it landed, and every other image would otherwise
            // grow a second identical word.
            builder.Append(" · ").Append(facts.Filter).Append('/').Append(facts.WrapU);
            if (facts.WrapU != facts.WrapV) builder.Append('/').Append(facts.WrapV);

            if (facts.AlphaDropped) builder.Append(" · ").Append(labels.AlphaDropped);

            return builder.ToString();
        }

        // A mip chain adds a third to the base level in the limit (1 + 1/4 + 1/16 + ...), but only in
        // the limit - it is summed level by level instead, because a compressed format never goes
        // below one block and the tail of a tall thin image is nothing like the closed form.

        /// <summary> Roughly what the texture occupies, in bytes: the ideal layout, summed over its
        /// mip levels. </summary>
        public static long EstimateMemory(int width, int height, TextureFormat format, int mipCount)
        {
            if (width <= 0 || height <= 0) return 0;

            var levels = Mathf.Max(1, mipCount);
            var total = 0L;

            for (var level = 0; level < levels; level++)
            {
                var levelWidth = Mathf.Max(1, width >> level);
                var levelHeight = Mathf.Max(1, height >> level);
                total += LevelSize(levelWidth, levelHeight, format);
            }

            return total;
        }

        // A block format stores a whole 4x4 block or nothing, so a 1-pixel mip level still costs one
        // block. Rounding up is what keeps a long chain's tail from reading as free.
        private static long LevelSize(int width, int height, TextureFormat format)
        {
            var blockBytes = CompressedBlockBytes(format);
            if (blockBytes > 0)
            {
                var blocksX = (width + 3) / 4;
                var blocksY = (height + 3) / 4;
                return (long)blocksX * blocksY * blockBytes;
            }

            return (long)width * height * UncompressedBytesPerPixel(format);
        }

        private static int CompressedBlockBytes(TextureFormat format)
            => format switch
            {
                TextureFormat.DXT1 or TextureFormat.DXT1Crunched => 8,
                TextureFormat.ETC_RGB4 or TextureFormat.ETC_RGB4Crunched
                    or TextureFormat.ETC2_RGB or TextureFormat.ETC2_RGBA1 or TextureFormat.BC4 => 8,
                TextureFormat.DXT5 or TextureFormat.DXT5Crunched or TextureFormat.BC5
                    or TextureFormat.BC6H or TextureFormat.BC7
                    or TextureFormat.ETC2_RGBA8 or TextureFormat.ETC2_RGBA8Crunched
                    or TextureFormat.ASTC_4x4 => 16,
                _ => 0,
            };

        private static int UncompressedBytesPerPixel(TextureFormat format)
            => format switch
            {
                TextureFormat.Alpha8 or TextureFormat.R8 => 1,
                TextureFormat.RGB565 or TextureFormat.RGBA4444 or TextureFormat.ARGB4444
                    or TextureFormat.RG16 or TextureFormat.R16 or TextureFormat.RHalf => 2,
                TextureFormat.RGB24 => 3,
                TextureFormat.RGBAHalf or TextureFormat.RGBA64 => 8,
                TextureFormat.RGBAFloat => 16,
                _ => 4,
            };

        /// <summary> A byte count as an author reads it. </summary>
        public static string FormatMemory(long bytes)
        {
            if (bytes >= 1024L * 1024L) return $"{bytes / (1024f * 1024f):0.0} MB";
            if (bytes >= 1024L) return $"{bytes / 1024f:0.0} KB";
            return $"{bytes} B";
        }
    }
}