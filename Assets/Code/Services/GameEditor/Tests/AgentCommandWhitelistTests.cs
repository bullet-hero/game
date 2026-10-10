using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Models.Search;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class AgentCommandWhitelistTests
    {
        // The nested Category class is a set of localization keys, not commands.
        private static List<string> CommandIds() => typeof(EditorCommandIds)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue())
            .ToList();

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryCommandId_IsAllowedOrExcluded_ExactlyOnce()
        {
            foreach (var id in CommandIds())
            {
                var allowed = AgentCommandWhitelist.Allowed.ContainsKey(id);
                var excluded = AgentCommandWhitelist.Excluded.ContainsKey(id);
                Assert.That(allowed ^ excluded, Is.True,
                    $"{id} must be in exactly one of AgentCommandWhitelist.Allowed and .Excluded");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NothingIsListed_ThatIsNotACommandId()
        {
            var known = CommandIds();
            foreach (var id in AgentCommandWhitelist.Allowed.Keys.Concat(AgentCommandWhitelist.Excluded.Keys))
                Assert.That(known, Does.Contain(id), $"{id} is listed but is not an EditorCommandIds constant");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryEntry_CarriesAReason()
        {
            foreach (var pair in AgentCommandWhitelist.Allowed.Concat(AgentCommandWhitelist.Excluded))
                Assert.That(pair.Value, Is.Not.Empty, pair.Key);
        }

        [TestCase(nameof(EditorCommandIds.Save))]
        [TestCase(nameof(EditorCommandIds.ExportVideo))]
        [TestCase(nameof(EditorCommandIds.OpenSettings))]
        [TestCase(nameof(EditorCommandIds.OpenEditorSettings))]
        [TestCase(nameof(EditorCommandIds.OpenConsole))]
        [TestCase(nameof(EditorCommandIds.DeleteSelection))]
        [TestCase(nameof(EditorCommandIds.Paste))]
        [TestCase(nameof(EditorCommandIds.Copy))]
        [TestCase(nameof(EditorCommandIds.OpenClipboard))]
        [TestCase(nameof(EditorCommandIds.ToggleLeftPanel))]
        [TestCase(nameof(EditorCommandIds.ToggleMute))]
        [TestCase(nameof(EditorCommandIds.ViewportGrid))]
        [TestCase(nameof(EditorCommandIds.GizmoPosition))]
        [TestCase(nameof(EditorCommandIds.GizmoMagnet))]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheAuthorsOwnCommands_AreExcluded(string constant)
        {
            var id = (string)typeof(EditorCommandIds).GetField(constant).GetRawConstantValue();

            Assert.That(AgentCommandWhitelist.IsAllowed(id), Is.False);
            Assert.That(AgentCommandWhitelist.ReasonExcluded(id), Is.Not.Null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnUnknownId_IsNeitherAllowedNorExcluded()
        {
            Assert.That(AgentCommandWhitelist.IsAllowed("cmd_editor_nope"), Is.False);
            Assert.That(AgentCommandWhitelist.ReasonExcluded("cmd_editor_nope"), Is.Null);
            Assert.That(AgentCommandWhitelist.IsAllowed(null), Is.False);
        }
    }
}
