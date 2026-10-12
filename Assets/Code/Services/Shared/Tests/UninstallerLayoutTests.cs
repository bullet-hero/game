using System.IO;
using System.Linq;
using BH.Services.Editor.Build;
using BH.Services.Shared.Build;
using NUnit.Framework;
using UnityEditor;

namespace BH.Services.Shared.Tests
{
    /// <summary> Which builds carry the uninstaller, and what its manifest lets it remove. </summary>
    public class UninstallerLayoutTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyAnIndependentPcBuild_CarriesIt()
        {
            Assert.IsTrue(UninstallerLayout.Applies(BuildTarget.StandaloneWindows64, GameDistributionChannel.Independent));
            Assert.IsTrue(UninstallerLayout.Applies(BuildTarget.StandaloneLinux64, GameDistributionChannel.Independent));
            Assert.IsTrue(UninstallerLayout.Applies(BuildTarget.StandaloneOSX, GameDistributionChannel.Independent));

            Assert.IsFalse(UninstallerLayout.Applies(BuildTarget.StandaloneWindows64, GameDistributionChannel.Steam),
                "a store removes its own builds");
            Assert.IsFalse(UninstallerLayout.Applies(BuildTarget.StandaloneWindows64, GameDistributionChannel.VkPlay));
            Assert.IsFalse(UninstallerLayout.Applies(BuildTarget.Android, GameDistributionChannel.Independent));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheManifest_ListsThePlayer_AndIl2CppBackup_ButNotTheUninstallerOrBurstDebug()
        {
            var output = Path.Combine(Path.GetTempPath(), "Build", "Bullet Hero.exe");
            var entries = UninstallerLayout.Entries(BuildTarget.StandaloneWindows64, output, new[]
            {
                "Bullet Hero.exe", "Bullet Hero_Data", "BH.MCP.exe", "unins000.exe", "unins000.json",
                "Bullet Hero_BurstDebugInformation_DoNotShip", "Bullet Hero_BackUpThisFolder_ButDontShipItWithYourGame",
            });

            CollectionAssert.AreEqual(new[]
            {
                "BH.MCP.exe", "Bullet Hero.exe", "Bullet Hero_BackUpThisFolder_ButDontShipItWithYourGame",
                "Bullet Hero_Data",
            }, entries);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnMacOs_ItSitsBesideTheBundle_AndListsOnlyTheBundle()
        {
            var output = Path.Combine(Path.GetTempPath(), "Build", "Bullet Hero");

            var folder = UninstallerLayout.Folder(BuildTarget.StandaloneOSX, output);
            var entries = UninstallerLayout.Entries(BuildTarget.StandaloneOSX, output, new[] { "Other Game.app" });

            Assert.AreEqual(Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Build")), folder);
            CollectionAssert.AreEqual(new[] { "Bullet Hero.app" }, entries);
            CollectionAssert.AreEqual(new[] { "unins000" },
                UninstallerLayout.Binaries(BuildTarget.StandaloneOSX).Select(b => b.FileName));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheManifest_EscapesItsNames()
        {
            var json = UninstallerLayout.ManifestJson("Bullet \"Hero\"", new[] { "a\\b" },
                UninstallerLayout.Binaries(BuildTarget.StandaloneWindows64));

            StringAssert.Contains("\"product\": \"Bullet \\\"Hero\\\"\"", json);
            StringAssert.Contains("\"entries\": [\"a\\\\b\"]", json);
            StringAssert.Contains("\"uninstaller\": [\"unins000.exe\"]", json);
        }
    }
}
