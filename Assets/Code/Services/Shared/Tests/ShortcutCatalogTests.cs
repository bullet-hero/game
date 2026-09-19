using System.Collections.Generic;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.SettingGroups;
using BH.Services.Shared.Keybindings;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace BH.Services.Shared.Tests
{
    // The catalog is the one place a shortcut exists, so the things worth pinning are the ones a
    // person cannot check by reading it: that every shipped default actually resolves against the
    // engine's key table, and that no two of them collide on a screen where both are live. Both are
    // invisible in review and both ship as "the editor does the wrong thing on one key".
    //
    // Everything here runs with no keyboard attached and no editor open, which is the whole reason
    // the resolver and the conflict finder are pure functions over a table rather than methods on
    // the service that polls.

    /// <summary> ShortcutCatalog / ShortcutResolver / ShortcutConflictFinder: the shipped defaults
    /// and how an override lands on top of them. </summary>
    public class ShortcutCatalogTests
    {
        private static KeybindingsSettings With(string id, string binding)
        {
            var settings = new KeybindingsSettings();
            settings.Overrides[id] = binding; // straight in, so a test can store what SetOverride refuses
            return settings;
        }

        private static ShortcutEntry Entry(string id)
        {
            Assert.IsTrue(ShortcutCatalog.TryGet(id, out var entry), $"No catalog entry for '{id}'");
            return entry;
        }

        #region Catalog

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Catalog_IdsAreUnique()
        {
            var seen = new HashSet<string>();
            foreach (var entry in ShortcutCatalog.Entries)
                Assert.IsTrue(seen.Add(entry.Id), $"Duplicate shortcut id '{entry.Id}'");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Catalog_EveryEntryIsDescribed()
        {
            foreach (var entry in ShortcutCatalog.Entries)
            {
                Assert.IsNotEmpty(entry.Label, $"'{entry.Id}' has no label");
                Assert.IsNotEmpty(entry.Category, $"'{entry.Id}' has no category");
                Assert.AreNotEqual(ShortcutContext.None, entry.Contexts, $"'{entry.Id}' reaches no screen");
                Assert.IsTrue(entry.LabelKey.StartsWith("settings_keybindings_"), entry.LabelKey);
            }
        }

        // A default that does not resolve is a bug nobody sees until the shortcut silently stops
        // working - the resolver logs it, so this fails on the log as well as on the assert.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Catalog_EveryDefaultResolves()
        {
            var resolved = ShortcutResolver.Resolve(new KeybindingsSettings());

            foreach (var entry in ShortcutCatalog.Entries)
            {
                Assert.IsTrue(resolved.TryGetValue(entry.Id, out var bindings), entry.Id);

                // AN EMPTY DEFAULT IS A DECISION, not a gap, and resolving to nothing is what it
                // means - see ShortcutCatalog's note on Tap Tempo, which gave its bare letter to the
                // timeline tabs. Asserted the other way round rather than skipped, so an entry that
                // ships unbound and somehow resolves to a key still fails here.
                if (string.IsNullOrEmpty(entry.DefaultBinding))
                {
                    Assert.IsEmpty(bindings, $"'{entry.Id}' ships unbound yet resolved to something");
                    continue;
                }

                Assert.IsNotEmpty(bindings, $"'{entry.Id}' default '{entry.DefaultBinding}' resolved to nothing");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Catalog_ShipsWithoutConflicts()
        {
            var resolved = ShortcutResolver.Resolve(new KeybindingsSettings());
            var conflicts = ShortcutConflictFinder.Find(resolved);

            Assert.IsEmpty(conflicts, Describe(conflicts));
        }

        // The four arrows are one family and the modifier is the whole reason they can exist at
        // all: nav.* ships on the bare arrows, so a bare one here would fire a panel toggle every
        // time a selection was walked down the hierarchy. Pinned per key rather than as a loop, so
        // moving one of them is a deliberate edit here as well.
        [TestCase(ShortcutId.EditorToggleLeftPanel, Key.LeftArrow)]
        [TestCase(ShortcutId.EditorToggleRightPanel, Key.RightArrow)]
        [TestCase(ShortcutId.EditorToggleBottomPanel, Key.DownArrow)]
        [TestCase(ShortcutId.EditorToggleViewportTools, Key.UpArrow)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Catalog_PanelTogglesAreCtrlArrows(string id, Key expected)
        {
            var entry = Entry(id);
            Assert.AreEqual(ShortcutKind.Press, entry.Kind, id);
            Assert.AreEqual(ShortcutContext.Editor, entry.Contexts, id);

            CollectionAssert.AreEqual(
                new[] { new ShortcutBinding(expected, ShortcutModifiers.Ctrl) },
                ShortcutResolver.Resolve(new KeybindingsSettings())[id]);
        }

        // F11 IS THE ONE SHORTCUT A PLAYER ARRIVES ALREADY KNOWING, so it is pinned by key rather
        // than left to the catalog: moving it is a deliberate edit here as well. Global rather than
        // Editor because the window it toggles is the same window on every screen - whether the
        // platform HAS one to toggle is FullscreenToggleService's question, not the catalog's.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Catalog_FullscreenIsGlobalF11()
        {
            var entry = Entry(ShortcutId.ToggleFullscreen);

            Assert.AreEqual(ShortcutKind.Press, entry.Kind);
            Assert.AreEqual(ShortcutContext.Global, entry.Contexts);

            CollectionAssert.AreEqual(
                new[] { new ShortcutBinding(Key.F11, ShortcutModifiers.None) },
                ShortcutResolver.Resolve(new KeybindingsSettings())[ShortcutId.ToggleFullscreen]);
        }

        // Two held modifiers on the same key is the design, not a collision:        // Two held modifiers on the same key is the design, not a collision: holding Ctrl is not an
        // event anyone claims, so multi-select and the timeline's pan modifier both ship on it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Catalog_HeldModifiersMayShareAKey()
        {
            var multiSelect = ShortcutResolver.ResolveEntry(Entry(ShortcutId.EditorMultiSelect), null);
            var pan = ShortcutResolver.ResolveEntry(Entry(ShortcutId.TimelinePanModifier), null);

            Assert.AreEqual(1, multiSelect.Length);
            CollectionAssert.AreEqual(multiSelect, pan);
        }

        #endregion

        #region Resolver

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_AbsentOverrideTakesTheDefault()
        {
            var resolved = ShortcutResolver.Resolve(new KeybindingsSettings());

            CollectionAssert.AreEqual(
                new[] { new ShortcutBinding(Key.C, ShortcutModifiers.Ctrl) },
                resolved[ShortcutId.EditorCopy]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_OverrideWins()
        {
            var resolved = ShortcutResolver.Resolve(With(ShortcutId.EditorCopy, "ctrl+shift+c"));

            CollectionAssert.AreEqual(
                new[] { new ShortcutBinding(Key.C, ShortcutModifiers.Ctrl | ShortcutModifiers.Shift) },
                resolved[ShortcutId.EditorCopy]);
        }

        // The distinction the sparse map exists for: cleared has to beat the default, absent has to
        // lose to it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_EmptyOverrideIsUnboundNotDefault()
        {
            var resolved = ShortcutResolver.Resolve(With(ShortcutId.EditorCopy, ""));

            Assert.IsEmpty(resolved[ShortcutId.EditorCopy]);
        }

        // A file from a newer build, or a hand edit gone wrong, must not be able to disarm the
        // editor - every failure degrades toward the shipped default, never toward unbound.
        [TestCase("ctrl+nonsense_key")]
        [TestCase("ctrl+")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_UnusableOverrideFallsBackToTheDefault(string authored)
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                var resolved = ShortcutResolver.Resolve(With(ShortcutId.EditorCopy, authored));

                CollectionAssert.AreEqual(
                    new[] { new ShortcutBinding(Key.C, ShortcutModifiers.Ctrl) },
                    resolved[ShortcutId.EditorCopy]);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_KeepsBothAlternates()
        {
            var redo = ShortcutResolver.Resolve(new KeybindingsSettings())[ShortcutId.EditorRedo];

            CollectionAssert.AreEqual(new[]
            {
                new ShortcutBinding(Key.Y, ShortcutModifiers.Ctrl),
                new ShortcutBinding(Key.Z, ShortcutModifiers.Ctrl | ShortcutModifiers.Shift),
            }, redo);
        }

        // A pressed shortcut on a bare modifier would fire the moment Ctrl went down, before the key
        // the author was reaching for - so the resolver refuses it and keeps the default.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_PressRefusesAModifierOnlyBinding()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                var resolved = ShortcutResolver.Resolve(With(ShortcutId.EditorCopy, "ctrl"));

                CollectionAssert.AreEqual(
                    new[] { new ShortcutBinding(Key.C, ShortcutModifiers.Ctrl) },
                    resolved[ShortcutId.EditorCopy]);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_HoldAcceptsAModifierOnlyBinding()
        {
            var resolved = ShortcutResolver.Resolve(With(ShortcutId.TimelineZoomModifier, "alt"));

            CollectionAssert.AreEqual(
                new[] { new ShortcutBinding(Key.None, ShortcutModifiers.Alt) },
                resolved[ShortcutId.TimelineZoomModifier]);
        }

        #endregion

        #region Conflicts

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Conflicts_SameKeyOnTheSameScreenIsReported()
        {
            var settings = new KeybindingsSettings();
            settings.Overrides[ShortcutId.EditorDuplicate] = "ctrl+c";

            var conflicts = ShortcutConflictFinder.Find(ShortcutResolver.Resolve(settings));

            Assert.AreEqual(1, conflicts.Count, Describe(conflicts));
            CollectionAssert.AreEquivalent(
                new[] { ShortcutId.EditorCopy, ShortcutId.EditorDuplicate }, conflicts[0].Ids);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Conflicts_FlaggedIdsCoverBothSides()
        {
            var settings = new KeybindingsSettings();
            settings.Overrides[ShortcutId.EditorDuplicate] = "ctrl+c";

            var flagged = ShortcutConflictFinder.FindConflictingIds(ShortcutResolver.Resolve(settings));

            Assert.IsTrue(flagged.Contains(ShortcutId.EditorCopy));
            Assert.IsTrue(flagged.Contains(ShortcutId.EditorDuplicate));
        }

        // An unbound shortcut is not a shortcut on the empty key - two of them must not read as
        // sharing one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Conflicts_UnboundShortcutsDoNotCollide()
        {
            var settings = new KeybindingsSettings();
            settings.Overrides[ShortcutId.EditorCopy] = "";
            settings.Overrides[ShortcutId.EditorPaste] = "";

            var conflicts = ShortcutConflictFinder.Find(ShortcutResolver.Resolve(settings));

            Assert.IsEmpty(conflicts, Describe(conflicts));
        }

        #endregion

        #region Formatting and the mask bridge

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Display_ReadsLikeAKeycap()
        {
            Assert.AreEqual("Ctrl+Shift+P", ShortcutFormatter.Display(
                new ShortcutBinding(Key.P, ShortcutModifiers.Ctrl | ShortcutModifiers.Shift)));
            Assert.AreEqual("Del", ShortcutFormatter.Display(
                new ShortcutBinding(Key.Delete, ShortcutModifiers.None)));
            Assert.AreEqual("1", ShortcutFormatter.Display(
                new ShortcutBinding(Key.Digit1, ShortcutModifiers.None)));
            Assert.AreEqual("Up", ShortcutFormatter.Display(
                new ShortcutBinding(Key.UpArrow, ShortcutModifiers.None)));
        }

        // A held modifier has no key half, so the trailing '+' has to go.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Display_OfAHeldModifierHasNoTrailingPlus()
        {
            Assert.AreEqual("Ctrl", ShortcutFormatter.Display(
                new ShortcutBinding(Key.None, ShortcutModifiers.Ctrl)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Display_JoinsAlternates()
        {
            var redo = ShortcutResolver.Resolve(new KeybindingsSettings())[ShortcutId.EditorRedo];
            Assert.AreEqual("Ctrl+Y / Ctrl+Shift+Z", ShortcutFormatter.Display(redo));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToString_RoundTripsThroughTheGrammar()
        {
            var binding = new ShortcutBinding(Key.P, ShortcutModifiers.Ctrl | ShortcutModifiers.Shift);

            Assert.AreEqual("ctrl+shift+p", binding.ToString());
            Assert.IsTrue(ShortcutBinding.TryParse(binding.ToString(), out var reparsed));
            Assert.AreEqual(binding, reparsed);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Bridge_TranslatesOnlyWhatTheMaskCanName()
        {
            Assert.AreEqual(KeyBindingMask.Space, ShortcutKeyBindingMaskBridge.ToMask(
                new ShortcutBinding(Key.Space, ShortcutModifiers.None)));
            Assert.AreEqual(KeyBindingMask.None, ShortcutKeyBindingMaskBridge.ToMask(
                new ShortcutBinding(Key.P, ShortcutModifiers.None)));
        }

        // The modifier is deliberately NOT folded in: claiming Ctrl because a shortcut uses it would
        // take the dash key away from a player who bound their dash to Control.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Bridge_IgnoresModifiers()
        {
            Assert.AreEqual(KeyBindingMask.KeyC, ShortcutKeyBindingMaskBridge.ToMask(
                new ShortcutBinding(Key.C, ShortcutModifiers.Ctrl)));
        }

        #endregion

        #region Key names

        [TestCase("space", Key.Space)]
        [TestCase("digit1", Key.Digit1)]
        [TestCase("1", Key.Digit1)]
        [TestCase("up_arrow", Key.UpArrow)]
        [TestCase("up", Key.UpArrow)]
        [TestCase("esc", Key.Escape)]
        [TestCase("numpad_enter", Key.NumpadEnter)]
        [TestCase("f5", Key.F5)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void KeyNames_Resolve(string name, Key expected)
        {
            Assert.IsTrue(ShortcutKeyNames.TryGetKey(name, out var key), name);
            Assert.AreEqual(expected, key);
        }

        // An alias resolves but never round-trips: there is exactly one canonical name per key, and
        // it is what a settings file stores.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void KeyNames_CanonicalNameIsTheGeneratedOne()
        {
            Assert.AreEqual("up_arrow", ShortcutKeyNames.GetName(Key.UpArrow));
            Assert.AreEqual("digit1", ShortcutKeyNames.GetName(Key.Digit1));
            Assert.IsEmpty(ShortcutKeyNames.GetName(Key.None));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void KeyNames_UnknownNameIsRefused()
        {
            Assert.IsFalse(ShortcutKeyNames.TryGetKey("nonsense_key", out _));
        }

        #endregion

        private static string Describe(IReadOnlyList<ShortcutConflict> conflicts)
        {
            if (conflicts.Count == 0) return "  <none>";

            var text = string.Empty;
            foreach (var conflict in conflicts)
                text += $"\n  {ShortcutFormatter.Display(conflict.Binding)}: {string.Join(", ", conflict.Ids)}";
            return text;
        }
    }
}
