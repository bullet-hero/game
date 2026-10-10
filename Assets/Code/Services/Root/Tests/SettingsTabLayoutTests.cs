using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Root.Tests
{
    // Page order is held in three places (uxml, TabActionNames, SettingsTab ordinals); markup read as text.

    /// <summary> That the settings screen's authored pages still line up with <see cref="SettingsTab"/>. </summary>
    public class SettingsTabLayoutTests
    {
        private const string ScreenPath = "UI Toolkit/UXML/Root/SettingsScreen.uxml";

        private static string ReadScreen()
        {
            var path = Path.Combine(Application.dataPath, ScreenPath);
            Assert.IsTrue(File.Exists(path), $"the settings screen is not at '{path}'");

            return File.ReadAllText(path);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheScreenAuthorsOnePageForEveryTab()
        {
            var pages = Regex.Matches(ReadScreen(), "<ui:Tab ").Count;

            Assert.AreEqual(SettingsTabs.Count, pages,
                "SettingsScreen.uxml and SettingsTab disagree on how many pages the screen has");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheHeaderActionGroupsAreAuthoredInTabOrder()
        {
            var found = new List<string>();
            foreach (Match match in Regex.Matches(ReadScreen(), "name=\"tab-actions-([a-z0-9-]+)\""))
                found.Add(match.Groups[1].Value);

            var expected = new List<string>();
            for (var i = 0; i < SettingsTabs.Count; i++)
                expected.Add(SettingsTabs.NameOf((SettingsTab)i));

            CollectionAssert.AreEqual(expected, found,
                "the `tab-actions-*` groups no longer follow SettingsTab's own order");
        }

        // Pages are addressed by NAME (<tab>-sections, <tab>-collapse-all) since ui:Tab has none.
        [TestCase("graphics")]
        [TestCase("game-editor")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void APageWithSectionsAuthorsBothHalvesOfItsCollapseButton(string tab)
        {
            var screen = ReadScreen();

            StringAssert.Contains($"name=\"{tab}-sections\"", screen,
                "the scroll view SettingsView.BuildSectionGroup looks for is not authored");
            StringAssert.Contains($"name=\"{tab}-collapse-all\"", screen,
                "the collapse button SettingsView.BuildSectionGroup looks for is not authored");
        }

        // The mask editor's container is addressed by name and its caption is a Label, so both
        // translatable attributes are pinned here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheInterfaceSectionAuthorsTheExpansionMaskRow()
        {
            var screen = ReadScreen();

            StringAssert.Contains("name=\"game-editor-interface-expansion-mask\"", screen,
                "the container SettingsValues fills with the mask toggles is not authored");

            var caption = Regex.Match(screen,
                "<ui:Label[^>]*?Partial Folding.*?</ui:Label>", RegexOptions.Singleline);

            Assert.IsTrue(caption.Success, "the mask row has no caption");
            StringAssert.Contains("property=\"text\"", caption.Value);
            StringAssert.Contains("property=\"tooltip\"", caption.Value);
        }
    }
}