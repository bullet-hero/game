using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BH.Specifics.Shared.Storage;
using NUnit.Framework;

namespace BH.Specifics.Shared.Tests
{
    // THE `IContentStore` CONTRACT, asked of the Storage Access Framework implementation with no
    // device anywhere. What is pinned is not "does SAF work" - that is the device's business - but
    // that this store behaves like the two the SDK already ships, since every level-package pipeline
    // above it is written against the interface and not against a directory.
    //
    // The cases follow `DirectoryContentStore`'s own documented behaviour one for one: a listing is
    // ordinal-sorted and drops what it cannot address, a read of a missing blob throws
    // `FileNotFoundException`, a write creates the folders it needs, and a delete of nothing is not
    // an error. Where the two differ - commit-on-dispose - that difference gets its own case.
    //
    // EVERY TEST THAT NEEDS A VALUE IS `async Task` AND AWAITS. Blocking on the result instead is
    // what `AsyncDisciplineTests` refuses, and it is right to: an EditMode test runs on the thread
    // Unity posts continuations to, so a blocking wait freezes the Editor at zero CPU with no way
    // out but Task Manager. The refusals below are the exception and are deliberately NOT awaited -
    // `ContentPath.Require` throws before the `ValueTask` is ever built, so they are synchronous
    // throws, and awaiting one would only obscure that.

    [TestFixture]
    public class SafContentStoreTests
    {
        private FakeSafNative _native;
        private DirectoryInfo _temp;
        private SafContentStore _store;

