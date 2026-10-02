using System.IO;
using BH.Services.Shared.Storage;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // local.json is machine-local and versionless by design: whatever cannot be read falls back to
    // the caller's defaults and is overwritten by the next write, and nothing here may throw at the
    // caller - a lost ffmpeg path costs one click, a crash costs the feature.

    /// <summary> LocalSettingsService: named sections round-trip, and a broken file degrades to
    /// defaults. </summary>
    public class LocalSettingsServiceTests
    {
        private sealed class Section
        {
            public string Path;
            public int Number;
        }

        private string _folder;
        private string _file;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "bh-local-settings-tests", Path.GetRandomFileName());
            Directory.CreateDirectory(_folder);
            _file = Path.Combine(_folder, LocalSettingsService.FileName);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Set_ThenANewInstance_ReadsTheSectionBack()
        {
            Assert.IsTrue(new LocalSettingsService(_file).Set("ffmpeg",
                new Section { Path = @"C:\ff\ffmpeg.exe", Number = 7 }));
            new LocalSettingsService(_file).Set("other", 5);

            var read = new LocalSettingsService(_file).Get<Section>("ffmpeg", null);

            Assert.AreEqual(@"C:\ff\ffmpeg.exe", read.Path);
            Assert.AreEqual(7, read.Number);
            Assert.AreEqual(5, new LocalSettingsService(_file).Get("other", 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Get_SectionMissingAKey_TakesThatKeyFromTheFallback()
        {
            File.WriteAllText(_file, "{\"ffmpeg\":{\"Path\":\"C:\\\\ff.exe\"}}");

            var read = new LocalSettingsService(_file).Get("ffmpeg", new Section { Path = "x", Number = 7 });

            Assert.AreEqual(@"C:\ff.exe", read.Path, "what the file has wins");
            Assert.AreEqual(7, read.Number, "what it does not have is the fallback's, not the type's default");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Get_MissingFileOrSection_IsTheFallback()
        {
            var store = new LocalSettingsService(_file);

            Assert.AreEqual(42, store.Get("absent", 42));
            Assert.IsFalse(File.Exists(_file), "reading must not create the file");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Get_CorruptFile_IsTheFallbackAndTheNextWriteRepairsIt()
        {
            File.WriteAllText(_file, "{ not json");
            var store = new LocalSettingsService(_file);

            Assert.AreEqual(1, store.Get("a", 1));
            Assert.IsTrue(store.Set("a", 2));
            Assert.AreEqual(2, new LocalSettingsService(_file).Get("a", 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Get_SectionOfTheWrongShape_IsTheFallback()
        {
            var store = new LocalSettingsService(_file);
            store.Set("ffmpeg", "just a string");

            Assert.IsNull(new LocalSettingsService(_file).Get<Section>("ffmpeg", null));
        }
    }
}