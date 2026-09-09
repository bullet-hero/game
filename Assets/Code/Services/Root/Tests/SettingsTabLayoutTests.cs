using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Root.Tests
{
    // THREE PLACES HOLD ONE ORDER, and only two of them can see each other. `SettingsScreen.uxml`
    // authors nine pages and nine `tab-actions-*` groups; `SettingsView.TabActionNames` mirrors that
    // order so the TabView's index picks the right header group; `SettingsTab`'s ordinals are the
    // same index, because `--settings <tab>` and `SettingsView.SelectTab` address a page by it.
    // Reordering one alone opens the wrong page under the right header, or the right page under the
    // wrong one - and nothing throws either way, which is why this reads the markup rather than
    // trusting the comment on each of the three.
    //
    // The markup is read as TEXT rather than loaded as a VisualTreeAsset: what is being pinned is
    // the authored ORDER of elements, and an instantiated tree answers that only after a layout.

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
    }
}
