using System;
using System.IO;
using BH.Core.Utils;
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
        public void FindDataFile_ResolvesBson_WhenOnlyBsonExists()
        {
            File.WriteAllBytes(Path.Combine(_tempDirectory.FullName, "level.bson"), Array.Empty<byte>());

            var result = PathUtils.FindDataFile(_tempDirectory, "level");

            Assert.IsNotNull(result);
            Assert.AreEqual(SerializationType.Bson, result.Value.Format);
            Assert.AreEqual("level.bson", result.Value.File.Name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindDataFile_PrefersJson_WhenBothExist()
        {
            File.WriteAllText(Path.Combine(_tempDirectory.FullName, "level.json"), "{}");
            File.WriteAllBytes(Path.Combine(_tempDirectory.FullName, "level.bson"), Array.Empty<byte>());

            var result = PathUtils.FindDataFile(_tempDirectory, "level");

            Assert.IsNotNull(result);
            Assert.AreEqual(SerializationType.Json, result.Value.Format);
        }
    }
}
