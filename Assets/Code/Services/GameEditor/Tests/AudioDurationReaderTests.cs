using System;
using System.IO;
using BH.Services.GameEditor.Services;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary> AudioDurationReader's .mp3 path, over synthetic frames written to a temp file: the frame
    /// walk (CBR and VBR alike), the Xing header, MPEG 2, a leading ID3v2 tag. </summary>
    public class AudioDurationReaderTests
    {
        // MPEG 1 layer III, 44.1 kHz, stereo: 128 kbps is 417 bytes a frame, 320 kbps is 1044.
        private static readonly byte[] Mpeg1At128 = { 0xFF, 0xFB, 0x90, 0x00 };
        private static readonly byte[] Mpeg1At320 = { 0xFF, 0xFB, 0xE0, 0x00 };
        private const int Mpeg1At128Length = 417;
        private const int Mpeg1At320Length = 1044;

        // MPEG 2 layer III, 22.05 kHz, 64 kbps: 576 samples and 208 bytes a frame.
        private static readonly byte[] Mpeg2At64 = { 0xFF, 0xF3, 0x80, 0x00 };
        private const int Mpeg2At64Length = 208;

        private const double Tolerance = 1e-3;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ConstantBitrate_AfterAnId3Tag_CountsEveryFrame()
        {
            using var file = new MemoryStream();
            WriteId3Tag(file, 300);
            for (var i = 0; i < 100; i++) WriteFrame(file, Mpeg1At128, Mpeg1At128Length);

            Assert.AreEqual(100 * 1152 / 44100.0, Read(file), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void VariableBitrate_WithoutAHeader_IsNotEstimatedFromTheFirstFrame()
        {
            using var file = new MemoryStream();
            for (var i = 0; i < 100; i++)
            {
                if (i % 2 == 0) WriteFrame(file, Mpeg1At128, Mpeg1At128Length);
                else WriteFrame(file, Mpeg1At320, Mpeg1At320Length);
            }

            Assert.AreEqual(100 * 1152 / 44100.0, Read(file), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void XingHeader_FrameCountIsTheAnswer()
        {
            using var file = new MemoryStream();
            var first = new byte[Mpeg1At128Length];
            Array.Copy(Mpeg1At128, first, 4);
            WriteAscii(first, 36, "Xing");
            WriteBigEndian(first, 40, 1);
            WriteBigEndian(first, 44, 5000);
            file.Write(first, 0, first.Length);
            for (var i = 0; i < 3; i++) WriteFrame(file, Mpeg1At128, Mpeg1At128Length);

            Assert.AreEqual(5000 * 1152 / 44100.0, Read(file), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Mpeg2_UsesItsOwnSampleRateAndFrameSize()
        {
            using var file = new MemoryStream();
            for (var i = 0; i < 100; i++) WriteFrame(file, Mpeg2At64, Mpeg2At64Length);

            Assert.AreEqual(100 * 576 / 22050.0, Read(file), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void NotAnMp3_AnswersUnknown()
        {
            using var file = new MemoryStream();
            var junk = new byte[4096];
            new Random(7).NextBytes(junk);
            for (var i = 0; i < junk.Length; i++)
                if (junk[i] == 0xFF) junk[i] = 0;
            file.Write(junk, 0, junk.Length);

            Assert.AreEqual(0.0, Read(file));
        }

        private static double Read(MemoryStream content)
        {
            var path = Path.Combine(Path.GetTempPath(), $"bh-duration-{Guid.NewGuid():N}.mp3");
            try
            {
                File.WriteAllBytes(path, content.ToArray());
                return AudioDurationReader.TryReadSeconds(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static void WriteFrame(Stream stream, byte[] header, int length)
        {
            var frame = new byte[length];
            Array.Copy(header, frame, header.Length);
            stream.Write(frame, 0, frame.Length);
        }

        private static void WriteId3Tag(Stream stream, int size)
        {
            var tag = new byte[10 + size];
            WriteAscii(tag, 0, "ID3");
            tag[3] = 4;
            tag[6] = (byte)((size >> 21) & 0x7F);
            tag[7] = (byte)((size >> 14) & 0x7F);
            tag[8] = (byte)((size >> 7) & 0x7F);
            tag[9] = (byte)(size & 0x7F);
            stream.Write(tag, 0, tag.Length);
        }

        private static void WriteAscii(byte[] buffer, int offset, string text)
        {
            for (var i = 0; i < text.Length; i++) buffer[offset + i] = (byte)text[i];
        }

        private static void WriteBigEndian(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }
    }
}
