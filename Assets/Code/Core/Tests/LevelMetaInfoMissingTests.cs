using System;
using System.IO;
using BH.Core.Models;
using BH.Core.Models.Primitives;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // A stub must survive every With*: a dropped flag lets an ordinary save write the placeholder.
    public class LevelMetaInfoMissingTests
    {
        private static readonly Guid FolderGuid = Guid.NewGuid();

        private static LevelMetaInfo Stub(string folderName) =>
            LevelMetaInfo.OfMissingMeta(new DirectoryInfo(Path.Combine(Path.GetTempPath(), folderName)),
                false, default);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OfMissingMeta_OnAGuidFolder_TakesItsIdAndIsListed()
        {
            var info = Stub(FolderGuid.ToString());

            Assert.IsTrue(info.MetaMissing);
            Assert.IsFalse(info.LevelMissing);
            Assert.IsTrue(info.IsValid());
            Assert.IsFalse(info.NewerThanThisBuild);
            Assert.AreEqual(new LevelId(FolderGuid), info.Meta.LevelId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OfMissingMeta_OnAnyOtherFolder_HasTheNullId()
        {
            Assert.AreEqual(LevelId.Null, Stub("my level").Meta.LevelId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryWith_KeepsMetaMissing()
        {
            var info = Stub(FolderGuid.ToString());

            Assert.IsTrue(info.WithLevelFormat(SerializationType.Blob).MetaMissing);
            Assert.IsTrue(info.WithMetaFormat(SerializationType.Blob).MetaMissing);
            Assert.IsTrue(info.WithLevelProtection(true).MetaMissing);
            Assert.IsTrue(info.WithModifiedUtc(DateTime.UtcNow).MetaMissing);
            Assert.IsTrue(info.WithLogo(null, ResourceId.Null).MetaMissing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryWith_KeepsLevelMissing()
        {
            var info = new LevelMetaInfo(new DirectoryInfo("."), new LevelMeta()).WithLevelMissing(true);

            Assert.IsTrue(info.LevelMissing);
            Assert.IsTrue(info.WithLevelFormat(SerializationType.Blob).LevelMissing);
            Assert.IsTrue(info.WithMetaFormat(SerializationType.Blob).LevelMissing);
            Assert.IsTrue(info.WithLevelProtection(true).LevelMissing);
            Assert.IsTrue(info.WithModifiedUtc(DateTime.UtcNow).LevelMissing);
            Assert.IsTrue(info.WithLogo(null, ResourceId.Null).LevelMissing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WithRepairedMeta_LeavesTheStubState()
        {
            var meta = new LevelMeta();
            var repaired = Stub(FolderGuid.ToString()).WithRepairedMeta(meta, SerializationType.Blob);

            Assert.IsFalse(repaired.MetaMissing);
            Assert.AreSame(meta, repaired.Meta);
            Assert.AreEqual(SerializationType.Blob, repaired.MetaFormat);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TwoInfos_DifferingOnlyInAFlag_AreNotEqual()
        {
            var info = new LevelMetaInfo(new DirectoryInfo("."), new LevelMeta());

            Assert.AreNotEqual(info, info.WithLevelMissing(true));

            var stub = Stub(FolderGuid.ToString());
            Assert.AreNotEqual(stub, stub.WithRepairedMeta(stub.Meta, stub.MetaFormat));
        }
    }
}
