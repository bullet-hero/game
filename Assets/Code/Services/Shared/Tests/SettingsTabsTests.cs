using System;
using BH.Services.Shared.UI;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // THE NAMES ARE DERIVED FROM THE MEMBERS, so what is pinned here is the DERIVATION rather than a
    // list: a renamed member is meant to rename its command-line name with it, and the one case that
    // could go wrong silently is the two-word one - "GameEditor" has to reach the player as
    // `game-editor` and not as `gameeditor`.

    /// <summary> The `--settings <tab>` grammar. </summary>
    public class SettingsTabsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NameOf_SpellsATwoWordTabInKebabCase()
        {
            Assert.AreEqual("game-editor", SettingsTabs.NameOf(SettingsTab.GameEditor));
            Assert.AreEqual("general", SettingsTabs.NameOf(SettingsTab.General));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParse_ReadsEveryTabBackFromItsOwnName()
        {
            foreach (SettingsTab tab in Enum.GetValues(typeof(SettingsTab)))
            {
                Assert.IsTrue(SettingsTabs.TryParse(SettingsTabs.NameOf(tab), out var parsed),
                    $"'{SettingsTabs.NameOf(tab)}' did not read back as a tab");
                Assert.AreEqual(tab, parsed);
            }
        }

        [TestCase("GRAPHICS", SettingsTab.Graphics)]
        [TestCase("  other  ", SettingsTab.Other)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParse_IgnoresCaseAndSurroundingSpace(string text, SettingsTab expected)
        {
            Assert.IsTrue(SettingsTabs.TryParse(text, out var parsed));
            Assert.AreEqual(expected, parsed);
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("gameeditor")]
        [TestCase("game_editor")]
        [TestCase("nonsense")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryParse_RefusesAnythingElse(string text)
        {
            Assert.IsFalse(SettingsTabs.TryParse(text, out _));
        }

        // The ordinal IS the authored tab position, so a member added anywhere but the end moves
        // every page after it. `Services.Root.Tests`' SettingsTabLayoutTests is the other half -
        // this one only says the enum is dense, which is what makes the cast an index at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheOrdinalsAreDenseAndStartAtZero()
        {
            var values = (SettingsTab[])Enum.GetValues(typeof(SettingsTab));

            Assert.AreEqual(values.Length, SettingsTabs.Count);
            for (var i = 0; i < values.Length; i++)
                Assert.AreEqual(i, (int)values[i], $"{values[i]} does not sit at position {i}");
        }
    }
}
