using System;
using System.IO;
using System.Text;
using BH.Core.Utils;
using BH.SDK.Models;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // What is under test is a NAME, not a decode: the file plays either way, and the whole point of
    // placing it by its own bytes is that everything which opens the level folder afterwards - the
    // Afterbeat export above all, which copies `logo.jpg` and nothing else - reads that name as a
    // fact about the file. Real encoder output, like ImageHeaderReaderTests beside it.
    public class LevelLogoFileTests
    {
        private DirectoryInfo _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "BH_LevelLogoFileTests_" + Guid.NewGuid()));
            _tempDirectory.Create();
        }
        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory.Exists)
                _tempDirectory.Delete(recursive: true);
        }

        private static byte[] EncodePng()
        {
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            texture.Apply(false, false);

            var bytes = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            return bytes;
        }

        private static byte[] EncodeJpg()
        {
            var texture = new Texture2D(8, 8, TextureFormat.RGB24, false);
            texture.Apply(false, false);

            var bytes = texture.EncodeToJPG(90);
            UnityEngine.Object.DestroyImmediate(texture);
            return bytes;
        }

        private string Stage(byte[] bytes)
        {
            var path = Path.Combine(_tempDirectory.FullName, LevelLogoFile.StagingFileName);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        private bool Exists(string fileName) => File.Exists(Path.Combine(_tempDirectory.FullName, fileName));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Place_Png_LandsUnderThePngName()
        {
            var name = LevelLogoFile.Place(_tempDirectory, Stage(EncodePng()));

            Assert.AreEqual(FileNames.LogoFileNamePng, name);
            Assert.IsTrue(Exists(FileNames.LogoFileNamePng));
            Assert.IsFalse(Exists(LevelLogoFile.StagingFileName));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Place_Jpeg_LandsUnderTheJpgName()
        {
            var name = LevelLogoFile.Place(_tempDirectory, Stage(EncodeJpg()));

            Assert.AreEqual(FileNames.LogoFileNameJpg, name);
            Assert.IsTrue(Exists(FileNames.LogoFileNameJpg));
            Assert.IsFalse(Exists(LevelLogoFile.StagingFileName));
        }

        // The defect this whole split exists for: a picked location carries whatever extension it
        // likes, and a JPEG named .png used to be written through as one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Place_ReadsTheBytes_NotTheSourceName()
        {
            var staged = Path.Combine(_tempDirectory.FullName, "a-photograph.png");
            File.WriteAllBytes(staged, EncodeJpg());

            Assert.AreEqual(FileNames.LogoFileNameJpg, LevelLogoFile.Place(_tempDirectory, staged));
        }

        // A level has exactly one cover - which the old single fixed name gave for free.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Place_RemovesTheCoverUnderTheOtherName()
        {
            File.WriteAllBytes(Path.Combine(_tempDirectory.FullName, FileNames.LogoFileNamePng), EncodePng());

            Assert.AreEqual(FileNames.LogoFileNameJpg, LevelLogoFile.Place(_tempDirectory, Stage(EncodeJpg())));
            Assert.IsFalse(Exists(FileNames.LogoFileNamePng));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Place_ReplacesACoverOfTheSameFormat()
        {
            File.WriteAllBytes(Path.Combine(_tempDirectory.FullName, FileNames.LogoFileNamePng),
                Encoding.UTF8.GetBytes("the cover that was there"));

            Assert.AreEqual(FileNames.LogoFileNamePng, LevelLogoFile.Place(_tempDirectory, Stage(EncodePng())));
            Assert.AreEqual(ImageFileFormat.Png,
                ImageHeaderReader.ReadFormat(File.ReadAllBytes(
                    Path.Combine(_tempDirectory.FullName, FileNames.LogoFileNamePng))));
        }

        // Nothing else reads these bytes: ImageConversion.LoadImage opens a PNG and a JPEG and
        // nothing else, so a refusal here is the whole of the refusal.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Place_RefusesAnythingElse_AndLeavesNoStagedFile()
        {
            var staged = Stage(Encoding.UTF8.GetBytes("GIF89a and then some"));

            Assert.IsNull(LevelLogoFile.Place(_tempDirectory, staged));
            Assert.IsFalse(File.Exists(staged));
            Assert.IsFalse(Exists(FileNames.LogoFileNamePng));
            Assert.IsFalse(Exists(FileNames.LogoFileNameJpg));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NameFor_AnswersOneOfTheTwoReservedNames()
        {
            Assert.AreEqual(FileNames.LogoFileNamePng, LevelLogoFile.NameFor(ImageFileFormat.Png));
            Assert.AreEqual(FileNames.LogoFileNameJpg, LevelLogoFile.NameFor(ImageFileFormat.Jpeg));
            Assert.IsNull(LevelLogoFile.NameFor(ImageFileFormat.Unknown));
        }

        // ReadFormat is the weaker question Place asks: a JPEG whose frame header never arrives is
        // still a JPEG as far as its name goes, where Read answers with an invalid header.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ReadFormat_AnswersJpeg_ForBytesTooShortForAFrameHeader()
        {
            var truncated = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 };

            Assert.AreEqual(ImageFileFormat.Jpeg, ImageHeaderReader.ReadFormat(truncated));
            Assert.IsFalse(ImageHeaderReader.Read(truncated).IsValid);
        }
    }
}
