using System;
using System.IO;
using NUnit.Framework;

namespace BH.UNINS.Tests
{
    public class UninstallerTests
    {
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "BH_UninsTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Manifest_RoundTrips()
        {
            var manifest = new UninstallManifest("Bullet Hero", new[] { "Bullet Hero.exe", "Bullet Hero_Data" },
                new[] { "unins000.exe" });

            var back = UninstallManifest.Parse(manifest.ToJson());

            Assert.AreEqual("Bullet Hero", back.Product);
            CollectionAssert.AreEqual(manifest.Entries, back.Entries);
            CollectionAssert.AreEqual(manifest.Uninstaller, back.Uninstaller);
        }

        [TestCase("..")]
        [TestCase("../Documents")]
        [TestCase("Data\\..\\..")]
        [TestCase("C:")]
        [TestCase("/home")]
        [TestCase("")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Manifest_RefusesANameReachingOutsideTheFolder(string name)
        {
            var json = "{\"product\":\"Bullet Hero\",\"entries\":[" + System.Text.Json.JsonSerializer.Serialize(name) +
                       "],\"uninstaller\":[]}";

            Assert.Throws<FormatException>(() => UninstallManifest.Parse(json));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Manifest_RefusesWhatIsNotOne()
        {
            Assert.Throws<FormatException>(() => UninstallManifest.Parse("not json"));
            Assert.Throws<FormatException>(() => UninstallManifest.Parse("{\"entries\":[],\"uninstaller\":[]}"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void RemoveEntries_RemovesWhatIsListed_AndKeepsEverythingElse()
        {
            File.WriteAllText(Path.Combine(_folder, "Bullet Hero.exe"), "x");
            var data = Directory.CreateDirectory(Path.Combine(_folder, "Bullet Hero_Data", "Managed"));
            var readOnly = Path.Combine(data.FullName, "locked.bin");
            File.WriteAllText(readOnly, "x");
            File.SetAttributes(readOnly, FileAttributes.ReadOnly);
            File.WriteAllText(Path.Combine(_folder, "my notes.txt"), "the player's own");

            var manifest = new UninstallManifest("Bullet Hero",
                new[] { "Bullet Hero.exe", "Bullet Hero_Data", "UnityPlayer.dll" }, new[] { "unins000.exe" });
            var log = new StringWriter();

            var failed = Uninstaller.RemoveEntries(_folder, manifest, log);

            Assert.IsEmpty(failed, log.ToString());
            Assert.IsFalse(File.Exists(Path.Combine(_folder, "Bullet Hero.exe")));
            Assert.IsFalse(Directory.Exists(Path.Combine(_folder, "Bullet Hero_Data")));
            Assert.IsTrue(File.Exists(Path.Combine(_folder, "my notes.txt")), "an unlisted file stays");
            StringAssert.Contains("UnityPlayer.dll - already gone", log.ToString());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveIfEmpty_LeavesAFolderThatStillHoldsSomething()
        {
            File.WriteAllText(Path.Combine(_folder, "my notes.txt"), "x");
            Assert.IsFalse(Uninstaller.RemoveIfEmpty(_folder));
            Assert.IsTrue(Directory.Exists(_folder));

            File.Delete(Path.Combine(_folder, "my notes.txt"));
            Assert.IsTrue(Uninstaller.RemoveIfEmpty(_folder));
            Assert.IsFalse(Directory.Exists(_folder));
        }
    }
}
