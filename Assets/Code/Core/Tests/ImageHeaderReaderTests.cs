using BH.Core.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // The reader's whole job is answering "can this file be transparent" without decoding it, and
    // the answer decides which render path every object carrying the image takes. So the cases that
    // matter are the ones where the ANSWER IS NO while the decoded texture still has an alpha
    // channel - an ordinary opaque PNG. Real encoder output is used wherever possible rather than
    // hand-built bytes: Unity's own encoder is what the reader meets in practice.
    public class ImageHeaderReaderTests
    {
        private static byte[] EncodePng(TextureFormat format, int width, int height)
        {
            var texture = new Texture2D(width, height, format, false);
            var pixels = new Color32[width * height];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(20, 140, 220, 255);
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
                pixels[i] = new Color32(200, 40, 90, 255);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);

            var bytes = texture.EncodeToJPG(90);
            Object.DestroyImmediate(texture);
            return bytes;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Png_WithAlphaChannel_ReadsSizeAndAlpha()
        {
            var header = ImageHeaderReader.Read(EncodePng(TextureFormat.RGBA32, 12, 7));

            Assert.IsTrue(header.IsValid);
            Assert.AreEqual(ImageFileFormat.Png, header.Format);
            Assert.AreEqual(12, header.Width);
            Assert.AreEqual(7, header.Height);
            Assert.IsTrue(header.HasAlpha);
        }

        // The case the whole reader exists for.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Png_WithoutAlphaChannel_ReadsNoAlpha()
        {
            var header = ImageHeaderReader.Read(EncodePng(TextureFormat.RGB24, 16, 16));

            Assert.IsTrue(header.IsValid);
            Assert.AreEqual(ImageFileFormat.Png, header.Format);
            Assert.AreEqual(16, header.Width);
            Assert.AreEqual(16, header.Height);
            Assert.IsFalse(header.HasAlpha);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Jpeg_ReadsSizeAndNeverAlpha()
        {
            var header = ImageHeaderReader.Read(EncodeJpg(24, 9));

            Assert.IsTrue(header.IsValid);
            Assert.AreEqual(ImageFileFormat.Jpeg, header.Format);
            Assert.AreEqual(24, header.Width);
            Assert.AreEqual(9, header.Height);
            Assert.IsFalse(header.HasAlpha);
        }

        // A palette PNG carries its transparency in a tRNS chunk instead of in the colour type, so
        // the colour type alone would report a transparent image as opaque - and the whole point of
        // the reader is that "opaque" is trusted downstream.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Png_WithTransparencyChunk_ReadsAlpha()
        {
            var bytes = BuildPngHeader(4, 4, colorType: 3, extraChunk: "tRNS");
            var header = ImageHeaderReader.Read(bytes);

            Assert.IsTrue(header.IsValid);
            Assert.IsTrue(header.HasAlpha);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Png_PaletteWithoutTransparencyChunk_ReadsNoAlpha()
        {
            var bytes = BuildPngHeader(4, 4, colorType: 3, extraChunk: "IDAT");
            var header = ImageHeaderReader.Read(bytes);

            Assert.IsTrue(header.IsValid);
            Assert.IsFalse(header.HasAlpha);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Garbage_ReadsBackInvalid()
        {
            Assert.IsFalse(ImageHeaderReader.Read(null).IsValid);
            Assert.IsFalse(ImageHeaderReader.Read(new byte[0]).IsValid);
            Assert.IsFalse(ImageHeaderReader.Read(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }).IsValid);
        }

        // A truncated file is what a half-written download looks like, and the reader walks chunk
        // lengths taken from the file itself - so this is the case that decides whether a corrupt
        // image is a wrong answer or an exception on the load path.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TruncatedFile_ReadsBackWithoutThrowing()
        {
            var full = EncodePng(TextureFormat.RGBA32, 32, 32);
            for (var length = 0; length < full.Length; length += 7)
            {
                var cut = new byte[length];
                System.Array.Copy(full, cut, length);
                Assert.DoesNotThrow(() => ImageHeaderReader.Read(cut));
            }
        }

        private static byte[] BuildPngHeader(int width, int height, byte colorType, string extraChunk)
        {
            var bytes = new byte[45];
            var signature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            signature.CopyTo(bytes, 0);

            WriteBigEndian32(bytes, 8, 13);
            WriteAscii(bytes, 12, "IHDR");
            WriteBigEndian32(bytes, 16, width);
            WriteBigEndian32(bytes, 20, height);
            bytes[24] = 8;
            bytes[25] = colorType;

            WriteBigEndian32(bytes, 33, 0);
            WriteAscii(bytes, 37, extraChunk);
            return bytes;
        }
        private static void WriteBigEndian32(byte[] bytes, int offset, int value)
        {
            bytes[offset] = (byte)(value >> 24);
            bytes[offset + 1] = (byte)(value >> 16);
            bytes[offset + 2] = (byte)(value >> 8);
            bytes[offset + 3] = (byte)value;
        }
        private static void WriteAscii(byte[] bytes, int offset, string text)
        {
            for (var i = 0; i < text.Length; i++)
                bytes[offset + i] = (byte)text[i];
        }
    }
}
