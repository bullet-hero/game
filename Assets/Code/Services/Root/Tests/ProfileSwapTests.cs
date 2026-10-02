using System;
using System.IO;
using BH.Services.Root.Services.ProfileTransfer;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    /// <summary> The one place a profile import touches the player's files: every move or none, and a
    /// swap a dead process left behind is finished or undone at the next boot. </summary>
    public class ProfileSwapTests
    {
        private string _root;
        private string _live;
        private string _staging;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bh-profile-swap-" + Guid.NewGuid().ToString("N"));
            _live = Path.Combine(_root, "profile");
            _staging = Path.Combine(_root, "profile", "profile-backups", "staging");
            Directory.CreateDirectory(_live);
            Directory.CreateDirectory(_staging);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }

        private string Live(string relative) => Path.Combine(_live, relative);
        private string Staged(string relative) => Path.Combine(_staging, "new", relative);

        private static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Apply_ReplacesFoldersAndFiles_AndLeavesNoStash()
        {
            Write(Live("levels/a/level.json"), "old a");
            Write(Live("settings.json"), "old settings");
            Write(Staged("levels/b/level.json"), "new b");
            Write(Staged("settings.json"), "new settings");

            ProfileSwap.Apply(new[]
            {
                new ProfileMove(Live("levels"), Staged("levels")),
                new ProfileMove(Live("settings.json"), Staged("settings.json")),
            }, _staging);

            Assert.IsFalse(Directory.Exists(Live("levels/a")));
            Assert.AreEqual("new b", File.ReadAllText(Live("levels/b/level.json")));
            Assert.AreEqual("new settings", File.ReadAllText(Live("settings.json")));
            Assert.IsFalse(Directory.Exists(Path.Combine(_staging, "old")));
            Assert.IsFalse(File.Exists(Path.Combine(_staging, "journal.txt")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Apply_PlacesAPathThatDidNotExist()
        {
            Write(Staged("reports/r.txt"), "report");

            ProfileSwap.Apply(new[] { new ProfileMove(Live("reports/r.txt"), Staged("reports/r.txt")) }, _staging);

            Assert.AreEqual("report", File.ReadAllText(Live("reports/r.txt")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Apply_ThatFailsHalfWay_PutsEverythingBack()
        {
            Write(Live("levels/a/level.json"), "old a");
            Write(Live("stats/statistics.json"), "old stats");
            Write(Staged("levels/b/level.json"), "new b");
            Write(Staged("stats/statistics.json"), "new stats");

            // The second move cannot be placed - its parent is a FILE - and the first has already
            // happened by then, so it has to be undone.
            Write(Live("settings.json"), "a file, not a folder");

            Assert.Catch<Exception>(() => ProfileSwap.Apply(new[]
            {
                new ProfileMove(Live("levels"), Staged("levels")),
                new ProfileMove(Live("settings.json/inner"), Staged("stats")),
            }, _staging));

            Assert.AreEqual("old a", File.ReadAllText(Live("levels/a/level.json")));
            Assert.IsFalse(Directory.Exists(Live("levels/b")));
            Assert.AreEqual("old stats", File.ReadAllText(Live("stats/statistics.json")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Recover_UndoesASwapThatNeverCommitted()
        {
            // What a process dying right after the first rename leaves: levels/ moved aside, the
            // replacement already in place, no commit line.
            Write(Live("levels/b/level.json"), "new b");
            Write(Path.Combine(_staging, "old", "0", "a", "level.json"), "old a");
            File.WriteAllText(Path.Combine(_staging, "journal.txt"),
                "M|" + Live("levels") + "|" + Path.Combine(_staging, "old", "0") + Environment.NewLine +
                "P|" + Live("levels") + Environment.NewLine);

            Assert.IsTrue(ProfileSwap.RecoverIfInterrupted(_staging));

            Assert.AreEqual("old a", File.ReadAllText(Live("levels/a/level.json")));
            Assert.IsFalse(Directory.Exists(Live("levels/b")));
            Assert.IsFalse(File.Exists(Path.Combine(_staging, "journal.txt")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Recover_FinishesASwapThatCommitted()
        {
            Write(Live("levels/b/level.json"), "new b");
            Write(Path.Combine(_staging, "old", "0", "a", "level.json"), "old a");
            File.WriteAllText(Path.Combine(_staging, "journal.txt"),
                "M|" + Live("levels") + "|" + Path.Combine(_staging, "old", "0") + Environment.NewLine +
                "P|" + Live("levels") + Environment.NewLine + "C" + Environment.NewLine);

            Assert.IsTrue(ProfileSwap.RecoverIfInterrupted(_staging));

            Assert.AreEqual("new b", File.ReadAllText(Live("levels/b/level.json")));
            Assert.IsFalse(Directory.Exists(Path.Combine(_staging, "old")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Recover_WithNoJournal_DoesNothing()
        {
            Assert.IsFalse(ProfileSwap.RecoverIfInterrupted(_staging));
        }
    }
}
