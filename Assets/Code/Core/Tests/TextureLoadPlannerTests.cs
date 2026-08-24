using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.Graphics;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // The planner is where the author's half and the player's half of a texture decision meet, and
    // the tests that matter are the ones pinning WHICH HALF WINS. Two rules carry the whole design:
    // an artistic kind may only ever restrict (pixel art refuses compression however the player set
    // it), and the size cap may never be refused, because it is what bounds the worst case a level
    // can inflict on a device.
    public class TextureLoadPlannerTests
    {
        private static readonly TextureDevice Phone = new(true);
        private static readonly TextureDevice Desktop = new(false);

        private static ImageHeader Image(int side = 512)
            => new(ImageFileFormat.Png, side, side, true);

        private static TexturesGraphicsSettings Settings(
            TextureCompressionMode compression = TextureCompressionMode.Auto,
            TextureSizeLimit sizeLimit = TextureSizeLimit.Auto,
            TextureMipmapMode mipmaps = TextureMipmapMode.Auto)
            => new(compression, sizeLimit, mipmaps);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Auto_OnAPhone_CompressesAndCaps()
        {
            var plan = TextureLoadPlanner.Resolve(TextureKind.Auto, Settings(), Image(), Phone);

            Assert.IsTrue(plan.Compress);
            Assert.AreEqual(TextureLoadPlanner.AutoMaxSideMobile, plan.MaxSide);
            Assert.IsTrue(plan.Mipmaps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Auto_OnADesktop_KeepsFullFidelity()
        {
            var plan = TextureLoadPlanner.Resolve(TextureKind.Auto, Settings(), Image(), Desktop);

            Assert.IsFalse(plan.Compress);
            Assert.AreEqual(TextureLoadPlanner.AutoMaxSideDesktop, plan.MaxSide);
            Assert.IsTrue(plan.Mipmaps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NullSettings_ResolveAsAuto()
        {
            var plan = TextureLoadPlanner.Resolve(TextureKind.Auto, null, Image(), Desktop);

            Assert.IsFalse(plan.Compress);
            Assert.AreEqual(TextureLoadPlanner.AutoMaxSideDesktop, plan.MaxSide);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PlayerChoice_OverridesTheAutoDefault()
        {
            var forcedOn = TextureLoadPlanner.Resolve(TextureKind.Auto,
                Settings(compression: TextureCompressionMode.On), Image(), Desktop);
            var forcedOff = TextureLoadPlanner.Resolve(TextureKind.Auto,
                Settings(compression: TextureCompressionMode.Off), Image(), Phone);

            Assert.IsTrue(forcedOn.Compress);
            Assert.IsFalse(forcedOff.Compress);
        }

        [Test]
        [TestCase(TextureSizeLimit.Unlimited, 0)]
        [TestCase(TextureSizeLimit.Side1024, 1024)]
        [TestCase(TextureSizeLimit.Side2048, 2048)]
        [TestCase(TextureSizeLimit.Side4096, 4096)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SizeLimit_ResolvesToItsOwnNumber(TextureSizeLimit limit, int expected)
        {
            var plan = TextureLoadPlanner.Resolve(TextureKind.Auto, Settings(sizeLimit: limit),
                Image(), Phone);

            Assert.AreEqual(expected, plan.MaxSide);
        }

        // The one rule that makes the artistic axis worth having: it restricts, and it cannot be
        // overridden by the device's own preference in the other direction.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PixelArt_RefusesCompressionAndMipmapsHoweverTheyAreSet()
        {
            var plan = TextureLoadPlanner.Resolve(TextureKind.PixelArt,
                Settings(TextureCompressionMode.On, TextureSizeLimit.Side1024, TextureMipmapMode.On),
                Image(), Phone);

            Assert.IsFalse(plan.Compress);
            Assert.IsFalse(plan.Mipmaps);
            Assert.AreEqual(FilterMode.Point, plan.Filter);

            // ...and keeps the cap, which is not a preference.
            Assert.AreEqual(1024, plan.MaxSide);
        }

        [Test]
        [TestCase(TextureKind.Auto)]
        [TestCase(TextureKind.Photo)]
        [TestCase(TextureKind.Graphic)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryKindButPixelArt_IsSmoothed(TextureKind kind)
        {
            var plan = TextureLoadPlanner.Resolve(kind, Settings(), Image(), Desktop);

            Assert.AreEqual(FilterMode.Bilinear, plan.Filter);
        }

        // A photo is the one kind block compression is genuinely safe on, so it takes the fast
        // encoder; everything else - including "the author said nothing" - takes the careful one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyAPhoto_TakesTheFastEncoder()
        {
            var settings = Settings(compression: TextureCompressionMode.On);

            Assert.IsFalse(TextureLoadPlanner.Resolve(TextureKind.Photo, settings, Image(), Phone)
                .CompressHighQuality);
            Assert.IsTrue(TextureLoadPlanner.Resolve(TextureKind.Graphic, settings, Image(), Phone)
                .CompressHighQuality);
            Assert.IsTrue(TextureLoadPlanner.Resolve(TextureKind.Auto, settings, Image(), Phone)
                .CompressHighQuality);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TinyImages_AreNeverCompressed()
        {
            var small = new ImageHeader(ImageFileFormat.Png,
                TextureLoadPlanner.MinCompressedSide - 1, 512, true);

            var plan = TextureLoadPlanner.Resolve(TextureKind.Photo,
                Settings(compression: TextureCompressionMode.On), small, Phone);

            Assert.IsFalse(plan.Compress);
        }

        // An unreadable header is what a format this project does not parse looks like, and it must
        // not turn the player's own setting off.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UnknownHeader_KeepsThePlayersChoice()
        {
            var plan = TextureLoadPlanner.Resolve(TextureKind.Auto,
                Settings(compression: TextureCompressionMode.On), default, Desktop);

            Assert.IsTrue(plan.Compress);
        }
    }
}
