using System;
using System.IO;
using BH.SDK.Agent;
using BH.Services.GameEditor.Agent;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class AgentResourceImportTests
    {
        private string _root;
        private string _level;
        private string _source;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bh-import-" + Guid.NewGuid().ToString("N"));
            _level = Path.Combine(_root, "level");
            _source = Path.Combine(_root, "source");
            Directory.CreateDirectory(_level);
            Directory.CreateDirectory(_source);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        private string File(string directory, string name)
        {
            var path = Path.Combine(directory, name);
            System.IO.File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            return path;
        }

        private static string CodeOf(TestDelegate action)
            => Assert.Throws<AgentException>(action).Code;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AFileOfTheRightKind_PassesTheChecks()
        {
            Assert.DoesNotThrow(() => AgentResourceImport.Check("texture", File(_source, "a.PNG"), _level));
            Assert.DoesNotThrow(() => AgentResourceImport.Check("font", File(_source, "a.otf"), _level));
            Assert.DoesNotThrow(() => AgentResourceImport.Check("audio", File(_source, "a.ogg"), _level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AWrongExtensionForTheKind_IsInvalidParams()
        {
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AgentResourceImport.Check("audio", File(_source, "a.png"), _level)));
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AgentResourceImport.Check("texture", File(_source, "a.txt"), _level)));
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AgentResourceImport.Check("font", File(_source, "noextension"), _level)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AMissingFile_AnUnknownKind_OrARelativePath_IsInvalidParams()
        {
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AgentResourceImport.Check("texture", Path.Combine(_source, "gone.png"), _level)));
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AgentResourceImport.Check("video", File(_source, "a.png"), _level)));
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AgentResourceImport.Check("texture", "a.png", _level)));
            Assert.AreEqual(AgentErrorCode.InvalidParams,
                CodeOf(() => AgentResourceImport.Check("texture", null, _level)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ADestinationNameAlreadyTaken_IsForbidden_NotRenamed()
        {
            var source = File(_source, "ring.png");
            File(_level, "ring.png");

            Assert.AreEqual(AgentErrorCode.Forbidden,
                CodeOf(() => AgentResourceImport.Check("texture", source, _level)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AFileAlreadyInsideTheLevelFolder_NeedsNoCopyAndIsNotForbidden()
        {
            var inside = File(_level, "ring.png");

            Assert.DoesNotThrow(() => AgentResourceImport.Check("texture", inside, _level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ALevelWithNoFolder_IsForbidden()
        {
            var source = File(_source, "ring.png");

            Assert.AreEqual(AgentErrorCode.Forbidden,
                CodeOf(() => AgentResourceImport.Check("texture", source, Path.Combine(_root, "none"))));
            Assert.AreEqual(AgentErrorCode.Forbidden,
                CodeOf(() => AgentResourceImport.Check("texture", source, null)));
        }
    }
}
