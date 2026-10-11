using System;
using System.IO;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;

namespace BH.Core.Tests
{
    public class LevelMetaRepairTests
    {
        private DirectoryInfo _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "BH_LevelMetaRepairTests_" + Guid.NewGuid()));
            _tempDirectory.Create();
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory.Exists)
                _tempDirectory.Delete(recursive: true);
        }

        private string PathOf(string name) => Path.Combine(_tempDirectory.FullName, name);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreatePlaceholder_IsNamedAfterTheFolder()
        {
            var meta = LevelMetaRepair.CreatePlaceholder(_tempDirectory);
            Assert.AreEqual(_tempDirectory.Name, ((StringValue)meta.LevelName).Value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CreatePlaceholder_PointsAtTheCoverThatExists()
        {
            File.WriteAllBytes(PathOf(FileNames.LogoFileNameJpg), new byte[] { 1 });

            var meta = LevelMetaRepair.CreatePlaceholder(_tempDirectory);

            Assert.AreEqual(FileNames.LogoFileNameJpg, meta.LevelLogo.Uri);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CreateRepaired_KeepsARealId()
        {
            var placeholder = new LevelMeta();
            Assert.AreEqual(placeholder.LevelId, LevelMetaRepair.CreateRepaired(placeholder).LevelId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CreateRepaired_MintsAnIdForTheNullOne()
        {
            var placeholder = new LevelMeta { LevelId = LevelId.Null };
            Assert.IsTrue(LevelMetaRepair.CreateRepaired(placeholder).LevelId.IsEnabled());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MoveDamagedAside_KeepsTheBytesUnderBak()
        {
            File.WriteAllText(PathOf("metadata.json"), "xxx");

            var moved = LevelMetaRepair.MoveDamagedAside(_tempDirectory);

            Assert.IsNotNull(moved);
            Assert.IsFalse(File.Exists(PathOf("metadata.json")));
            Assert.AreEqual("xxx", File.ReadAllText(PathOf("metadata.json.bak")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MoveDamagedAside_ReplacesAnOlderBak()
        {
            File.WriteAllText(PathOf("metadata.json.bak"), "old");
            File.WriteAllText(PathOf("metadata.json"), "new");

            LevelMetaRepair.MoveDamagedAside(_tempDirectory);

            Assert.AreEqual("new", File.ReadAllText(PathOf("metadata.json.bak")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MoveDamagedAside_DoesNothingWithoutMetadata()
        {
            File.WriteAllText(PathOf("level.json"), "{}");

            Assert.IsNull(LevelMetaRepair.MoveDamagedAside(_tempDirectory));
            Assert.AreEqual(1, _tempDirectory.GetFiles().Length);
        }
    }
}
