using System;
using System.Collections;
using System.IO;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // THE SWEEP IS WHAT THESE EXIST FOR, and it is the one thing here that fails silently and
    // permanently. Removing a level's protection writes level.json; leaving level.json.gpg beside it
    // means the probe finds the encrypted one first and asks forever for a passphrase the author has
    // just deleted - and the level they can still see in the browser never opens again. It is the
    // same failure DeleteOtherFormats was written for one layer down, where converting a level to
    // Bson left the json behind and every later edit went to a file nothing read.
    //
    // The other half is that NONE of the refusals throw. A wrong passphrase is a sentence shown to a
    // player, and an exception thrown across a loading screen is not one - so each of them is
    // asserted as a value coming back.
    public class ProtectedEnvelopeTests
    {
        private const string BaseName = "level";

        private static readonly char[] Passphrase = "пароль уровня".ToCharArray();
        private static readonly char[] WrongPassphrase = "not it".ToCharArray();

        private DirectoryInfo _tempDirectory;
        private FileLoaderService _fileLoader;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(
                Path.Combine(Path.GetTempPath(), "BH_ProtectedEnvelopeTests_" + Guid.NewGuid()));
            _tempDirectory.Create();
            _fileLoader = new FileLoaderService(new SerializationService());
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory.Exists)
                _tempDirectory.Delete(recursive: true);
        }

        private static ThemeData CreateDocument()
        {
            var theme = new ThemeData(ThemeId.NewGuid(), "Protected Theme");
            theme.Matrix[0] = new Color4Value(0.1f, 0.2f, 0.3f, 0.4f);
            return theme;
        }

        private bool Exists(string fileName) =>
            File.Exists(Path.Combine(_tempDirectory.FullName, fileName));

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator SaveThenLoadProtected_RoundTrips() => RoundTrip().ToCoroutine();

        private async UniTask RoundTrip()
        {
            var document = CreateDocument();

            await _fileLoader.SaveEnvelopeProtected(_tempDirectory, BaseName, document,
                SerializationType.Json, Passphrase);

            Assert.IsTrue(Exists("level.json.gpg"), "the encrypted twin should have been written");
            Assert.IsFalse(Exists("level.json"), "the plain document must not survive protection");

            var loaded = await _fileLoader.LoadEnvelopeProtected<ThemeData>(_tempDirectory, BaseName, Passphrase);

            Assert.AreEqual(ProtectedLoadResult.Ok, loaded.Result);
            Assert.IsTrue(loaded.WasProtected);
            Assert.AreEqual(SerializationType.Json, loaded.Format);
            Assert.IsTrue(document.Equals(loaded.Value));
        }

        // The failure this pins is the one that cannot be recovered from inside the game: the level
        // is visible in the browser, the author has removed its password, and every open asks for
        // the password again.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator RemovingProtection_DeletesTheEncryptedTwin() => Unprotect().ToCoroutine();

        private async UniTask Unprotect()
        {
            var document = CreateDocument();

            await _fileLoader.SaveEnvelopeProtected(_tempDirectory, BaseName, document,
                SerializationType.Json, Passphrase);
            await _fileLoader.SaveEnvelopeProtected(_tempDirectory, BaseName, document,
                SerializationType.Json, null);

            Assert.IsTrue(Exists("level.json"));
            Assert.IsFalse(Exists("level.json.gpg"), "the encrypted twin outlived the protection");

            var loaded = await _fileLoader.LoadEnvelopeProtected<ThemeData>(_tempDirectory, BaseName, null);

            Assert.AreEqual(ProtectedLoadResult.Ok, loaded.Result);
            Assert.IsFalse(loaded.WasProtected);
        }

        // Converting a protected level to the other format has to sweep BOTH of the twins it is not
        // writing, or the probe answers with whichever it happens to try first.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator ChangingFormat_LeavesOneFile() => ConvertProtected().ToCoroutine();

        private async UniTask ConvertProtected()
        {
            var document = CreateDocument();

            await _fileLoader.SaveEnvelopeProtected(_tempDirectory, BaseName, document,
                SerializationType.Json, Passphrase);
            await _fileLoader.SaveEnvelopeProtected(_tempDirectory, BaseName, document,
                SerializationType.Bson, Passphrase);

            Assert.IsTrue(Exists("level.bson.gpg"));
            Assert.IsFalse(Exists("level.json.gpg"));
            Assert.IsFalse(Exists("level.json"));
            Assert.IsFalse(Exists("level.bson"));

            var loaded = await _fileLoader.LoadEnvelopeProtected<ThemeData>(_tempDirectory, BaseName, Passphrase);
            Assert.AreEqual(SerializationType.Bson, loaded.Format);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Load_WithoutAPassphrase_AsksForOne() => Refusals().ToCoroutine();

        private async UniTask Refusals()
        {
            var document = CreateDocument();
            await _fileLoader.SaveEnvelopeProtected(_tempDirectory, BaseName, document,
                SerializationType.Json, Passphrase);

            var without = await _fileLoader.LoadEnvelopeProtected<ThemeData>(_tempDirectory, BaseName, null);
            var wrong = await _fileLoader.LoadEnvelopeProtected<ThemeData>(_tempDirectory, BaseName, WrongPassphrase);

            Assert.AreEqual(ProtectedLoadResult.PassphraseRequired, without.Result);
            Assert.IsTrue(without.WasProtected, "the caller has to know a passphrase would help");
            Assert.IsTrue(without.NeedsPassphrase);

            Assert.AreEqual(ProtectedLoadResult.WrongPassphrase, wrong.Result);
            Assert.IsTrue(wrong.NeedsPassphrase);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator Load_WithNothingThere_SaysNotFound() => Missing().ToCoroutine();

        private async UniTask Missing()
        {
            var loaded = await _fileLoader.LoadEnvelopeProtected<ThemeData>(_tempDirectory, BaseName, null);

            Assert.AreEqual(ProtectedLoadResult.NotFound, loaded.Result);
            Assert.IsFalse(loaded.NeedsPassphrase);
        }

        // Only something OUTSIDE this code can put both there - a restored backup, a hand-copied
        // folder, an unpacked export. Preferring the plain one would open a protected level without
        // asking, which is the single outcome the feature exists to prevent.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Load_WithBothPresent_PrefersTheProtectedOne() => BothPresent().ToCoroutine();

        private async UniTask BothPresent()
        {
            var document = CreateDocument();

            await _fileLoader.SaveEnvelopeProtected(_tempDirectory, BaseName, document,
                SerializationType.Json, Passphrase);

            // Put a stale plain file back by hand, exactly as an unpacked export would.
            File.WriteAllText(Path.Combine(_tempDirectory.FullName, "level.json"), "{}");

            var loaded = await _fileLoader.LoadEnvelopeProtected<ThemeData>(_tempDirectory, BaseName, null);

            Assert.AreEqual(ProtectedLoadResult.PassphraseRequired, loaded.Result);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator IsLevelProtected_AnswersFromOneProbe() => Probe().ToCoroutine();

        private async UniTask Probe()
        {
            Assert.IsFalse(PathUtils.IsLevelProtected(_tempDirectory));

            var document = CreateDocument();
            await _fileLoader.SaveEnvelopeProtected(_tempDirectory, FileNames.LevelFileBaseName, document,
                SerializationType.Json, Passphrase);

            Assert.IsTrue(PathUtils.IsLevelProtected(_tempDirectory));
            Assert.IsNotNull(PathUtils.FindProtectedDataFile(_tempDirectory, FileNames.LevelFileBaseName));

            // The plain probe must stay blind to it - that separation is what keeps the library
            // services, which share FindDataFile, out of this feature entirely.
            Assert.IsNull(PathUtils.FindDataFile(_tempDirectory, FileNames.LevelFileBaseName));
        }
    }
}
