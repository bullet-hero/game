using System.IO;
using System.Text.RegularExpressions;
using BH.Services.GameEditor.Views;
using BH.Services.Shared.Elements;
using BH.Services.Shared.Keybindings;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// The control-name to shortcut-id table TooltipRouter reads. Both halves of a row can rot
    /// silently - a renamed element, a retired shortcut - and the failure is a tooltip that quietly
    /// stops printing its shortcut, which nothing else would ever report.
    /// </summary>
    public class EditorTooltipShortcutsTests
    {
        private const string Markup = "Assets/UI Toolkit/UXML/Editor/EditorScreen.uxml";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryShortcutId_IsInTheCatalog()
        {
            foreach (var pair in EditorTooltipShortcuts.Map)
            {
                var found = false;
                foreach (var entry in ShortcutCatalog.Entries)
                {
                    if (entry.Id != pair.Value) continue;
                    found = true;
                    break;
                }

                Assert.IsTrue(found, $"'{pair.Key}' points at '{pair.Value}', which no longer exists");
            }
        }

        // READ FROM THE MARKUP rather than from a second list in here, for the reason the
        // localization locks are files-only: a copy of the names would have to be kept in step with
        // the very thing it is meant to check.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryElementName_ExistsInTheEditorMarkup()
        {
            Assert.IsTrue(File.Exists(Markup), $"'{Markup}' is missing");
            var markup = File.ReadAllText(Markup);

            foreach (var pair in EditorTooltipShortcuts.Map)
            {
                var pattern = "name=\"" + Regex.Escape(pair.Key) + "\"";
                Assert.IsTrue(Regex.IsMatch(markup, pattern),
                    $"no element is named '{pair.Key}' any more");
            }
        }

        // A name is the WHOLE key, so two rows under one name would mean the second silently wins.
        // Dictionary initialisers throw on a duplicate, which makes this a type-load check as much
        // as an assertion - it is here so the failure reads as what it is.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheRegistry_AnswersForEveryRowAndNothingElse()
        {
            var registry = new TooltipShortcutRegistry();
            registry.Register(EditorTooltipShortcuts.Map);

            foreach (var pair in EditorTooltipShortcuts.Map)
                Assert.AreEqual(pair.Value, registry.TryGetShortcutId(pair.Key));

            Assert.IsNull(registry.TryGetShortcutId("no-such-control"));
            Assert.IsNull(registry.TryGetShortcutId(null));

            registry.Clear();
            Assert.IsNull(registry.TryGetShortcutId("undo"));
        }
    }
}
