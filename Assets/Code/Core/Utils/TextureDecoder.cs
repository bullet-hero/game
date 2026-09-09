using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace BH.Core.Utils
{
    // Decoding a level's image is one call (ImageConversion.LoadImage) and three decisions around
    // it, and the order matters because each one closes off the next:
    //
    // - LOADIMAGE PICKS THE FORMAT ITSELF, from the container: JPG becomes RGB24, PNG becomes
    //   ARGB32, whatever the texture was constructed as. So an opaque PNG arrives with an alpha
    //   channel it does not use, and an alpha channel is what forces a shape onto the transparent
    //   render path (ShapeInstancesGroup.IsFormatOpaque) AND what makes Compress pick BC3 over BC1.
    //   Both are fixed by repacking it into an alpha-less format, which is the one thing here that
    //   is not a quality trade at all - it is the same pixels, drawn faster, in less memory.
    // - COMPRESS NEEDS THE CPU COPY, so "drop the CPU copy" (markNonReadable) and "compress" cannot
    //   both be decided at decode time; the copy is released afterwards instead, by Apply.
    // - RESIZING IS A GPU BLIT, and a blit reads the SOURCE's filterMode rather than the target's -
    //   which is why the source's is set before blitting rather than the result's after. It also
    //   means the blit is filtered by plan.Resample and NOT by plan.Filter: those are two questions
    //   (see TextureLoadPlan), and reading the drawing filter here would let a player who picked
    //   Point globally turn every downscale into a nearest-neighbour one.
    //
    // Nothing here reads pixels back into managed memory: a 4096 image is 64 MB of Color32 that way,
    // which is precisely the allocation the size cap exists to avoid. Everything is a blit, and the
    // only readback is ReadPixels into the texture that is being built anyway.

    /// <summary>
    /// Turns an image file's bytes into the texture a <see cref="TextureLoadPlan"/> asks for.
    /// </summary>
    public static class TextureDecoder
    {
        /// <summary> Decodes <paramref name="bytes"/> under <paramref name="plan"/>, or null if the
        /// bytes are not an image Unity can read. </summary>
        public static Texture2D Decode(byte[] bytes, in TextureLoadPlan plan, string uri = null)
        {
            if (bytes == null || bytes.Length == 0) return null;

            var header = ImageHeaderReader.Read(bytes);
            var resize = header.IsValid &&
                         ResolveTargetSize(header.Width, header.Height, plan.MaxSide, out _, out _);

            // A resize throws the first decode away anyway, so it is decoded flat and unreadable;
            // otherwise the decode is already the final texture, and only compression can still
            // need the CPU copy it would drop.
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, !resize && plan.Mipmaps);
            if (!source.LoadImage(bytes, resize || !plan.Compress))
            {
                Discard(source);
                return null;
            }

            var decodedAlpha = GraphicsFormatUtility.HasAlphaChannel(source.graphicsFormat);

            // Sized from the DECODED texture rather than from the header: a file this reader does
            // not recognise still has a size, and it is the one the cap has to be applied to.
            ResolveTargetSize(source.width, source.height, plan.MaxSide, out var width, out var height);
            if (plan.Compress) AlignForCompression(ref width, ref height, plan.MaxSide);

            // Three separate reasons to rebuild the texture rather than keep what LoadImage made.
            // The mip one is a fallback rather than an expectation - TextureDecodeContractTests pins
            // that LoadImage keeps the chain, and this is what happens on the day it stops.
            // The plan carries the AUTHOR's claim, this ORs it with what the file itself proves.
            // Neither is inside the other's guard: a header that cannot answer must not silence the
            // author, and an author who said nothing must not silence the header.
            var dropAlpha = decodedAlpha && (plan.DropAlpha || (header.IsValid && !header.HasAlpha));
            var missingMips = plan.Mipmaps && source.mipmapCount <= 1;

            var texture = source;
            if (width != source.width || height != source.height || dropAlpha || missingMips)
            {
                var repacked = Repack(source, width, height, decodedAlpha && !dropAlpha, plan);

                Discard(source);
                if (repacked == null) return null;
                texture = repacked;
            }

            if (plan.Compress && texture.isReadable)
                texture.Compress(plan.CompressHighQuality);

            // Releases the CPU copy of everything that still has one - the repack path keeps it
            // until here precisely so Compress can run. Mips are already built, so they are not
            // regenerated.
            if (texture.isReadable) texture.Apply(false, true);

            texture.filterMode = plan.Filter;

            // Per axis rather than through wrapMode, which writes all three at once: a strip that
            // tiles along one axis and is clamped on the other is ordinary authored content, and
            // setting the aggregate would silently flatten the pair into whatever U said.
            texture.wrapModeU = plan.WrapU;
            texture.wrapModeV = plan.WrapV;

            LogResult(texture, header, plan, uri);
            return texture;
        }

        /// <summary> The size an image loads at under a cap, preserving its aspect ratio. Returns
        /// false when it already fits and nothing has to be resized. </summary>
        public static bool ResolveTargetSize(int sourceWidth, int sourceHeight, int maxSide,
            out int width, out int height)
        {
            width = sourceWidth;
            height = sourceHeight;

            if (sourceWidth <= 0 || sourceHeight <= 0 || maxSide <= 0) return false;
            if (sourceWidth <= maxSide && sourceHeight <= maxSide) return false;

            var scale = (float)maxSide / Mathf.Max(sourceWidth, sourceHeight);
            width = Mathf.Max(1, Mathf.RoundToInt(sourceWidth * scale));
            height = Mathf.Max(1, Mathf.RoundToInt(sourceHeight * scale));
            return true;
        }

        // Every texture here is a working copy that must not outlive the call, and the loaders run
        // in Play mode while the tests and any Editor tooling do not - Object.Destroy is a no-op
        // with an error attached outside Play mode, which would leak one full-size decode per image.
        private static void Discard(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        // Block formats work in 4x4 blocks, and Texture2D.Compress on a texture whose side is not a
        // multiple of four does NOTHING - no exception, no warning, the texture simply stays
        // uncompressed (TextureDecodeContractTests pins it). So a player who turned compression on
        // would get it on some of a level's images and not others, with nothing on screen saying
        // which. Rounding to the nearest multiple is what makes the setting mean what it says; the
        // cost is up to two pixels of scale on each axis, and it is only paid when compressing.
        private static void AlignForCompression(ref int width, ref int height, int maxSide)
        {
            width = AlignSide(width, maxSide);
            height = AlignSide(height, maxSide);
        }

        private static int AlignSide(int side, int maxSide)
        {
            if (side % 4 == 0) return side;

            var up = side + (4 - side % 4);
            if (maxSide <= 0 || up <= maxSide) return up;

            // Rounding up would break the cap, which is the one promise here that is not a
            // preference - so this one rounds down instead.
            return Mathf.Max(4, side - side % 4);
        }

        // Halving repeatedly rather than blitting straight to the target: one bilinear tap from
        // 4096 to 2048 samples a quarter of the source pixels and drops the rest, which is aliasing
        // the mip chain was going to fix and now cannot, because the detail is already gone. Point
        // RESAMPLING (pixel art, and only pixel art) takes the direct path instead - averaging is
        // exactly what that kind refuses.
        private static Texture2D Repack(Texture2D source, int width, int height, bool alpha,
            in TextureLoadPlan plan)
        {
            var previousActive = RenderTexture.active;
            var previousFilter = source.filterMode;

            // Graphics.Blit filters with the SOURCE texture's own mode - and the mode that matters
            // while RESIZING is plan.Resample, never the one the finished texture is drawn with.
            source.filterMode = plan.Resample;

            RenderTexture current = null;
            try
            {
                var stepWidth = source.width;
                var stepHeight = source.height;
                Texture step = source;

                if (plan.Resample != FilterMode.Point)
                {
                    while (stepWidth > width * 2 && stepHeight > height * 2)
                    {
                        stepWidth = Mathf.Max(width, stepWidth / 2);
                        stepHeight = Mathf.Max(height, stepHeight / 2);

                        var half = RenderTexture.GetTemporary(stepWidth, stepHeight, 0,
                            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                        half.filterMode = FilterMode.Bilinear;
                        Graphics.Blit(step, half);

                        if (current != null) RenderTexture.ReleaseTemporary(current);
                        current = half;
                        step = half;
                    }
                }

                var target = RenderTexture.GetTemporary(width, height, 0,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                target.filterMode = plan.Resample;
                Graphics.Blit(step, target);

                if (current != null) RenderTexture.ReleaseTemporary(current);
                current = target;

                RenderTexture.active = target;

                var format = alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24;
                var result = new Texture2D(width, height, format, plan.Mipmaps);
                result.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                result.Apply(plan.Mipmaps, false);
                return result;
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (current != null) RenderTexture.ReleaseTemporary(current);
                if (source != null) source.filterMode = previousFilter;
            }
        }

        // One line per image, at Log level, because every failure mode here is silent on screen: a
        // level that quietly loads at half its authored resolution, or one whose images quietly
        // stayed uncompressed because the format was not supported, both look exactly like a level
        // that loaded normally.
        private static void LogResult(Texture2D texture, in ImageHeader header,
            in TextureLoadPlan plan, string uri)
        {
            if (string.IsNullOrEmpty(uri)) return;

            var resized = header.IsValid && (header.Width != texture.width || header.Height != texture.height);
            var compressed = GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat);
            if (!resized && !compressed && !plan.Mipmaps && !plan.DropAlpha
                && texture.wrapModeU == TextureWrapMode.Clamp
                && texture.wrapModeV == TextureWrapMode.Clamp) return;

            var wrap = texture.wrapModeU == texture.wrapModeV
                ? texture.wrapModeU.ToString()
                : $"{texture.wrapModeU}/{texture.wrapModeV}";
            var source = header.IsValid ? $"{header.Width}x{header.Height}" : "?";
            BHLogger.Log($"Texture {uri}: {source} -> {texture.width}x{texture.height} " +
                         $"{texture.format}, mips={texture.mipmapCount}, wrap={wrap}" +
                         (plan.DropAlpha ? ", alpha dropped" : string.Empty) +
                         (plan.Compress && !compressed ? " (compression unavailable)" : string.Empty));
        }
    }
}