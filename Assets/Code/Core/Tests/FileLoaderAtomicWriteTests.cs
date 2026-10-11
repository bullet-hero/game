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
    // Every write goes through one primitive: no buffer left behind, an orphan swept not read, the old
    // document intact after a failure. A crash and File.Replace on a phone stay manual. FILE_IO.md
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

        // An orphan is garbage, never a recovery source; the next READ sweeps it, so assert the read works.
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

        // settings.json takes the same primitive; its text is UTF-8 with NO BOM.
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

        // The fallback commit cut after its first rename: no document, the old one aside, and the new one
        // complete under the same tag. The read finishes the commit instead of sweeping the new version.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator LoadEnvelope_FinishesACommitCutBetweenItsRenames() => FinishesCommit().ToCoroutine();

        private async UniTask FinishesCommit()
        {
            var older = Theme("Older");
            var newer = Theme("Newer");
            var document = await WriteAndTake(older);
            File.Move(document, document + ".deadbeef.old");
            File.Move(await WriteAndTake(newer), document + ".deadbeef.tmp");

            var (loaded, _) = await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, BaseName);

            Assert.IsNotNull(loaded, "The complete new version was swept instead of committed.");
            Assert.AreEqual(newer.ThemeId, loaded.ThemeId);
            CollectionAssert.IsEmpty(Leftovers());
        }

        // The same cut with the temporary gone: the aside is the last committed version and goes back.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator LoadEnvelope_RestoresAnAsideWithNoTemporary() => RestoresAside().ToCoroutine();

        private async UniTask RestoresAside()
        {
            var older = Theme("Older");
            var document = await WriteAndTake(older);
            File.Move(document, document + ".deadbeef.old");

            var (loaded, _) = await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, BaseName);

            Assert.IsNotNull(loaded);
            Assert.AreEqual(older.ThemeId, loaded.ThemeId);
            CollectionAssert.IsEmpty(Leftovers());
        }

        // An aside beside a document is a finished commit that missed its last delete: dropped, document kept.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator LoadEnvelope_DropsAStaleAside() => DropsStaleAside().ToCoroutine();

        private async UniTask DropsStaleAside()
        {
            var current = Theme("Current");
            var document = await WriteAndTake(current);
            File.WriteAllText(document + ".deadbeef.old", "the version before");

            var (loaded, _) = await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, BaseName);

            Assert.AreEqual(current.ThemeId, loaded.ThemeId);
            CollectionAssert.IsEmpty(Leftovers());
        }

        // Writes a theme through the real save and hands back the document's path.
        private async UniTask<string> WriteAndTake(ThemeData theme)
        {
            await _fileLoader.SaveEnvelope(_tempDirectory, BaseName, theme, SerializationType.Json);
            return Path.Combine(_tempDirectory.FullName, BaseName + SerializationType.Json.ToFileExtension());
        }

        private string[] Leftovers() => Directory
            .GetFiles(_tempDirectory.FullName)
            .Where(path => path.EndsWith(".tmp", StringComparison.Ordinal)
                           || path.EndsWith(".old", StringComparison.Ordinal))
            .ToArray();

        private static ThemeData Theme(string name = "Test Theme") => new(ThemeId.NewGuid(), name);

        private string[] Temporaries() => Directory
            .GetFiles(_tempDirectory.FullName, "*.tmp", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".tmp", StringComparison.Ordinal))
            .ToArray();
    }
}
