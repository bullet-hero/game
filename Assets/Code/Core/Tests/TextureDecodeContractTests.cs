using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Experimental.Rendering;

namespace BH.Core.Tests
{
    // Every level image is decoded at runtime by ImageConversion.LoadImage, and three things about
    // what it produces are load-bearing for how FileResourceLoader loads one: the FORMAT it picks
    // (which decides whether a shape can take the opaque path at all), whether it keeps the
    // mip-chain the texture was constructed with, and what Texture2D.Compress does to the result.
    // None of the three is stated completely by the documentation, and all three are what the load
    // plan is written against - so they are pinned here rather than assumed. A Unity upgrade that
    // changes one fails these instead of quietly changing how every level looks.
    public class TextureDecodeContractTests
    {
        private static byte[] EncodePng(TextureFormat format, int width, int height)
        {
            var texture = new Texture2D(width, height, format, false);
            var pixels = new Color32[width * height];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32((byte)(i * 7), (byte)(i * 13), (byte)(i * 29), 255);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            var bytes = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return bytes;
        }

        private static byte[] EncodeJpg(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var pixels = new Color32[width * height];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32((byte)(i * 3), (byte)(i * 5), (byte)(i * 11), 255);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            var bytes = texture.EncodeToJPG(90);
            Object.DestroyImmediate(texture);
            return bytes;
        }

        private static Texture2D Decode(byte[] bytes, TextureFormat format, bool mipChain,
            bool markNonReadable = false)
        {
            var texture = new Texture2D(2, 2, format, mipChain);
            Assert.IsTrue(texture.LoadImage(bytes, markNonReadable), "LoadImage rejected the bytes");
            return texture;
        }

        // The documented behaviour: the constructor's format is IGNORED, and the container decides.
        // Which is why asking for RGBA32 and getting an alpha channel on every PNG is not something
        // the loader can opt out of by asking for something else.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LoadImage_Png_AlwaysDecodesWithAnAlphaChannel()
        {
            var withAlpha = Decode(EncodePng(TextureFormat.RGBA32, 8, 8), TextureFormat.RGBA32, false);
            var withoutAlpha = Decode(EncodePng(TextureFormat.RGB24, 8, 8), TextureFormat.RGBA32, false);

            Assert.IsTrue(GraphicsFormatUtility.HasAlphaChannel(withAlpha.graphicsFormat));
            Assert.IsTrue(GraphicsFormatUtility.HasAlphaChannel(withoutAlpha.graphicsFormat),
                "An opaque PNG decoding without an alpha channel would make the repack step unnecessary");

            Object.DestroyImmediate(withAlpha);
            Object.DestroyImmediate(withoutAlpha);
        }

        // A JPEG decodes into RGB24, so it is already on the opaque path with no work at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LoadImage_Jpeg_DecodesWithoutAnAlphaChannel()
        {
            var texture = Decode(EncodeJpg(8, 8), TextureFormat.RGBA32, false);

            Assert.IsFalse(GraphicsFormatUtility.HasAlphaChannel(texture.graphicsFormat));
            Object.DestroyImmediate(texture);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LoadImage_KeepsTheRequestedMipChain()
        {
            var mipped = Decode(EncodePng(TextureFormat.RGBA32, 32, 32), TextureFormat.RGBA32, true);
            var flat = Decode(EncodePng(TextureFormat.RGBA32, 32, 32), TextureFormat.RGBA32, false);

            Assert.Greater(mipped.mipmapCount, 1, "mipChain: true did not survive LoadImage");
            Assert.AreEqual(1, flat.mipmapCount);

            Object.DestroyImmediate(mipped);
            Object.DestroyImmediate(flat);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LoadImage_MarkNonReadable_DropsTheCpuCopy()
        {
            var texture = Decode(EncodePng(TextureFormat.RGBA32, 8, 8), TextureFormat.RGBA32, false,
                markNonReadable: true);

            Assert.IsFalse(texture.isReadable);
            Object.DestroyImmediate(texture);
        }

        // Compress picks BC1 or BC3 from whether the SOURCE had alpha, which is the second half of
        // why an opaque PNG is repacked before being compressed: compressed with its decoded alpha
        // channel it costs twice the memory and still cannot take the opaque path.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Compress_PicksItsFormatFromTheAlphaChannel()
        {
            var opaque = new Texture2D(64, 64, TextureFormat.RGB24, false);
            opaque.Apply(false, false);
            opaque.Compress(false);

            var transparent = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            transparent.Apply(false, false);
            transparent.Compress(false);

            Assert.IsFalse(GraphicsFormatUtility.HasAlphaChannel(opaque.graphicsFormat),
                $"opaque compressed to {opaque.format}");
            Assert.IsTrue(GraphicsFormatUtility.IsCompressedFormat(opaque.graphicsFormat),
                $"opaque compressed to {opaque.format}");
            Assert.IsTrue(GraphicsFormatUtility.IsCompressedFormat(transparent.graphicsFormat),
                $"transparent compressed to {transparent.format}");

            Object.DestroyImmediate(opaque);
            Object.DestroyImmediate(transparent);
        }

        // Measured, and the reason TextureDecoder rounds a size before compressing: a side that is
        // not a multiple of four makes Compress do NOTHING AT ALL - no exception, no warning, the
        // texture stays exactly as it was. Left alone, "compression: on" would apply to some of a
        // level's images and not others, with nothing on screen saying which.
        [Test]
        [TestCase(62, 62)]
        [TestCase(63, 65)]
        [TestCase(7, 7)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Compress_OffBlockSize_SilentlyDoesNothing(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.Apply(false, false);

            // It is not entirely silent: it logs an ERROR, which is worse than silent on the load
            // path - a level of ordinary images would fill the console with them.
            LogAssert.Expect(LogType.Error, new Regex("not multiples of 4"));

            Assert.DoesNotThrow(() => texture.Compress(false));
            Assert.IsFalse(GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat),
                $"{width}x{height} compressed after all - TextureDecoder.AlignForCompression is now unnecessary");

            Object.DestroyImmediate(texture);
        }
    }
}