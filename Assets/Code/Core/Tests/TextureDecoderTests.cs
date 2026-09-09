using BH.Core.Utils;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace BH.Core.Tests
{
    // What the decoder promises, in the order the promises matter: an image never comes out bigger
    // than the cap, an opaque file never comes out with an alpha channel (that is the whole opaque
    // render path), "compress" actually compresses, and NOTHING here changes the colours. The last
    // one is why every case that resamples is checked against the colour it started with - the
    // repack path goes through a RenderTexture, and a wrong colour space there would tint every
    // level's images without a single error anywhere.
    public class TextureDecoderTests
    {
        private static readonly Color32 Flat = new(180, 90, 40, 255);

        private static byte[] EncodePng(TextureFormat format, int width, int height, Color32 color)
        {
            var texture = new Texture2D(width, height, format, false);
            var pixels = new Color32[width * height];
            for (var i = 0; i < pixels.Length; i++) pixels[i] = color;
            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            var bytes = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return bytes;
        }

        // The result is deliberately non-readable, so reading it back means going through the GPU -
        // the same way anything else in the project inspects a loaded texture.
        private static Color32 ReadCenter(Texture2D texture)
        {
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;

                var readable = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(texture.width / 2f, texture.height / 2f, 1, 1), 0, 0, false);
                readable.Apply(false, false);

                var pixel = readable.GetPixels32()[0];
                Object.DestroyImmediate(readable);
                return pixel;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void AssertCloseTo(Color32 expected, Color32 actual, int tolerance = 3)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, $"red: {expected} vs {actual}");
            Assert.AreEqual(expected.g, actual.g, tolerance, $"green: {expected} vs {actual}");
            Assert.AreEqual(expected.b, actual.b, tolerance, $"blue: {expected} vs {actual}");
        }

        // Nine positional arguments, several of them adjacent bools, is the signature a test
        // transposes silently - so every case here builds its plan by name. The two filter questions
        // are separate parameters on purpose: a test that means "pixel art" sets both, and one that
        // means "the player chose Point" sets only the first. The two wrap axes take one parameter
        // here and default together, since no decoder test is about them differing - the planner's
        // own fixture is where that lives.
        private static TextureLoadPlan Plan(bool compress = false, bool highQuality = false,
            int maxSide = 0, bool mipmaps = false, FilterMode filter = FilterMode.Bilinear,
            FilterMode resample = FilterMode.Bilinear,
            TextureWrapMode wrap = TextureWrapMode.Clamp, bool dropAlpha = false)
            => new(compress, highQuality, maxSide, mipmaps, filter, resample, wrap, wrap, dropAlpha);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UntouchedPlan_LoadsTheImageAsItIs()
        {
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 64, 32, Flat),
                TextureLoadPlan.Untouched);

            Assert.IsNotNull(texture);
            Assert.AreEqual(64, texture.width);
            Assert.AreEqual(32, texture.height);
            Assert.AreEqual(1, texture.mipmapCount);
            Assert.IsFalse(texture.isReadable, "the CPU copy is never kept");
            AssertCloseTo(Flat, ReadCenter(texture));

            Object.DestroyImmediate(texture);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Garbage_DecodesToNull()
        {
            Assert.IsNull(TextureDecoder.Decode(null, TextureLoadPlan.Untouched));
            Assert.IsNull(TextureDecoder.Decode(new byte[0], TextureLoadPlan.Untouched));
            Assert.IsNull(TextureDecoder.Decode(new byte[] { 4, 8, 15, 16, 23, 42 }, TextureLoadPlan.Untouched));
        }

        // The point of the size cap, and the case where the colour check earns its keep: the image
        // is resampled through a RenderTexture on the way.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SizeCap_ScalesDownAndKeepsTheAspectRatio()
        {
            var plan = Plan(maxSide: 64);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 512, 256, Flat), plan);

            Assert.IsNotNull(texture);
            Assert.AreEqual(64, texture.width);
            Assert.AreEqual(32, texture.height);
            AssertCloseTo(Flat, ReadCenter(texture));

            Object.DestroyImmediate(texture);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SmallerThanTheCap_IsNeverScaledUp()
        {
            var plan = Plan(maxSide: 4096);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 40, 24, Flat), plan);

            Assert.AreEqual(40, texture.width);
            Assert.AreEqual(24, texture.height);

            Object.DestroyImmediate(texture);
        }

        // The change that puts an ordinary opaque PNG back on the opaque render path -
        // ShapeInstancesGroup.IsFormatOpaque reads exactly this.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OpaquePng_LoadsWithoutAnAlphaChannel()
        {
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGB24, 64, 64, Flat),
                TextureLoadPlan.Untouched);

            Assert.IsFalse(GraphicsFormatUtility.HasAlphaChannel(texture.graphicsFormat),
                $"decoded as {texture.format}");
            AssertCloseTo(Flat, ReadCenter(texture));

            Object.DestroyImmediate(texture);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TransparentPng_KeepsItsAlphaChannel()
        {
            var translucent = new Color32(180, 90, 40, 128);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 64, 64, translucent),
                TextureLoadPlan.Untouched);

            Assert.IsTrue(GraphicsFormatUtility.HasAlphaChannel(texture.graphicsFormat));
            Assert.AreEqual(128, ReadCenter(texture).a, 3);

            Object.DestroyImmediate(texture);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Mipmaps_AreBuiltWhenAskedFor()
        {
            var plan = Plan(mipmaps: true);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 64, 64, Flat), plan);

            Assert.Greater(texture.mipmapCount, 1);
            Object.DestroyImmediate(texture);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Compression_ActuallyCompresses()
        {
            var plan = Plan(compress: true);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 64, 64, Flat), plan);

            Assert.IsTrue(GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat),
                $"stayed at {texture.format}");
            AssertCloseTo(Flat, ReadCenter(texture), 8);

            Object.DestroyImmediate(texture);
        }

        // Compress does nothing at all on a side that is not a multiple of four (see
        // TextureDecodeContractTests), so the decoder rounds first - otherwise the setting would
        // apply to some images and silently not to others.
        [Test]
        [TestCase(70, 70)]
        [TestCase(65, 127)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Compression_RoundsAnOffBlockSizeFirst(int width, int height)
        {
            var plan = Plan(compress: true);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, width, height, Flat), plan);

            Assert.AreEqual(0, texture.width % 4);
            Assert.AreEqual(0, texture.height % 4);
            Assert.IsTrue(GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat),
                $"{texture.width}x{texture.height} stayed at {texture.format}");

            // Rounding may not break the promise the cap makes.
            Assert.LessOrEqual(texture.width, Mathf.Max(width, height) + 4);

            Object.DestroyImmediate(texture);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Compression_NeverRoundsPastTheCap()
        {
            var plan = Plan(compress: true, maxSide: 100);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 512, 512, Flat), plan);

            Assert.LessOrEqual(texture.width, 100);
            Assert.LessOrEqual(texture.height, 100);
            Assert.AreEqual(0, texture.width % 4);

            Object.DestroyImmediate(texture);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Filter_IsWhateverThePlanAsksFor()
        {
            var point = Plan(filter: FilterMode.Point, resample: FilterMode.Point);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 32, 32, Flat), point);

            Assert.AreEqual(FilterMode.Point, texture.filterMode);
            Assert.AreEqual(TextureWrapMode.Clamp, texture.wrapMode);

            Object.DestroyImmediate(texture);
        }

        [Test]
        [TestCase(TextureWrapMode.Clamp)]
        [TestCase(TextureWrapMode.Repeat)]
        [TestCase(TextureWrapMode.Mirror)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Wrap_IsWhateverThePlanAsksFor(TextureWrapMode expected)
        {
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 32, 32, Flat),
                Plan(wrap: expected));

            Assert.AreEqual(expected, texture.wrapMode);

            Object.DestroyImmediate(texture);
        }

        // THE AUTHOR'S CLAIM BEATS A HEADER THAT SAYS ALPHA IS POSSIBLE, and that is the only case
        // TextureAlpha.Opaque exists for: a file that CANNOT be transparent is already stripped by
        // the header path, while a PNG carrying an alpha channel it never uses below 255 is
        // unprovable from 33 bytes and can only be declared.
        //
        // The slip this guards is writing the claim INSIDE the header.IsValid guard, where it would
        // silently do nothing on exactly the containers the reader cannot answer for.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DeclaredOpaque_DropsAnAlphaChannelTheFileReallyHas()
        {
            var transparent = new Color32(255, 0, 0, 128);
            var bytes = EncodePng(TextureFormat.RGBA32, 32, 32, transparent);

            var kept = TextureDecoder.Decode(bytes, Plan());
            var dropped = TextureDecoder.Decode(bytes, Plan(dropAlpha: true));

            Assert.IsTrue(GraphicsFormatUtility.HasAlphaChannel(kept.graphicsFormat));
            Assert.IsFalse(GraphicsFormatUtility.HasAlphaChannel(dropped.graphicsFormat));

            Object.DestroyImmediate(kept);
            Object.DestroyImmediate(dropped);
        }

        // Point filtering also has to survive the resize path - a downscaled pixel-art image that
        // came out smoothed would be the exact defect TextureKind.PixelArt exists to prevent.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PixelArtPlan_StaysPointFilteredThroughAResize()
        {
            var point = Plan(maxSide: 32, filter: FilterMode.Point, resample: FilterMode.Point);
            var texture = TextureDecoder.Decode(EncodePng(TextureFormat.RGBA32, 256, 256, Flat), point);

            Assert.AreEqual(32, texture.width);
            Assert.AreEqual(FilterMode.Point, texture.filterMode);
            AssertCloseTo(Flat, ReadCenter(texture));

            Object.DestroyImmediate(texture);
        }

        // THE DECODER HALF OF THE SAMPLE/RESAMPLE SPLIT. A player who picks Point globally gets a
        // point-sampled texture - and an image that was still reduced by averaging, because Repack
        // reads plan.Resample rather than plan.Filter for the blit. Reading the wrong one turns a
        // 4096 -> 32 reduction into fifteen discarded pixels in sixteen.
        //
        // A checkerboard is what makes the difference measurable at all: averaged, its centre reads
        // as the mean of the two colours; point-sampled, it reads as one of them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void PointFilterWithBilinearResample_StillAveragesWhileDownscaling()
        {
            var bytes = EncodeCheckerboardPng(256, 256);

            var averaged = TextureDecoder.Decode(bytes,
                Plan(maxSide: 4, filter: FilterMode.Point, resample: FilterMode.Bilinear));

            // Halfway between black and white, within what a chain of bilinear halvings and an sRGB
            // round trip can be expected to hold. Point-sampled it would land on 0 or 255.
            var centre = ReadCenter(averaged);
            Assert.Greater(centre.r, 48);
            Assert.Less(centre.r, 208);

            Object.DestroyImmediate(averaged);
        }

        private static byte[] EncodeCheckerboardPng(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels[y * width + x] = (x + y) % 2 == 0
                    ? new Color32(0, 0, 0, 255)
                    : new Color32(255, 255, 255, 255);

            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            var bytes = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return bytes;
        }
    }
}