        [SetUp]
        public void SetUp()
        {
            _native = new FakeSafNative();
            _temp = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "BH_SafContentStoreTests_" + Guid.NewGuid()));
            _temp.Create();
            _store = new SafContentStore(_native, _native.RootUri, _temp.FullName, "package");
        }

        [TearDown]
        public void TearDown()
        {
            if (_temp is { Exists: true }) _temp.Delete(true);
        }

        private static CancellationToken None => CancellationToken.None;

        private static string Text(Stream stream)
        {
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        #region Listing

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task ListAsync_WalksTheWholeTree_OrdinalSorted()
        {
            _native.Seed("level.json", "{}");
            _native.Seed("images/b.png", "b");
            _native.Seed("images/a.png", "a");
            _native.Seed("audio/song.ogg", "o");

            var listed = await _store.ListAsync(string.Empty, None);

            Assert.That(listed, Is.EqualTo(new[]
            {
                "audio/song.ogg", "images/a.png", "images/b.png", "level.json"
            }), "a listing is ordinal-sorted so two listings of the same content agree");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task ListAsync_HonoursPrefix_OnSegmentBoundaries()
        {
            _native.Seed("images/a.png", "a");
            _native.Seed("images-backup/b.png", "b");

            var listed = await _store.ListAsync("images", None);

            Assert.That(listed, Is.EqualTo(new[] { "images/a.png" }),
                "'images' must not match 'images-backup'");
        }

        // A document provider reports whatever display name the file system gave it, and a level
        // folder that came from another OS can genuinely hold one no store path may contain. Listing
        // it would hand the caller a path that fails at every other method on this interface.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task ListAsync_SkipsNamesNoStorePathCanHold()
        {
            _native.Seed("level.json", "{}");
            _native.SeedRawName(_native.RootUri, "bad" + (char)1 + "name", "x"); // a control character
            _native.SeedRawName(_native.RootUri, "a\\b", "y");                   // a backslash

            var listed = await _store.ListAsync(string.Empty, None);

            Assert.That(listed, Is.EqualTo(new[] { "level.json" }));
        }

        #endregion

        #region Reading

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task OpenReadAsync_ReturnsTheDocumentsBytes()
        {
            _native.Seed("images/logo.png", "hello");

            using var stream = await _store.OpenReadAsync("images/logo.png", None);

            Assert.That(Text(stream), Is.EqualTo("hello"));
        }

        // `LevelPackageReader.ReadAsync(Stream)` refuses a stream it cannot seek, and a content
        // provider's own stream is forward-only - staging through a file is what buys this, so it is
        // worth asserting rather than assuming.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task OpenReadAsync_HandsBackASeekableStream()
        {
            _native.Seed("level.json", "{}");

            using var stream = await _store.OpenReadAsync("level.json", None);

            Assert.That(stream.CanSeek, Is.True);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OpenReadAsync_Missing_Throws()
            => Assert.That(() => { _ = _store.OpenReadAsync("nope.json", None); },
                Throws.InstanceOf<FileNotFoundException>());

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetLengthAsync_Missing_Throws()
            => Assert.That(() => { _ = _store.GetLengthAsync("nope.json", None); },
                Throws.InstanceOf<FileNotFoundException>());

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task GetLengthAsync_ReturnsTheByteCount()
        {
            _native.Seed("level.json", "12345");

            Assert.That(await _store.GetLengthAsync("level.json", None), Is.EqualTo(5));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task ExistsAsync_AnswersBothWays()
        {
            _native.Seed("level.json", "{}");

            Assert.That(await _store.ExistsAsync("level.json", None), Is.True);
            Assert.That(await _store.ExistsAsync("other.json", None), Is.False);
        }

        #endregion

        #region Writing

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task OpenWriteAsync_CommitsOnDispose_AndNotBefore()
        {
            var stream = await _store.OpenWriteAsync("level.json", None);
            var bytes = Encoding.UTF8.GetBytes("{\"a\":1}");
            stream.Write(bytes, 0, bytes.Length);

            Assert.That(_native.BytesAt("level.json"), Is.Empty,
                "the blob is only complete once the stream is disposed");

            stream.Dispose();

            Assert.That(Encoding.UTF8.GetString(_native.BytesAt("level.json")), Is.EqualTo("{\"a\":1}"));
        }

        // A second `Dispose` is ordinary - a `using` inside a method that also disposes explicitly,
        // a finalizer path - and a second commit would push the whole file across JNI again.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task OpenWriteAsync_CommitsExactlyOnce()
        {
            var stream = await _store.OpenWriteAsync("level.json", None);
            stream.WriteByte(1);
            stream.Dispose();
            stream.Dispose();

            Assert.That(_native.WriteCount, Is.EqualTo(1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task OpenWriteAsync_CreatesTheFoldersItNeeds()
        {
            using (var stream = await _store.OpenWriteAsync("a/b/c.png", None))
                stream.WriteByte(7);

            Assert.That(_native.BytesAt("a/b/c.png"), Is.EqualTo(new byte[] { 7 }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task OpenWriteAsync_ReplacesWhatWasThere()
        {
            _native.Seed("level.json", "old and much longer");

            using (var stream = await _store.OpenWriteAsync("level.json", None))
            {
                var bytes = Encoding.UTF8.GetBytes("new");
                stream.Write(bytes, 0, bytes.Length);
            }

            Assert.That(Encoding.UTF8.GetString(_native.BytesAt("level.json")), Is.EqualTo("new"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task OpenWriteAsync_ThenList_SeesTheNewBlob()
        {
            using (var stream = await _store.OpenWriteAsync("nested/level.json", None))
                stream.WriteByte(1);

            var listed = await _store.ListAsync(string.Empty, None);
            Assert.That(listed.Single(), Is.EqualTo("nested/level.json"));
        }

        // Writing many files into one folder is what an export does, and every uri lookup is an IPC
        // round trip to a document provider - so a folder is resolved once and remembered.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task OpenWriteAsync_ReusesAFolderItAlreadyCreated()
        {
            using (var first = await _store.OpenWriteAsync("images/a.png", None)) first.WriteByte(1);
            using (var second = await _store.OpenWriteAsync("images/b.png", None)) second.WriteByte(2);

            var listed = await _store.ListAsync("images", None);
            Assert.That(listed, Is.EqualTo(new[] { "images/a.png", "images/b.png" }));
        }

        #endregion

        #region Deleting and refusing

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DeleteAsync_MissingBlob_IsNotAnError()
            => Assert.That(() => { _ = _store.DeleteAsync("nope.json", None); }, Throws.Nothing);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public async Task DeleteAsync_RemovesIt()
        {
            _native.Seed("level.json", "{}");
            await _store.DeleteAsync("level.json", None);

            Assert.That(await _store.ExistsAsync("level.json", None), Is.False);
        }

        // `ContentPath` refuses rather than repairs, and the refusal has to reach the caller from
        // here exactly as it does from `DirectoryContentStore` - a store that quietly accepted "../"
        // would be the one place the rooted-by-construction guarantee leaks.
        [TestCase("")]
        [TestCase("/rooted.json")]
        [TestCase("a/../b.json")]
        [TestCase("a//b.json")]
        [TestCase("folder/")]
        [TestCase("C:file.json")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryMethod_RefusesAnIllegalStorePath(string path)
        {
            Assert.That(() => { _ = _store.ExistsAsync(path, None); }, Throws.InstanceOf<ArgumentException>());
            Assert.That(() => { _ = _store.OpenReadAsync(path, None); }, Throws.InstanceOf<ArgumentException>());
            Assert.That(() => { _ = _store.OpenWriteAsync(path, None); }, Throws.InstanceOf<ArgumentException>());
            Assert.That(() => { _ = _store.DeleteAsync(path, None); }, Throws.InstanceOf<ArgumentException>());
            Assert.That(() => { _ = _store.GetLengthAsync(path, None); }, Throws.InstanceOf<ArgumentException>());
        }

        #endregion

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Name_FallsBackToTheFoldersOwnDisplayName()
        {
            var unnamed = new SafContentStore(_native, _native.RootUri, _temp.FullName);
            Assert.That(unnamed.Name, Is.EqualTo("root"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ARootAndATempFolderAreRequired()
        {
            Assert.That(() => new SafContentStore(null, "content://x", _temp.FullName),
                Throws.InstanceOf<ArgumentNullException>());
            Assert.That(() => new SafContentStore(_native, null, _temp.FullName),
                Throws.InstanceOf<ArgumentNullException>());
            Assert.That(() => new SafContentStore(_native, "content://x", null),
                Throws.InstanceOf<ArgumentNullException>());
        }
    }
}
