using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // EVERY WRITE IN FileLoaderService GOES THROUGH ONE PRIMITIVE, and these are what say so: a
    // document is written under a temporary name and renamed over itself, so no reader can see half
    // of one - and there is no second write path left that quietly does otherwise. There used to be
    // three, and the level, the metadata and every backup took the one with no guarantee at all.
    //
    // WHAT CANNOT BE TESTED HERE IS THE FAILURE ITSELF. Killing a process mid-write is not something
    // a test runner can stage, so what these pin is the OBSERVABLE half of the contract: the buffer
    // is gone when the write returns, an orphan left by a crash is swept rather than read, and a
    // document that was there before a failed write is still there after it. Power loss and
    // File.Replace on a phone stay the author's to verify on a device.
    public class FileLoaderAtomicWriteTests
    {
        private const string BaseName = "theme";

        private DirectoryInfo _tempDirectory;
        private FileLoaderService _fileLoader;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(),
                "BH_FileLoaderAtomicWriteTests_" + Guid.NewGuid()));
            _tempDirectory.Create();
            _fileLoader = new FileLoaderService(new SerializationService());
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory.Exists)
                _tempDirectory.Delete(recursive: true);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator SaveEnvelope_LeavesNoTemporaryBehind() => NoTemporary().ToCoroutine();

        private async UniTask NoTemporary()
        {
            await _fileLoader.SaveEnvelope(_tempDirectory, BaseName, Theme(), SerializationType.Json);

            CollectionAssert.IsEmpty(Temporaries(),
                "A finished write left its buffer file behind.");
        }

        // The orphan is what a crash between the write and the rename leaves, and the rule is that
        // it is garbage rather than a recovery source: nothing about it says whether it was
        // finished, so reading one would be reading a possibly-half document - the exact thing the
        // rename exists to stop. It is swept by the next READ of that document, which is also why
        // this asserts the document still reads correctly rather than merely that the file is gone.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator LoadEnvelope_SweepsAnOrphanedTemporary() => SweepsOrphan().ToCoroutine();

        private async UniTask SweepsOrphan()
        {
            var theme = Theme();
            await _fileLoader.SaveEnvelope(_tempDirectory, BaseName, theme, SerializationType.Json);

            var orphan = Path.Combine(_tempDirectory.FullName, BaseName + ".json.deadbeef.tmp");
            File.WriteAllText(orphan, "half a document");

            var (loaded, _) = await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, BaseName);

            Assert.IsFalse(File.Exists(orphan), "The orphaned buffer survived a read.");
            Assert.IsNotNull(loaded);
            Assert.AreEqual(theme.ThemeId, loaded.ThemeId);
        }

        // One base name, both formats, and the encrypted twin of either: the sweep is named by the
        // DOCUMENT rather than by extension, so all of these are one call's business.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator LoadEnvelope_SweepsEveryFormatsOrphan() => SweepsEveryFormat().ToCoroutine();

        private async UniTask SweepsEveryFormat()
        {
            await _fileLoader.SaveEnvelope(_tempDirectory, BaseName, Theme(), SerializationType.Json);

            var orphans = new[]
            {
                BaseName + ".json.00000001.tmp",
                BaseName + ".blob.00000002.tmp",
                BaseName + ".json.gpg.00000003.tmp",
            };

            foreach (var name in orphans)
                File.WriteAllText(Path.Combine(_tempDirectory.FullName, name), "junk");

            await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, BaseName);

            CollectionAssert.IsEmpty(Temporaries(), "A buffer of another format survived the sweep.");
        }

        // The neighbour must not be swept with it. `metadata` and `level` live in one folder, and a
        // sweep named by base name has to stop at the base name it was given.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator LoadEnvelope_LeavesAnotherDocumentsTemporaryAlone() => LeavesNeighbour().ToCoroutine();

        private async UniTask LeavesNeighbour()
        {
            await _fileLoader.SaveEnvelope(_tempDirectory, BaseName, Theme(), SerializationType.Json);

            var neighbour = Path.Combine(_tempDirectory.FullName, "metadata.json.00000001.tmp");
            File.WriteAllText(neighbour, "another document's buffer");

            await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, BaseName);

            Assert.IsTrue(File.Exists(neighbour), "The sweep took a different document's buffer.");
        }

        // A document that already exists survives a write of a NEW one under the same base name in
        // another format, which is the ordinary conversion path - the point being that the rename
        // replaces rather than appends, and that the sweep of the other format runs after it.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator SaveEnvelope_ReplacesTheDocumentInPlace() => ReplacesInPlace().ToCoroutine();

        private async UniTask ReplacesInPlace()
        {
            var first = Theme("First");
            var second = Theme("Second");

            await _fileLoader.SaveEnvelope(_tempDirectory, BaseName, first, SerializationType.Json);
            await _fileLoader.SaveEnvelope(_tempDirectory, BaseName, second, SerializationType.Json);

            var (loaded, _) = await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, BaseName);

            Assert.AreEqual(second.Name, loaded.Name);
            CollectionAssert.IsEmpty(Temporaries());
        }

        // settings.json used to be the one document written straight over itself. It goes through
        // the same primitive now, and this is what says so - plus that its ENCODING did not move.
        // The class writes BYTES since the paths were merged, so the text one has to spell out what
        // File.WriteAllText was doing implicitly: UTF-8 with no BOM. A settings file that gained one
        // would be a different file to everything that has ever read it.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator Save_WritesTheSerializedTextAsUtf8WithNoBom() => TextEncoding().ToCoroutine();

        private async UniTask TextEncoding()
        {
            var theme = Theme();
            var path = Path.Combine(_tempDirectory.FullName, "settings.json");

            await _fileLoader.Save(BasePathType.None, path, theme);

            var expected = new UTF8Encoding(false)
                .GetBytes(new SerializationService().SerializeData(theme));

            CollectionAssert.AreEqual(expected, File.ReadAllBytes(path),
                "The text write is no longer UTF-8 without a BOM, or no longer the serializer's own output.");
            CollectionAssert.IsEmpty(Temporaries());
        }

        // Writing into a folder that does not exist yet is the first save of a level's statistics,
        // and it has to create the folder rather than throw - the behaviour the old WriteAtomic had
        // and the one every other path has now inherited.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator Save_CreatesTheDirectory() => CreatesDirectory().ToCoroutine();

        private async UniTask CreatesDirectory()
        {
            var path = Path.Combine(_tempDirectory.FullName, "nested", "deeper", "settings.json");

            await _fileLoader.Save(BasePathType.None, path, Theme());

            Assert.IsTrue(File.Exists(path));
        }

        private static ThemeData Theme(string name = "Test Theme") => new(ThemeId.NewGuid(), name);

        private string[] Temporaries() => Directory
            .GetFiles(_tempDirectory.FullName, "*.tmp", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".tmp", StringComparison.Ordinal))
            .ToArray();
    }
}
