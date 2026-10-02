using System;
using System.IO;
using System.Text;
using BH.Services.Root.Services.ProfileTransfer;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    /// <summary> Exactly one profile backup exists at a time, and a failed write never costs the
    /// previous one. </summary>
    public class ProfileBackupStoreTests
    {
        private string _root;
        private ProfileBackupStore _store;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bh-profile-backup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _store = new ProfileBackupStore(new ProfilePaths(_root));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }

        private void WriteBackup(string text)
        {
            using (var stream = _store.OpenPending())
            {
                var bytes = Encoding.UTF8.GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
            }

            _store.Commit();
        }

        private string ReadBackup()
        {
            using var reader = new StreamReader(_store.OpenRead());
            return reader.ReadToEnd();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ASecondBackup_ReplacesTheFirst()
        {
            WriteBackup("first");
            WriteBackup("second");

            Assert.AreEqual("second", ReadBackup());
            Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(_store.Path)).Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AFailedBackup_LeavesThePreviousOne()
        {
            WriteBackup("first");

            using (var stream = _store.OpenPending())
                stream.WriteByte(1);
            _store.DiscardPending();

            Assert.AreEqual("first", ReadBackup());
            Assert.IsFalse(File.Exists(_store.PendingPath));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Info_DescribesTheBackup_AndDeleteRemovesIt()
        {
            Assert.IsNull(_store.Info);

            WriteBackup("12345");
            Assert.AreEqual(5, _store.Info.Value.Bytes);

            _store.Delete();
            Assert.IsFalse(_store.Exists);
            Assert.IsNull(_store.Info);
        }
    }
}
