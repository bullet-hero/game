using System.IO;
using BH.SDK.Models.Profile;
using BH.Services.Shared.Cloud;
using NUnit.Framework;

namespace BH.Services.Shared.Tests.Cloud
{
    public class CloudPathsTests
    {
        [TestCase("settings.json", "settings.json")]
        [TestCase("stats/statistics.json", "stats/statistics.json")]
        [TestCase("stats\\0f8fad5b-d9cb-469f-a165-70867728950e.json",
            "stats/0f8fad5b-d9cb-469f-a165-70867728950e.json")]
        [TestCase("levels\\my-level\\metadata.json", "levels/my-level/metadata.json")]
        [TestCase("resources/collections/c1/collection.json", "resources/collections/c1/collection.json")]
        [TestCase("skins\\a.json", "skins/a.json")]
        [TestCase("skins/selection.json", "skins/selection.json")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToCloudName_MapsEveryCategoryThatSyncsIn(string relative, string expected)
        {
            Assert.AreEqual(expected, CloudPaths.ToCloudName(relative));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ASkinFile_IsInTheSkinsCategory()
        {
            Assert.AreEqual(ProfileCategory.Skins, CloudPaths.CategoryOf("skins/a.json"));
            Assert.IsTrue(CloudPaths.IsSynced("skins/a.json"));
        }

        [TestCase("backups/0f8fad5b/level.json")]
        [TestCase("reports/crash.txt")]
        [TestCase("recordings/a/b.mp4")]
        [TestCase("local.json")]
        [TestCase("mcp/state.json")]
        [TestCase("tools/ffmpeg.exe")]
        [TestCase("profile-backups/2026.zip")]
        [TestCase("stats/statistics.json.1a2b3c4d.tmp")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToCloudName_MapsEverythingElseOut(string relative)
        {
            Assert.IsNull(CloudPaths.ToCloudName(relative));
        }

        [TestCase("../settings.json")]
        [TestCase("stats/../settings.json")]
        [TestCase("/settings.json")]
        [TestCase("C:/stats/statistics.json")]
        [TestCase("stats//statistics.json")]
        [TestCase("./settings.json")]
        [TestCase("")]
        [TestCase(null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UnsafePaths_AreRefusedBothWays(string path)
        {
            Assert.IsNull(CloudPaths.ToCloudName(path));
            Assert.IsNull(CloudPaths.ToRelativePath(path));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AName_RoundTrips()
        {
            var relative = Path.Combine("stats", "0f8fad5b-d9cb-469f-a165-70867728950e.json");
            var name = CloudPaths.ToCloudName(relative);

            Assert.AreEqual(relative, CloudPaths.ToRelativePath(name));
            Assert.AreEqual(name, CloudPaths.ToCloudName(CloudPaths.ToRelativePath(name)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ANameLongerThanSteamLists_DoesNotSync()
        {
            var fits = "levels/" + new string('x', CloudPaths.MaxNameLength - "levels//a".Length) + "/a";
            Assert.AreEqual(CloudPaths.MaxNameLength, fits.Length);
            Assert.IsNotNull(CloudPaths.ToCloudName(fits));
            Assert.IsNull(CloudPaths.ToCloudName(fits + "b"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALevelFile_NamesItsFolder()
        {
            Assert.AreEqual("my-level", CloudPaths.LevelFolderOf("levels/my-level/audio/song.ogg"));
            Assert.AreEqual("levels/my-level/", CloudPaths.LevelPrefix("my-level"));
            Assert.IsNull(CloudPaths.LevelFolderOf("levels/loose.json"));
            Assert.IsNull(CloudPaths.LevelFolderOf("stats/statistics.json"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Names_CompareIgnoringCase()
        {
            Assert.IsNotNull(CloudPaths.ToCloudName("STATS/Statistics.JSON"));
            Assert.IsTrue(CloudPaths.Comparer.Equals("stats/statistics.json", "STATS/Statistics.JSON"));
            Assert.IsTrue(CloudPaths.IsGlobalStatistics("Stats/Statistics.json"));
            Assert.IsFalse(CloudPaths.IsGlobalStatistics("stats/0f8fad5b-d9cb-469f-a165-70867728950e.json"));
        }
    }
}