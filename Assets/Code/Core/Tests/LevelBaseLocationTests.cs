using System.IO;
using BH.Core.Models;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Serialization.Serializers;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // A resource resolves against the level's BASE, and the base has to survive every hand it
    // passes through: LevelMetaInfo -> ResourceContext -> ResourceManager. The two failures this
    // pins are both silent - a base that arrives as a folder NAME resolves against the wrong root,
    // and a With* that rebuilds the struct without carrying it blanks the base of a level that has
    // no directory to re-derive one from.
    public class LevelBaseLocationTests
    {
        private static DirectoryInfo Dir() => new(Path.Combine(Path.GetTempPath(), "bh-base-test"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MetaInfo_FromDirectory_TakesItsFullPathAsBase()
        {
            var directory = Dir();
            var info = new LevelMetaInfo(directory, new LevelMeta());
            Assert.AreEqual(directory.FullName, info.BaseLocation);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CreateContext_FromMetaInfo_CarriesTheResolvedBase()
        {
            var directory = Dir();
            var context = ResourceUtils.CreateContext(new LevelMetaInfo(directory, new LevelMeta()));
            Assert.AreEqual(directory.FullName, context.LevelBase);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CreateContext_FromDirectory_CarriesFullPathNotName()
        {
            var directory = Dir();
            var context = ResourceUtils.CreateContext(directory);
            Assert.AreEqual(directory.FullName, context.LevelBase);
            Assert.AreNotEqual(directory.Name, context.LevelBase);
        }

        // Each With* rebuilds the whole struct; one that dropped the base would only be noticed on
        // a level with no directory behind it, and then only as images that stop resolving.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MetaInfo_EveryWith_KeepsTheBase()
        {
            var directory = Dir();
            var info = new LevelMetaInfo(directory, new LevelMeta());
            var expected = directory.FullName;

            Assert.AreEqual(expected, info.WithLevelFormat(SerializationType.Blob).BaseLocation);
            Assert.AreEqual(expected, info.WithMetaFormat(SerializationType.Blob).BaseLocation);
            Assert.AreEqual(expected, info.WithLevelProtection(true).BaseLocation);
            Assert.AreEqual(expected, info.WithLogo(null, default).BaseLocation);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Context_WithTexture_KeepsTheBase()
        {
            var context = new ResourceContext("jar:file:///base.apk!/assets/levels/volcano");
            var authoring = new TextureAuthoring(SDK.Models.Enums.Resources.TextureKind.PixelArt,
                SDK.Models.Enums.Resources.TextureAlpha.Opaque,
                SDK.Models.Enums.Resources.TextureSampling.Sharp,
                SDK.Models.Enums.Resources.TextureCompressionKind.Refuse,
                SDK.Models.Enums.Resources.TextureWrapKind.Repeat,
                SDK.Models.Enums.Resources.TextureWrapKind.Mirror);

            var spliced = context.WithTexture(authoring);

            Assert.AreEqual(context.LevelBase, spliced.LevelBase);

            // The splice is per resource, so it must carry every one of the author's answers and
            // nothing else - the settings reference stays the level-wide one it was built with.
            Assert.AreEqual(authoring.Kind, spliced.Texture.Kind);
            Assert.AreEqual(authoring.Alpha, spliced.Texture.Alpha);
            Assert.AreEqual(authoring.Sampling, spliced.Texture.Sampling);
            Assert.AreEqual(authoring.Compression, spliced.Texture.Compression);
            Assert.AreEqual(authoring.WrapU, spliced.Texture.WrapU);
            Assert.AreEqual(authoring.WrapV, spliced.Texture.WrapV);
        }
    }
}
