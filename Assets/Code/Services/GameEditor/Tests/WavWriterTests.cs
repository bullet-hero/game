using System;
using System.IO;
using System.Text;
using BH.Services.GameEditor.VideoExport.Audio;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary> WavWriter: a written file's header parses back, and its sizes match what was written. </summary>
    public class WavWriterTests
    {
        private string _path;

        [SetUp]
        public void SetUp() =>
            _path = Path.Combine(Path.GetTempPath(), "bh-wav-" + Guid.NewGuid().ToString("N") + ".wav");

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_path)) File.Delete(_path);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void WrittenFile_ParsesBackAsFloatStereo48k()
        {
            var samples = new float[48_000 * 2];
            for (var i = 0; i < samples.Length; i++) samples[i] = (float)Math.Sin(i * 0.01);

            using (var writer = new WavWriter())
            {
                writer.Open(_path, 48_000, 2);
                writer.Write(samples, 0, 1000);
                writer.Write(samples, 1000, samples.Length - 1000);
                Assert.AreEqual(48_000, writer.SampleFrames);
            }

            using var reader = new BinaryReader(File.OpenRead(_path), Encoding.ASCII);
            Assert.AreEqual("RIFF", new string(reader.ReadChars(4)));
            var riffSize = reader.ReadInt32();
            Assert.AreEqual("WAVE", new string(reader.ReadChars(4)));

            Assert.AreEqual("fmt ", new string(reader.ReadChars(4)));
            Assert.AreEqual(18, reader.ReadInt32());
            Assert.AreEqual(3, reader.ReadInt16(), "format tag IEEE_FLOAT");
            Assert.AreEqual(2, reader.ReadInt16());
            Assert.AreEqual(48_000, reader.ReadInt32());
            Assert.AreEqual(48_000 * 8, reader.ReadInt32());
            Assert.AreEqual(8, reader.ReadInt16());
            Assert.AreEqual(32, reader.ReadInt16());
            Assert.AreEqual(0, reader.ReadInt16());

            Assert.AreEqual("fact", new string(reader.ReadChars(4)));
            Assert.AreEqual(4, reader.ReadInt32());
            Assert.AreEqual(48_000, reader.ReadInt32());

            Assert.AreEqual("data", new string(reader.ReadChars(4)));
            var dataSize = reader.ReadInt32();
            Assert.AreEqual(samples.Length * 4, dataSize);
            Assert.AreEqual(reader.BaseStream.Length - 8, riffSize);
            Assert.AreEqual(reader.BaseStream.Length - reader.BaseStream.Position, dataSize);

            reader.BaseStream.Position += 1234 * 4;
            Assert.AreEqual(samples[1234], reader.ReadSingle());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Write_PartialFrame_Throws()
        {
            using var writer = new WavWriter();
            writer.Open(_path, 48_000, 2);

            Assert.Throws<ArgumentException>(() => writer.Write(new float[3], 0, 3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Truncate_DropsTheTailAndTheHeaderAgrees()
        {
            using (var writer = new WavWriter())
            {
                writer.Open(_path, 1000, 2);
                writer.Write(new float[2000], 0, 2000);
                writer.Truncate(600);
                Assert.AreEqual(600, writer.SampleFrames);
                writer.Write(new float[] { 1f, 1f }, 0, 2);
            }

            var bytes = File.ReadAllBytes(_path);
            Assert.AreEqual(58 + 601 * 2 * 4, bytes.Length);
            Assert.AreEqual(601 * 2 * 4, BitConverter.ToInt32(bytes, 54));
            Assert.AreEqual(601, BitConverter.ToInt32(bytes, 46));
            Assert.AreEqual(1f, BitConverter.ToSingle(bytes, bytes.Length - 4));
        }
    }
}