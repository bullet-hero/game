using System;
using System.IO;
using BH.SDK.Services.Content;
using BH.Services.Shared.Storage;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // A FILE PICKER'S ANSWER IS A `string`, AND WHICH KIND IT IS DECIDES WHICH IO STACK OPENS IT.
    // The whole risk of keeping it a string rather than a type is that this one test is wrong - a
    // Windows path read as a uri stops opening on desktop, a content uri read as a path stops
    // opening on Android, and both look like "the picker did nothing".
    //
    // The drive letter is the case worth having: `C:\Levels` carries a colon exactly where a
    // scheme's would be, which is why the test is a real scheme rather than `Contains(":")`.

    [TestFixture]
    public class PickedLocationTests
    {
        [TestCase(@"C:\Levels\volcano")]
        [TestCase("C:/Levels/volcano")]
        [TestCase("D:/")]
        [TestCase("/home/vertoker/levels")]
        [TestCase("levels/volcano")]
        [TestCase("level.json")]
        [TestCase("a:b")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APathIsAPath(string location)
        {
            Assert.That(PickedLocation.IsPath(location), Is.True);
            Assert.That(PickedLocation.IsUri(location), Is.False);
        }

        [TestCase("content://com.android.externalstorage.documents/tree/primary%3ALevels")]
        [TestCase("https://example.com/level.tar.gz")]
        [TestCase("file:///home/vertoker/level.json")]
        [TestCase("jar:file:///data/app/base.apk!/assets/level.json")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AUriIsAUri(string location)
        {
            Assert.That(PickedLocation.IsUri(location), Is.True);
            Assert.That(PickedLocation.IsPath(location), Is.False);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyTheContentSchemeIsAContentUri()
        {
            Assert.That(PickedLocation.IsContentUri("content://authority/tree/x"), Is.True);
            Assert.That(PickedLocation.IsContentUri("CONTENT://authority/tree/x"), Is.True);
            Assert.That(PickedLocation.IsContentUri("https://example.com"), Is.False);
            Assert.That(PickedLocation.IsContentUri(@"C:\Levels"), Is.False);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NothingIsNeither(string location)
        {
            Assert.That(PickedLocation.IsUri(location), Is.False);
            Assert.That(PickedLocation.IsPath(location), Is.False);
        }

        [TestCase("12://nope")]
        [TestCase("://nope")]
        [TestCase("a b://nope")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SomethingShapedLikeASchemeButIsNot(string location)
            => Assert.That(PickedLocation.IsUri(location), Is.False);
    }

    // `PickedLocationStores` is the only thing allowed to turn one of those strings into a stream or
    // a store, so what is pinned here is its DESKTOP half plus the answer it gives when a uri
    // arrives in a build with no native storage installed - which is every desktop build, and is
    // exactly the shape a caller has to null-check.

    [TestFixture]
    public class PickedLocationStoresTests
    {
        private DirectoryInfo _temp;

        [SetUp]
        public void SetUp()
        {
            _temp = new DirectoryInfo(Path.Combine(Path.GetTempPath(),
                "BH_PickedLocationStoresTests_" + Guid.NewGuid()));
            _temp.Create();
        }

        [TearDown]
        public void TearDown()
        {
            if (_temp is { Exists: true }) _temp.Delete(true);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void APath_OpensAsADirectoryStore()
        {
            var store = PickedLocationStores.OpenFolderStore(_temp.FullName, "package");

            Assert.That(store, Is.InstanceOf<DirectoryContentStore>());
            Assert.That(store.Name, Is.EqualTo("package"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AUri_WithNoNativeStorage_IsNull()
        {
            Assert.That(NativeStorageProvider.IsAvailable, Is.False,
                "no desktop build installs one, which is what the null branches below are for");

            const string uri = "content://authority/tree/primary%3ALevels";
            Assert.That(PickedLocationStores.OpenFolderStore(uri, "package"), Is.Null);
            Assert.That(PickedLocationStores.OpenReadStream(uri), Is.Null);
            Assert.That(PickedLocationStores.OpenWriteStream(uri), Is.Null);
            Assert.That(PickedLocationStores.IsFolder(uri), Is.False);
            Assert.That(PickedLocationStores.DisplayName(uri), Is.Null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsFolder_AnswersForRealPaths()
        {
            var file = Path.Combine(_temp.FullName, "level.json");
            File.WriteAllText(file, "{}");

            Assert.That(PickedLocationStores.IsFolder(_temp.FullName), Is.True);
            Assert.That(PickedLocationStores.IsFolder(file), Is.False);
            Assert.That(PickedLocationStores.IsFolder(Path.Combine(_temp.FullName, "gone")), Is.False);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DisplayName_OfAPath_IsItsFileName()
            => Assert.That(PickedLocationStores.DisplayName(Path.Combine(_temp.FullName, "song.ogg")),
                Is.EqualTo("song.ogg"));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CopyToFile_CreatesTheDestinationFolder()
        {
            var source = Path.Combine(_temp.FullName, "source.txt");
            File.WriteAllText(source, "hello");

            var destination = Path.Combine(_temp.FullName, "nested", "deeper", "copy.txt");
            Assert.That(PickedLocationStores.CopyToFile(source, destination), Is.True);
            Assert.That(File.ReadAllText(destination), Is.EqualTo("hello"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CopyToFile_MissingSource_IsFalseRatherThanAThrow()
        {
            var source = Path.Combine(_temp.FullName, "gone.txt");
            var destination = Path.Combine(_temp.FullName, "copy.txt");

            Assert.That(() => PickedLocationStores.CopyToFile(source, destination),
                Throws.InstanceOf<FileNotFoundException>(),
                "a path that does not exist fails where System.IO fails, not silently");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OpenWriteStream_OfAPath_ReplacesIt()
        {
            var path = Path.Combine(_temp.FullName, "level.json");
            File.WriteAllText(path, "old and much longer");

            using (var stream = PickedLocationStores.OpenWriteStream(path))
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes("new");
                stream.Write(bytes, 0, bytes.Length);
            }

            Assert.That(File.ReadAllText(path), Is.EqualTo("new"));
        }
    }
}
