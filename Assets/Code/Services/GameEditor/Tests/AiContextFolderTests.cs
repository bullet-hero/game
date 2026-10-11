using System;
using System.IO;
using BH.SDK.Agent;
using BH.SDK.Models;
using BH.Services.GameEditor.Agent;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class AiContextFolderTests
    {
        private string _level;

        [SetUp]
        public void SetUp()
        {
            _level = Path.Combine(Path.GetTempPath(), "bh-ai-context-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_level);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_level, true);

        private static string CodeOf(TestDelegate action) => Assert.Throws<AgentException>(action).Code;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheFirstWrite_CreatesTheFolderAndASharingManifest_TheSecondDoesNot()
        {
            Assert.IsFalse(AiContextFolder.Exists(_level));
            Assert.IsNull(AiContextFolder.ReadText(_level, FileNames.AiContextFile));

            var first = AiContextFolder.Write(_level, FileNames.AiContextFile, "# Brief\n\nshort\n");
            var second = AiContextFolder.Write(_level, "notes.md", "n");
            var again = AiContextFolder.Write(_level, FileNames.AiContextFile, "# Brief\n\nlonger\n");

            Assert.IsTrue(first.Created && first.FolderCreated);
            Assert.IsTrue(second.Created && !second.FolderCreated);
            Assert.IsFalse(again.Created || again.FolderCreated);
            Assert.AreEqual(true, AiContextFolder.ReadShare(_level));
            Assert.AreEqual("# Brief\n\nlonger\n", AiContextFolder.ReadText(_level, FileNames.AiContextFile));
            CollectionAssert.AreEqual(new[] { FileNames.AiContextFile, FileNames.AiManifestFile, "notes.md" },
                AiContextFolder.ListFiles(_level).ConvertAll(file => file.Key));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ARefusedWrite_LeavesNoFolderBehind()
        {
            Assert.AreEqual(AgentErrorCode.InvalidParams, CodeOf(() => AiContextFolder.Write(_level, "notes.md", " \n")));
            Assert.AreEqual(AgentErrorCode.InvalidParams, CodeOf(() => AiContextFolder.Write(_level, "Notes.md", "x")));
            Assert.AreEqual(AgentErrorCode.InvalidParams, CodeOf(() => AiContextFolder.Write(_level, "../x.md", "x")));
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AiContextFolder.Write(_level, "big.md", new string('a', AgentRules.MaxContextFileBytes + 1))));
            Assert.AreEqual(AgentErrorCode.Forbidden,
                CodeOf(() => AiContextFolder.Write(_level, FileNames.AiManifestFile, "{\"share\":false}")));

            Assert.IsFalse(AiContextFolder.Exists(_level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AWriteThatWouldOverfillTheFolder_IsRefused_AndRewritingAFileCountsItOnce()
        {
            var chunk = new string('a', AgentRules.MaxContextFolderBytes / 4 - 1024);
            for (var i = 0; i < 4; i++) AiContextFolder.Write(_level, $"part{i}.md", chunk);

            Assert.AreEqual(AgentErrorCode.Refused, CodeOf(() => AiContextFolder.Write(_level, "more.md", chunk)));
            Assert.DoesNotThrow(() => AiContextFolder.Write(_level, "part0.md", chunk + "b"));
            Assert.IsFalse(File.Exists(Path.Combine(AiContextFolder.DirectoryOf(_level), "more.md")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Share_IsNullWithoutAManifest_AndFollowsWhatIsWritten()
        {
            Directory.CreateDirectory(AiContextFolder.DirectoryOf(_level));
            Assert.IsNull(AiContextFolder.ReadShare(_level));

            AiContextFolder.WriteShare(_level, false);
            Assert.AreEqual(false, AiContextFolder.ReadShare(_level));

            AiContextFolder.WriteShare(_level, true);
            Assert.AreEqual(true, AiContextFolder.ReadShare(_level));

            File.WriteAllText(Path.Combine(AiContextFolder.DirectoryOf(_level), FileNames.AiManifestFile), "not json");
            Assert.IsNull(AiContextFolder.ReadShare(_level));
        }
    }
}
