using System.Collections.Generic;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using NUnit.Framework;
using UnityEngine.TestTools;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.UI;
using BH.Services.GameEditor.Utils;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// EditorCommandRegistry and the ContextMenuItem bridge onto it. What is worth pinning is the
    /// behaviour under mistakes - a duplicate id, an unknown id, an unavailable command - because the
    /// registry is filled imperatively at screen start-up and every one of those is a wiring error
    /// that must be loud rather than silent.
    /// </summary>
    public class EditorCommandRegistryTests
    {
        private const string Id = "cmd_test_thing";

        // A COMMAND'S ID IS ITS LOCALIZATION KEY, and the label passed at registration is only the
        // English fallback - so the text is resolved where it is DRAWN rather than frozen when the
        // screen came up. Registering the translated string instead would have frozen it at the
        // language the editor happened to open in; leaving it unresolved is what had every add menu
        // and the whole command palette reading in English beside a table that already carried the
        // Russian.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLabel_TakesTheEntryForItsOwnId()
        {
            var text = new FakeLocalizedText();
            text.Set(Id, "Штука");
            var registry = new EditorCommandRegistry(null, text);
            registry.Register(Id, "Thing", () => { });

            Assert.IsTrue(registry.TryGet(Id, out var command));
            Assert.AreEqual("Штука", registry.GetLabel(command));
            Assert.AreEqual("Штука", registry.GetLabel(Id));
        }

        // The English the caller passed, never the key itself: this text is a button on three
        // surfaces, and "cmd_editor_add-rect" on one of them is worse than an untranslated word.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLabel_WithNoEntry_FallsBackToTheRegisteredText()
        {
            var registry = new EditorCommandRegistry(null, new FakeLocalizedText());
            registry.Register(Id, "Thing", () => { });

            Assert.IsTrue(registry.TryGet(Id, out var command));
            Assert.AreEqual("Thing", registry.GetLabel(command));
        }

        // A command with a label PROVIDER formats its own text out of live state (Select (3)) and
        // owns the wording completely - a table entry for it would be a second, staler answer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLabel_ACommandThatNamesItself_IsNotTranslated()
        {
            var text = new FakeLocalizedText();
            text.Set(Id, "Штука");
            var registry = new EditorCommandRegistry(null, text);
            registry.Register(new EditorCommand(Id, null, () => { }, labelProvider: () => "Select (3)"));

            Assert.IsTrue(registry.TryGet(Id, out var command));
            Assert.AreEqual("Select (3)", registry.GetLabel(command));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Register_ThenExecute_RunsTheAction()
        {
            var registry = new EditorCommandRegistry();
            var ran = 0;
            registry.Register(Id, "Thing", () => ran++);

            Assert.IsTrue(registry.Execute(Id));
            Assert.AreEqual(1, ran);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Register_KeepsRegistrationOrder()
        {
            var registry = new EditorCommandRegistry();
            registry.Register("a", "A", () => { });
            registry.Register("b", "B", () => { });

            Assert.AreEqual(2, registry.All.Count);
            Assert.AreEqual("a", registry.All[0].Id);
            Assert.AreEqual("b", registry.All[1].Id);
        }

        // The second registration is refused rather than merged: the palette would show one and the
        // toolbar would run the other, decided by registration order.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Register_DuplicateId_KeepsTheFirstAndReports()
        {
            var registry = new EditorCommandRegistry();
            var first = 0;
            var second = 0;

            registry.Register(Id, "First", () => first++);
            LogAssert.ignoreFailingMessages = true;
            registry.Register(Id, "Second", () => second++);
            LogAssert.ignoreFailingMessages = false;

            registry.Execute(Id);

            Assert.AreEqual(1, first);
            Assert.AreEqual(0, second);
            Assert.AreEqual(1, registry.All.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Register_WithoutAnAction_IsRefused()
        {
            var registry = new EditorCommandRegistry();

            LogAssert.ignoreFailingMessages = true;
            registry.Register(Id, "Thing", null);
            LogAssert.ignoreFailingMessages = false;

            Assert.AreEqual(0, registry.All.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Execute_UnavailableCommand_RunsNothing()
        {
            var registry = new EditorCommandRegistry();
            var ran = 0;
            registry.Register(Id, "Thing", () => ran++, canExecute: () => false);

            Assert.IsFalse(registry.Execute(Id));
            Assert.AreEqual(0, ran);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Execute_UnknownId_ReportsAndDoesNothing()
        {
            var registry = new EditorCommandRegistry();

            LogAssert.ignoreFailingMessages = true;
            Assert.IsFalse(registry.Execute("cmd_test_missing"));
            LogAssert.ignoreFailingMessages = false;
        }

        // The label is a Func for exactly this: the selection control reads "Select (3)" or
        // "No Selection" and must say the same thing wherever it is shown.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Label_FollowsItsProvider()
        {
            var count = 0;
            var command = new EditorCommand(Id, null, () => { }, labelProvider: () => $"Select ({count})");

            Assert.AreEqual("Select (0)", command.Label);
            count = 3;
            Assert.AreEqual("Select (3)", command.Label);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OfCommand_SnapshotsLabelShortcutAndAvailability()
        {
            var registry = new EditorCommandRegistry();
            var available = false;
            registry.Register(Id, "Thing", () => { }, shortcutId: ShortcutId.EditorCopy,
                canExecute: () => available);

            var disabled = EditorContextMenuItems.OfCommand(registry, Id);
            Assert.AreEqual("Thing", disabled.Label);
            Assert.IsFalse(disabled.Enabled);

            // The printed key resolves through the registry's KeybindingsService, which an EditMode
            // registry has none of - so the ID is what the snapshot has to carry, and it prints as
            // nothing here. What it prints WITH a service is ShortcutFormatter's own test.
            Assert.IsTrue(registry.TryGet(Id, out var command));
            Assert.AreEqual(ShortcutId.EditorCopy, command.ShortcutId);
            Assert.IsEmpty(disabled.Shortcut);

            available = true;
            var enabled = EditorContextMenuItems.OfCommand(registry, Id);
            Assert.IsTrue(enabled.Enabled, "a menu is rebuilt per opening, so it re-reads the state");
        }

        // A missing entry is the hardest wiring mistake to notice, so it is shown disabled and named
        // rather than dropped.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OfCommand_UnknownId_YieldsADisabledRowNamingIt()
        {
            var item = EditorContextMenuItems.OfCommand(new EditorCommandRegistry(), "cmd_test_missing");

            Assert.IsFalse(item.Enabled);
            Assert.IsTrue(item.Label.Contains("cmd_test_missing"));
            Assert.IsFalse(item.IsSeparator);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CommandIds_AreAllDistinct()
        {
            var seen = new System.Collections.Generic.HashSet<string>();

            foreach (var field in typeof(EditorCommandIds).GetFields())
            {
                if (field.FieldType != typeof(string)) continue;

                var id = (string)field.GetValue(null);
                Assert.IsTrue(seen.Add(id), $"{field.Name} repeats the id '{id}'");
            }
        }

        // THE THREE ADD MENUS ARE ONE LIST NOW, and this is what says so. The toolbar, the level
        // timeline and Prefab Mode each built the same five rows by hand; the timeline's copy was
        // written without icon classes, so the same five actions arrived pictured on two surfaces
        // and bare on the third. Only the shared builder can be asserted about - the views
        // themselves need a live screen - so what is pinned here is that it names all five and
        // pictures every one of them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AppendAddObjectRows_NamesTheFiveAndPicturesEachOne()
        {
            var registry = new EditorCommandRegistry();
            registry.Register(EditorCommandIds.AddRect, "Add Rect", () => { });
            registry.Register(EditorCommandIds.AddShape, "Add Shape", () => { });
            registry.Register(EditorCommandIds.AddEffect, "Add Effect", () => { });
            registry.Register(EditorCommandIds.AddText, "Add Text", () => { });
            registry.Register(EditorCommandIds.AddPrefab, "Add Prefab", () => { });

            var items = new List<ContextMenuItem>();
            EditorContextMenuItems.AppendAddObjectRows(items, registry);

            Assert.AreEqual(5, items.Count);
            CollectionAssert.AreEqual(
                new[] { "Add Rect", "Add Shape", "Add Effect", "Add Text", "Add Prefab" },
                items.ConvertAll(item => item.Label));

            foreach (var item in items)
                Assert.IsFalse(string.IsNullOrEmpty(item.IconClass), item.Label);
        }
    }
}
