using BH.Core.Models;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.Graphics;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // The planner is where the author's half and the player's half of a texture decision meet, and
    // the tests that matter are the ones pinning WHICH HALF WINS - which differs per axis, and the
    // three cases are the design rather than three special cases:
    //
    // - MEMORY (compression): the author may only ever REFUSE, never demand, and may never touch the
    //   size cap at all, because that is what bounds the worst case a level can inflict on a device.
    // - LOOK (sampling): the author WINS, because sharp and soft cost the same on every GPU, so there
    //   is no device budget to protect.
    // - COMPOSITION (wrap, per axis): the author is the only one who has an opinion at all.
    //
    // A kind no longer vetoes anything by itself except mip-maps - it SEEDS the two axes split out of
    // it, so every level authored before they existed resolves exactly as it did.
    public class TextureLoadPlannerTests
    {
        private static readonly TextureDevice Phone = new(true);
        private static readonly TextureDevice Desktop = new(false);

        private static ImageHeader Image(int side = 512)
            => new(ImageFileFormat.Png, side, side, true);

        private static TexturesGraphicsSettings Settings(
            TextureCompressionMode compression = TextureCompressionMode.Auto,
            TextureSizeLimit sizeLimit = TextureSizeLimit.Auto,
            TextureMipmapMode mipmaps = TextureMipmapMode.Auto,
            TextureFilterMode filtering = TextureFilterMode.Auto,
            TextureCompressionQuality quality = TextureCompressionQuality.Auto)
            => new(compression, sizeLimit, mipmaps, filtering, quality);

        private static TextureAuthoring By(TextureKind kind = TextureKind.Auto,
            TextureAlpha alpha = TextureAlpha.Auto,
            TextureSampling sampling = TextureSampling.Auto,
            TextureCompressionKind compression = TextureCompressionKind.Auto,
            TextureWrapKind wrapU = TextureWrapKind.Clamp,
            TextureWrapKind wrapV = TextureWrapKind.Clamp)
            => new(kind, alpha, sampling, compression, wrapU, wrapV);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Auto_OnAPhone_CompressesAndCaps()
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Auto), Settings(), Image(), Phone);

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
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Auto), Settings(), Image(), Desktop);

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
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Auto), null, Image(), Desktop);

            Assert.IsFalse(plan.Compress);
            Assert.AreEqual(TextureLoadPlanner.AutoMaxSideDesktop, plan.MaxSide);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PlayerChoice_OverridesTheAutoDefault()
        {
            var forcedOn = TextureLoadPlanner.Resolve(By(TextureKind.Auto),
                Settings(compression: TextureCompressionMode.On), Image(), Desktop);
            var forcedOff = TextureLoadPlanner.Resolve(By(TextureKind.Auto),
                Settings(compression: TextureCompressionMode.Off), Image(), Phone);

            Assert.IsTrue(forcedOn.Compress);
            Assert.IsFalse(forcedOff.Compress);
        }

        [Test]
        [TestCase(TextureSizeLimit.Unlimited, 0)]
        [TestCase(TextureSizeLimit.Side512, 512)]
        [TestCase(TextureSizeLimit.Side1024, 1024)]
        [TestCase(TextureSizeLimit.Side2048, 2048)]
        [TestCase(TextureSizeLimit.Side4096, 4096)]
        [TestCase(TextureSizeLimit.Side8192, 8192)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SizeLimit_ResolvesToItsOwnNumber(TextureSizeLimit limit, int expected)
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Auto), Settings(sizeLimit: limit),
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
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.PixelArt),
                Settings(TextureCompressionMode.On, TextureSizeLimit.Side1024, TextureMipmapMode.On),
                Image(), Phone);

            Assert.IsFalse(plan.Compress);
            Assert.IsFalse(plan.Mipmaps);
            Assert.AreEqual(FilterMode.Point, plan.Filter);

            // The fourth thing it refuses, and the one nothing else may ask for: being averaged
            // while it is resized.
            Assert.AreEqual(FilterMode.Point, plan.Resample);

            // ...and keeps the cap, which is not a preference.
            Assert.AreEqual(1024, plan.MaxSide);
        }

        // Auto resolves to Trilinear here rather than Bilinear, because mip-maps default to on and
        // Trilinear is what blends between them. That is a deliberate change from what every level
        // sampled with before this setting existed - free in memory, and the seam it removes is
        // visible on any image drawn small.
        [Test]
        [TestCase(TextureKind.Auto)]
        [TestCase(TextureKind.Photo)]
        [TestCase(TextureKind.Graphic)]
        [TestCase(TextureKind.Gradient)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryKindButPixelArt_IsSmoothed(TextureKind kind)
        {
            var plan = TextureLoadPlanner.Resolve(By(kind), Settings(), Image(), Desktop);

            Assert.AreEqual(FilterMode.Trilinear, plan.Filter);
            Assert.AreEqual(FilterMode.Bilinear, plan.Resample);
        }

        // A photo is the one kind block compression is genuinely safe on, so it takes the fast
        // encoder; everything else - including "the author said nothing" - takes the careful one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AutoQuality_OnlyAPhoto_TakesTheFastEncoder()
        {
            var settings = Settings(compression: TextureCompressionMode.On);

            Assert.IsFalse(TextureLoadPlanner.Resolve(By(TextureKind.Photo), settings, Image(), Phone)
                .CompressHighQuality);
            Assert.IsTrue(TextureLoadPlanner.Resolve(By(TextureKind.Graphic), settings, Image(), Phone)
                .CompressHighQuality);
            Assert.IsTrue(TextureLoadPlanner.Resolve(By(TextureKind.Auto), settings, Image(), Phone)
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

            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Photo),
                Settings(compression: TextureCompressionMode.On), small, Phone);

            Assert.IsFalse(plan.Compress);
        }

        // A gradient is the second kind that refuses compression, and the reason is the format rather
        // than the encoder: BC1 stores two 5:6:5 endpoints per 4x4 block, so a gradual ramp comes back
        // banded however carefully it was encoded. It refuses nothing else.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Gradient_RefusesCompressionAndKeepsEverythingElse()
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Gradient),
                Settings(TextureCompressionMode.On, TextureSizeLimit.Auto, TextureMipmapMode.On),
                Image(), Phone);

            Assert.IsFalse(plan.Compress);
            Assert.IsTrue(plan.Mipmaps);
            Assert.AreEqual(FilterMode.Trilinear, plan.Filter);
            Assert.AreEqual(FilterMode.Bilinear, plan.Resample);
        }

        // The invariant that keeps a refusing kind from being a way around the device's budget.
        [Test]
        [TestCase(TextureKind.PixelArt)]
        [TestCase(TextureKind.Gradient)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoKindMayRefuseTheSizeCap(TextureKind kind)
        {
            var plan = TextureLoadPlanner.Resolve(By(kind),
                Settings(sizeLimit: TextureSizeLimit.Side512), Image(), Phone);

            Assert.AreEqual(512, plan.MaxSide);
        }

        // The kind SEEDS the Auto and never beats an explicit choice - the one direction this
        // setting's Auto is allowed to read the author's half at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CompressionQuality_Explicit_OverridesTheKind()
        {
            var fastOnAGraphic = TextureLoadPlanner.Resolve(By(TextureKind.Graphic),
                Settings(TextureCompressionMode.On, quality: TextureCompressionQuality.Fast),
                Image(), Phone);
            var highOnAPhoto = TextureLoadPlanner.Resolve(By(TextureKind.Photo),
                Settings(TextureCompressionMode.On, quality: TextureCompressionQuality.High),
                Image(), Phone);

            Assert.IsFalse(fastOnAGraphic.CompressHighQuality);
            Assert.IsTrue(highOnAPhoto.CompressHighQuality);
        }

        [Test]
        [TestCase(TextureFilterMode.Point, FilterMode.Point)]
        [TestCase(TextureFilterMode.Bilinear, FilterMode.Bilinear)]
        [TestCase(TextureFilterMode.Trilinear, FilterMode.Trilinear)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Filtering_ExplicitChoice_IsWhatIsUsed(TextureFilterMode mode, FilterMode expected)
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Photo),
                Settings(filtering: mode), Image(), Desktop);

            Assert.AreEqual(expected, plan.Filter);
        }

        // Trilinear with no mip chain IS bilinear on the hardware, so the plan says bilinear - the
        // editor's readout prints the plan, and a readout that states what was asked for rather than
        // what happened is worse than none.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Filtering_TrilinearWithoutMipmaps_DegradesToBilinear()
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Photo),
                Settings(mipmaps: TextureMipmapMode.Off, filtering: TextureFilterMode.Trilinear),
                Image(), Desktop);

            Assert.AreEqual(FilterMode.Bilinear, plan.Filter);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PixelArt_StaysPointHoweverThePlayerFilters()
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.PixelArt),
                Settings(filtering: TextureFilterMode.Trilinear), Image(), Desktop);

            Assert.AreEqual(FilterMode.Point, plan.Filter);
        }

        // THE REGRESSION THIS SPLIT EXISTS FOR. Filtering is how the finished texture is SAMPLED;
        // how it is REDUCED belongs to the kind alone. Before the split, a player asking for Point
        // everywhere silently turned every downscale into a nearest-neighbour one, which throws away
        // fifteen pixels in sixteen going 4096 -> 1024 and cannot be repaired by the mip chain
        // afterwards, because the detail is already gone.
        [Test]
        [TestCase(TextureKind.Auto)]
        [TestCase(TextureKind.Photo)]
        [TestCase(TextureKind.Graphic)]
        [TestCase(TextureKind.Gradient)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PlayerFilter_NeverChangesHowAnImageIsResampled(TextureKind kind)
        {
            var plan = TextureLoadPlanner.Resolve(By(kind),
                Settings(filtering: TextureFilterMode.Point), Image(4096), Phone);

            Assert.AreEqual(FilterMode.Point, plan.Filter);
            Assert.AreEqual(FilterMode.Bilinear, plan.Resample);
        }

        // Wrap has no player half at all: what lies outside an image is composition, and no device
        // has an opinion about it.
        [TestCase(TextureWrapKind.Clamp, TextureWrapMode.Clamp)]
        [TestCase(TextureWrapKind.Repeat, TextureWrapMode.Repeat)]
        [TestCase(TextureWrapKind.Mirror, TextureWrapMode.Mirror)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Wrap_IsTheAuthorsAlone(TextureWrapKind wrap, TextureWrapMode expected)
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.PixelArt, wrapU: wrap, wrapV: wrap),
                Settings(TextureCompressionMode.On, TextureSizeLimit.Side512, TextureMipmapMode.On),
                Image(), Phone);

            Assert.AreEqual(expected, plan.WrapU);
            Assert.AreEqual(expected, plan.WrapV);
        }

        // THE CASE THE PER-AXIS SPLIT EXISTS FOR: a strip that tiles along one axis and is clamped on
        // the other. One Wrap could only stretch or repeat both, so this content was unsayable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Wrap_TheTwoAxesAreIndependent()
        {
            var plan = TextureLoadPlanner.Resolve(
                By(wrapU: TextureWrapKind.Repeat, wrapV: TextureWrapKind.Clamp),
                Settings(), Image(), Desktop);

            Assert.AreEqual(TextureWrapMode.Repeat, plan.WrapU);
            Assert.AreEqual(TextureWrapMode.Clamp, plan.WrapV);
        }

        // SHARP OR SOFT IS A LOOK, so unlike every memory axis the author wins outright - the player's
        // Filtering does not get to blur a picture the level says has hard pixels.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sampling_Sharp_BeatsThePlayersFilter()
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Photo, sampling: TextureSampling.Sharp),
                Settings(filtering: TextureFilterMode.Trilinear), Image(), Desktop);

            Assert.AreEqual(FilterMode.Point, plan.Filter);
        }

        // The other direction, and the one a kind alone could never express: pixel art that is
        // deliberately drawn soft, and a global Point undone for one image that needs it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sampling_Smooth_UndoesBothThePlayersPointAndTheKindsSeed()
        {
            var overPlayer = TextureLoadPlanner.Resolve(
                By(TextureKind.Graphic, sampling: TextureSampling.Smooth),
                Settings(filtering: TextureFilterMode.Point), Image(), Desktop);
            var overKind = TextureLoadPlanner.Resolve(
                By(TextureKind.PixelArt, sampling: TextureSampling.Smooth), Settings(), Image(), Desktop);

            Assert.AreEqual(FilterMode.Trilinear, overPlayer.Filter);

            // Bilinear rather than trilinear because the kind still refuses the mip chain, and
            // trilinear without one IS bilinear - the plan says what the hardware will do.
            Assert.AreEqual(FilterMode.Bilinear, overKind.Filter);
        }

        // Two questions, two members. Refusing to be AVERAGED while being resized is pixel art's
        // alone; asking for hard pixels on screen must not turn a photograph's downscale into a
        // nearest-neighbour one, which is the regression the Filter/Resample split already records.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sampling_NeverChangesHowAnImageIsResampled()
        {
            var sharpPhoto = TextureLoadPlanner.Resolve(
                By(TextureKind.Photo, sampling: TextureSampling.Sharp), Settings(), Image(4096), Phone);
            var smoothPixelArt = TextureLoadPlanner.Resolve(
                By(TextureKind.PixelArt, sampling: TextureSampling.Smooth), Settings(), Image(4096), Phone);

            Assert.AreEqual(FilterMode.Bilinear, sharpPhoto.Resample);
            Assert.AreEqual(FilterMode.Point, smoothPixelArt.Resample);
        }

        // The mip veto is the ONE thing a kind still decides on its own, and sampling may not restore
        // it: a lower mip level is a blurred copy, which is exactly what PixelArt exists to forbid.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Mipmaps_StayTheKindsVeto_WhateverSamplingSays()
        {
            var plan = TextureLoadPlanner.Resolve(
                By(TextureKind.PixelArt, sampling: TextureSampling.Smooth),
                Settings(mipmaps: TextureMipmapMode.On), Image(), Desktop);

            Assert.IsFalse(plan.Mipmaps);
        }

        // A MEMORY axis, so the author may only ever narrow: Refuse ends it whatever the device asked
        // for, and this is what an author protecting one precious image now says instead of calling a
        // photograph a Gradient.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Compression_Refuse_BeatsThePlayer()
        {
            var plan = TextureLoadPlanner.Resolve(
                By(TextureKind.Photo, compression: TextureCompressionKind.Refuse),
                Settings(compression: TextureCompressionMode.On), Image(), Phone);

            Assert.IsFalse(plan.Compress);
        }

        // Allow gives memory BACK, which is why it is allowed to beat the kind's own seed - the half of
        // the split a level could not express at all while the veto lived inside TextureKind.
        [TestCase(TextureKind.PixelArt)]
        [TestCase(TextureKind.Gradient)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Compression_Allow_OverridesTheKindsSeed(TextureKind kind)
        {
            var plan = TextureLoadPlanner.Resolve(By(kind, compression: TextureCompressionKind.Allow),
                Settings(compression: TextureCompressionMode.On), Image(), Phone);

            Assert.IsTrue(plan.Compress);
        }

        // ...and still cannot DEMAND it: permission is not a request, so a device that compresses
        // nothing keeps compressing nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Compression_Allow_StillObeysAPlayerWhoTurnedItOff()
        {
            var plan = TextureLoadPlanner.Resolve(
                By(TextureKind.Gradient, compression: TextureCompressionKind.Allow),
                Settings(compression: TextureCompressionMode.Off), Image(), Phone);

            Assert.IsFalse(plan.Compress);
        }

        // Nor may it buy its way past the size cap, exactly as no kind can.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compression_Refuse_KeepsTheSizeCap()
        {
            var plan = TextureLoadPlanner.Resolve(
                By(compression: TextureCompressionKind.Refuse),
                Settings(sizeLimit: TextureSizeLimit.Side512), Image(), Phone);

            Assert.AreEqual(512, plan.MaxSide);
        }

        // The claim has to survive a header that says alpha IS possible - that is the only case it
        // exists for, since a header proving alpha impossible is already handled by the decoder.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Alpha_Opaque_SetsDropAlphaWhateverTheHeaderSays()
        {
            var withAlpha = new ImageHeader(ImageFileFormat.Png, 512, 512, true);

            Assert.IsTrue(TextureLoadPlanner
                .Resolve(By(alpha: TextureAlpha.Opaque), Settings(), withAlpha, Desktop).DropAlpha);
            Assert.IsTrue(TextureLoadPlanner
                .Resolve(By(alpha: TextureAlpha.Opaque), Settings(), default, Desktop).DropAlpha);
            Assert.IsFalse(TextureLoadPlanner
                .Resolve(By(), Settings(), withAlpha, Desktop).DropAlpha);
        }

        // An unreadable header is what a format this project does not parse looks like, and it must
        // not turn the player's own setting off.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UnknownHeader_KeepsThePlayersChoice()
        {
            var plan = TextureLoadPlanner.Resolve(By(TextureKind.Auto),
                Settings(compression: TextureCompressionMode.On), default, Desktop);

            Assert.IsTrue(plan.Compress);
        }
    }
}