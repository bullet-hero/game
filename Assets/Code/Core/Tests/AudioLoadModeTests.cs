using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.Core.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // Two decisions that used to be one unconditional line, and the month they were one is what
    // these pin. A clip kept compressed answers no GetData and seeks to the nearest packet, so an
    // editor loading one has no waveform and no accurate scrub; a game decoding one on a phone pays
    // ~90 MB a track and a ~385 ms main-thread spike. Neither failure says anything at the time.
    //
    // The extension list is the other half: three formats are supported and the rest are refused,
    // which is a decision rather than what the engine happens to manage, so it is worth a test that
    // fails the moment somebody adds a fourth line to the switch.
    public class AudioLoadModeTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Default_IsDecompressOnLoad()
        {
            // A context built without a mode - a test, a logo-only load, any older call site - has
            // to load audio the way the project did before the mode existed.
            Assert.AreEqual(AudioLoadMode.DecompressOnLoad, default(AudioLoadMode));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EditorSession_DecodesOnEveryPlatform()
        {
            foreach (PlatformKind platform in System.Enum.GetValues(typeof(PlatformKind)))
                Assert.AreEqual(AudioLoadMode.DecompressOnLoad,
                    AudioLoadPlanner.Resolve(editorSession: true, platform),
                    $"editor on {platform}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Game_KeepsAudioCompressedOnMobileOnly()
        {
            Assert.AreEqual(AudioLoadMode.CompressedInMemory,
                AudioLoadPlanner.Resolve(editorSession: false, PlatformKind.Mobile));
            Assert.AreEqual(AudioLoadMode.DecompressOnLoad,
                AudioLoadPlanner.Resolve(editorSession: false, PlatformKind.Desktop));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Context_CarriesTheModeThroughWithTexture()
        {
            var context = new ResourceContext("base", null, AudioLoadMode.CompressedInMemory);
            Assert.AreEqual(AudioLoadMode.CompressedInMemory, context.Audio);
            Assert.AreEqual(AudioLoadMode.CompressedInMemory,
                context.WithTexture(TextureAuthoring.Unstated).Audio);
        }

        [TestCase(".mp3", AudioType.MPEG)]
        [TestCase(".wav", AudioType.WAV)]
        [TestCase(".ogg", AudioType.OGGVORBIS)]
        [TestCase(".MP3", AudioType.MPEG)]
        [TestCase(".Ogg", AudioType.OGGVORBIS)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ThreeFormatsResolve(string extension, AudioType expected)
        {
            Assert.AreEqual(expected, ResourceUtils.GetAudioTypeFromFileExtension(extension));
            Assert.IsTrue(ResourceUtils.IsSupportedAudioExtension(extension));
        }

        // .oga and .wave name formats that ARE supported and are still refused: the project offers
        // three extensions, not three containers under any spelling. .mp2 is a different codec.
        [TestCase(".oga")]
        [TestCase(".wave")]
        [TestCase(".mp2")]
        [TestCase(".aiff")]
        [TestCase(".aif")]
        [TestCase(".flac")]
        [TestCase(".mod")]
        [TestCase(".xm")]
        [TestCase(".it")]
        [TestCase(".s3m")]
        [TestCase(".vag")]
        [TestCase(".xma")]
        [TestCase(".aac")]
        [TestCase(".m4a")]
        [TestCase(".mp4")]
        [TestCase(".txt")]
        [TestCase("")]
        [TestCase(null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EverythingElseIsRefused(string extension)
        {
            Assert.AreEqual(AudioType.UNKNOWN, ResourceUtils.GetAudioTypeFromFileExtension(extension));
            Assert.IsFalse(ResourceUtils.IsSupportedAudioExtension(extension));
        }

        [TestCase("audio/mpeg", AudioType.MPEG)]
        [TestCase("audio/ogg", AudioType.OGGVORBIS)]
        [TestCase("audio/wav", AudioType.WAV)]
        [TestCase("audio/x-wav", AudioType.WAV)]
        [TestCase("audio/aac", AudioType.UNKNOWN)]
        [TestCase("audio/mp4", AudioType.UNKNOWN)]
        [TestCase("audio/flac", AudioType.UNKNOWN)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MimeTypesAreClosedToTheSameThree(string mimeType, AudioType expected)
        {
            Assert.AreEqual(expected, ResourceUtils.GetAudioTypeFromMimeType(mimeType));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SupportedExtensionsListAgreesWithTheSwitch()
        {
            Assert.AreEqual(3, ResourceUtils.SupportedAudioExtensions.Length);
            foreach (var extension in ResourceUtils.SupportedAudioExtensions)
                Assert.IsTrue(ResourceUtils.IsSupportedAudioExtension(extension), extension);
        }
    }
}
