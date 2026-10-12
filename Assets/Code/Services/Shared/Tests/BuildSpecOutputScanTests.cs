using System;
using System.IO;
using System.Linq;
using BH.Services.Editor.Build;
using NUnit.Framework;
using UnityEditor;

namespace BH.Services.Shared.Tests
{
    /// <summary> Reading which spec a written player carries out of its data files. </summary>
    public class BuildSpecOutputScanTests
    {
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "BuildSpecOutputScanTests_" + Guid.NewGuid().ToString("N"));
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
        public void TheKey_IsTheLittleEndianLength_ThenTheBytes()
        {
            CollectionAssert.AreEqual(new byte[] { 2, 0, 0, 0, (byte)'a', (byte)'b' }, BuildSpecOutputScan.Key("ab"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ANameIsFoundWhole_NeverAsThePrefixOfAnother()
        {
            var bytes = new byte[] { 7, 7 }.Concat(BuildSpecOutputScan.Key("Spec_WIN_FREE")).Concat(new byte[] { 9 });
            File.WriteAllBytes(Path.Combine(_folder, "sharedassets0.assets"), bytes.ToArray());
            File.WriteAllBytes(Path.Combine(_folder, "level0"), System.Text.Encoding.UTF8.GetBytes("Spec_WIN_STEAM"));

            var carried = BuildSpecOutputScan.Carried(_folder, new[] { "Spec_WIN", "Spec_WIN_FREE", "Spec_WIN_STEAM" });

            CollectionAssert.AreEqual(new[] { "Spec_WIN_FREE" }, carried, "a bare string is not a serialized name");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void PackedOrMissingData_SaysNothing()
        {
            Assert.IsNull(BuildSpecOutputScan.Carried(Path.Combine(_folder, "missing"), new[] { "Spec_WIN_FREE" }));

            File.WriteAllBytes(Path.Combine(_folder, "data.unity3d"), BuildSpecOutputScan.Key("Spec_WIN_FREE"));
            Assert.IsNull(BuildSpecOutputScan.Carried(_folder, new[] { "Spec_WIN_FREE" }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheDataFolder_FollowsEachPcLayout()
        {
            var build = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Build"));

            Assert.AreEqual(Path.Combine(build, "Bullet Hero_Data"), BuildSpecOutputScan.DataFolder(
                BuildTarget.StandaloneWindows64, Path.Combine(build, "Bullet Hero.exe")));
            Assert.AreEqual(Path.Combine(build, "Bullet Hero_Data"), BuildSpecOutputScan.DataFolder(
                BuildTarget.StandaloneLinux64, Path.Combine(build, "Bullet Hero.x86_64")));
            Assert.AreEqual(Path.Combine(build, "Bullet Hero.app", "Contents", "Resources", "Data"),
                BuildSpecOutputScan.DataFolder(BuildTarget.StandaloneOSX, Path.Combine(build, "Bullet Hero")));
            Assert.IsNull(BuildSpecOutputScan.DataFolder(BuildTarget.Android, Path.Combine(build, "game.apk")));
        }
    }
}
