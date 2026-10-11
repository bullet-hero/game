using System;
using System.IO;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using NUnit.Framework;

namespace BH.Core.Tests
{
    public class PathUtilsTests
    {
        private DirectoryInfo _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "BH_PathUtilsTests_" + Guid.NewGuid()));
            _tempDirectory.Create();
        }
        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory.Exists)
                _tempDirectory.Delete(recursive: true);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindDataFile_ReturnsNull_WhenNeitherExtensionExists()
        {
            var result = PathUtils.FindDataFile(_tempDirectory, "level");
            Assert.IsNull(result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindDataFile_ResolvesJson_WhenOnlyJsonExists()
        {
            File.WriteAllText(Path.Combine(_tempDirectory.FullName, "level.json"), "{}");

            var result = PathUtils.FindDataFile(_tempDirectory, "level");

            Assert.IsNotNull(result);
            Assert.AreEqual(SerializationType.Json, result.Value.Format);
            Assert.AreEqual("level.json", result.Value.File.Name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindDataFile_ResolvesBlob_WhenOnlyBlobExists()
        {
            File.WriteAllBytes(Path.Combine(_tempDirectory.FullName, "level.blob"), Array.Empty<byte>());

            var result = PathUtils.FindDataFile(_tempDirectory, "level");

            Assert.IsNotNull(result);
            Assert.AreEqual(SerializationType.Blob, result.Value.Format);
            Assert.AreEqual("level.blob", result.Value.File.Name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindDataFile_PrefersJson_WhenBothExist()
        {
            File.WriteAllText(Path.Combine(_tempDirectory.FullName, "level.json"), "{}");
            File.WriteAllBytes(Path.Combine(_tempDirectory.FullName, "level.blob"), Array.Empty<byte>());

            var result = PathUtils.FindDataFile(_tempDirectory, "level");

            Assert.IsNotNull(result);
            Assert.AreEqual(SerializationType.Json, result.Value.Format);
        }

        #region Statistics

        // stats/ is a SIBLING of levels/ and backups/, never a child of a level folder: what is in
        // it describes the player, and a level folder is a portable document that gets zipped,
        // shared and deleted.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StatisticsDirectory_SitsBesideLevelsAndBackups()
        {
            var stats = PathUtils.GetStatisticsDirectoryInfo();
            var root = PathUtils.GetSaveRootDirectoryInfo();

            Assert.AreEqual(FileNames.StatisticsDirectory, stats.Name);
            Assert.AreEqual(root.FullName, stats.Parent?.FullName);
            Assert.AreEqual(PathUtils.GetLevelDirectoryInfo().Parent?.FullName, stats.Parent?.FullName);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StatisticsFilePath_IsInsideTheStatisticsDirectory()
        {
            var path = PathUtils.GetStatisticsFilePath();

            Assert.AreEqual(FileNames.StatisticsDirectory, Path.GetDirectoryName(path));
            Assert.AreEqual(FileNames.StatisticsFileName, Path.GetFileName(path));
        }

        // Named by the LevelId, exactly as the level folder and the backups folder are: a title is
        // edited, translated and duplicated, an id is not.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LevelStatisticsPath_IsNamedByTheLevelId()
        {
            var levelId = LevelId.NewId();
            var path = PathUtils.GetLevelStatisticsFilePath(levelId);

            Assert.AreEqual(FileNames.StatisticsDirectory, Path.GetDirectoryName(path));
            Assert.AreEqual(levelId.value + ".json", Path.GetFileName(path));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LevelStatisticsPath_DiffersPerLevel()
        {
            var first = PathUtils.GetLevelStatisticsFilePath(LevelId.NewId());
            var second = PathUtils.GetLevelStatisticsFilePath(LevelId.NewId());

            Assert.AreNotEqual(first, second);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LevelStatisticsFile_ResolvesUnderTheSaveRoot()
        {
            var levelId = LevelId.NewId();
            var file = PathUtils.GetLevelStatisticsFile(levelId);

            Assert.AreEqual(levelId.value + ".json", file.Name);
            Assert.AreEqual(PathUtils.GetStatisticsDirectoryInfo().FullName, file.Directory?.FullName);
            Assert.IsFalse(file.Exists, "A level nobody has played has no statistics file");
        }

        #endregion

        #region HasLevelDocument

        [TestCase("level.json")]
        [TestCase("level.blob")]
        [TestCase("level.json.gpg")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HasLevelDocument_FindsAPlainOrEncryptedLevel(string fileName)
        {
            File.WriteAllText(Path.Combine(_tempDirectory.FullName, fileName), "{}");
            Assert.IsTrue(PathUtils.HasLevelDocument(_tempDirectory));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HasLevelDocument_IsFalse_WithOnlyMetadata()
        {
            File.WriteAllText(Path.Combine(_tempDirectory.FullName, "metadata.json"), "{}");
            Assert.IsFalse(PathUtils.HasLevelDocument(_tempDirectory));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HasLevelDocument_IsFalse_ForNoFolder()
        {
            Assert.IsFalse(PathUtils.HasLevelDocument(null));
        }

        #endregion
    }
}
