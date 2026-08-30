using System.IO;
using BH.Core.Utils;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // A level's base location is a resolved path on desktop and a jar: URI inside an Android APK,
    // and one join has to serve both. Path.Combine cannot: it discards its left argument when the
    // right one is rooted, and on Windows it produces backslashes, which are not legal in a URI
    // path - ToFileUri passes a string that already carries a scheme through untouched, so those
    // backslashes would reach UnityWebRequest verbatim.
    public class ResourceUtilsCombineUriTests
    {
        private const string JarBase =
            "jar:file:///data/app/~~hash/com.vertoker.BulletHero-hash/base.apk!/assets/levels/volcano";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CombineUri_JarBase_JoinsWithForwardSlash()
        {
            Assert.AreEqual(JarBase + "/logo.jpg", ResourceUtils.CombineUri(JarBase, "logo.jpg"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CombineUri_JarBaseWithTrailingSlash_DoesNotDoubleSeparator()
        {
            Assert.AreEqual(JarBase + "/logo.jpg", ResourceUtils.CombineUri(JarBase + "/", "logo.jpg"));
        }

        // An author's own uri may carry Windows separators; a URI base must not inherit them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CombineUri_JarBaseAndBackslashRelative_NormalizesSeparators()
        {
            Assert.AreEqual(JarBase + "/audio/track.ogg",
                ResourceUtils.CombineUri(JarBase, @"audio\track.ogg"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CombineUri_JarBaseAndDoubledSeparator_Collapses()
        {
            Assert.AreEqual(JarBase + "/audio/track.ogg",
                ResourceUtils.CombineUri(JarBase, "audio//track.ogg"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CombineUri_FilesystemBase_UsesPathCombine()
        {
            var basePath = Path.Combine("C:", "levels", "volcano");
            Assert.AreEqual(Path.Combine(basePath, "logo.jpg"),
                ResourceUtils.CombineUri(basePath, "logo.jpg"));
        }

        // The one that matters: Path.Combine silently returns "/music.mp3" here, so an authored uri
        // with a leading separator escapes the level folder - and would escape StreamingAssets too.
        [TestCase("/music.mp3")]
        [TestCase(@"\music.mp3")]
        [TestCase(@"C:\music.mp3")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CombineUri_RootedRelative_Refused(string relative)
        {
            Assert.IsNull(ResourceUtils.CombineUri(JarBase, relative));
        }

        [TestCase(null, "logo.jpg")]
        [TestCase("", "logo.jpg")]
        [TestCase(JarBase, null)]
        [TestCase(JarBase, "")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CombineUri_Empty_Refused(string basePath, string relative)
        {
            Assert.IsNull(ResourceUtils.CombineUri(basePath, relative));
        }
    }
}
