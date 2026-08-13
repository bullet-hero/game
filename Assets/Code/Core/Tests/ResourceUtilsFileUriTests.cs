using BH.Core.Utils;
using NUnit.Framework;

namespace BH.Core.Tests
{
    public class ResourceUtilsFileUriTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFileUri_AndroidAbsolutePath_GetsFileScheme()
        {
            const string path = "/storage/emulated/0/Android/data/com.vertoker.BulletHero/files/levels/id/Spider Dance.mp3";
            Assert.AreEqual(ResourceUtils.FilePathPrefix + path, ResourceUtils.ToFileUri(path));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFileUri_WindowsAbsolutePath_GetsFileScheme()
        {
            const string path = @"C:\Users\vertoker\AppData\LocalLow\vertoker\Bullet Hero\levels\id\Spider Dance.mp3";
            Assert.AreEqual(ResourceUtils.FilePathPrefix + path, ResourceUtils.ToFileUri(path));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFileUri_AlreadyFileScheme_Unchanged()
        {
            const string uri = "file:///storage/emulated/0/levels/id/track.ogg";
            Assert.AreEqual(uri, ResourceUtils.ToFileUri(uri));
        }

        // The StreamingAssets path on Android is a jar URI, not a filesystem path - prefixing it
        // produces "file://jar:file://..." and every load from StreamingAssets fails.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFileUri_AndroidStreamingAssetsJarUri_Unchanged()
        {
            const string uri = "jar:file:///data/app/com.vertoker.BulletHero/base.apk!/assets/level.json";
            Assert.AreEqual(uri, ResourceUtils.ToFileUri(uri));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFileUri_HttpUri_Unchanged()
        {
            const string uri = "https://example.com/levels/track.mp3";
            Assert.AreEqual(uri, ResourceUtils.ToFileUri(uri));
        }

        [TestCase(null)]
        [TestCase("")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFileUri_Empty_Unchanged(string path)
        {
            Assert.AreEqual(path, ResourceUtils.ToFileUri(path));
        }
    }
}
