using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // WHICH BUTTON A SCREEN OPENS ON IS AUTHORED IN MARKUP AND ANSWERED IN CODE, and neither half
    // can see the other. `NavigationScan.FindFirstTarget` prefers a marked element, then the first
    // active Button, then anything - so the answer moves when somebody reorders two buttons in a
    // `.uxml`, adds a header icon before them, or drops a `nav-first`. Nothing throws either way:
    // the screen simply opens with the focus ring somewhere else, which is invisible to a mouse
    // player and only shows up on a pad.
    //
    // So this reads the SHIPPED trees rather than a fixture's own, which is the same call
    // `SettingsTabLayoutTests` makes about the settings screen's tab order for the same reason.
    // The trees are instantiated rather than parsed as text, because what is being pinned is the
    // resolved ANSWER over a real hierarchy, not the presence of an attribute.

    /// <summary> That every navigable screen claims a layer, and opens on the button it should. </summary>
    public class NavigationMarkupTests
    {
        private const string MenuRoot = "Assets/UI Toolkit/UXML/MenuRoot.uxml";
        private const string GameRoot = "Assets/UI Toolkit/UXML/GameRoot.uxml";
        private const string Root = "Assets/UI Toolkit/UXML/Root.uxml";

        // A layer is `display: none` in the markup until its view is shown, and FindFirstTarget
        // honours that - so the probe displays the one layer it is asking about, which is exactly
        // the state the service resolves it in.
        private static VisualElement Open(string file, string layerName)
        {
            var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(file);
            Assert.IsNotNull(asset, $"'{file}' did not import");

            var layer = Find(asset.Instantiate(), layerName);
            Assert.IsNotNull(layer, $"'{file}' has no element named '{layerName}'");
            Assert.IsTrue(layer.ClassListContains(NavigationScan.LayerClass),
                $"'{layerName}' is not marked '{NavigationScan.LayerClass}' - a pad cannot reach it, " +
                "and nothing on the screen underneath is trapped while it is open");

            layer.style.display = DisplayStyle.Flex;
            return layer;
        }

        private static VisualElement Find(VisualElement element, string name)
        {
            if (element.name == name) return element;

            foreach (var child in element.Children())
            {
                var found = Find(child, name);
                if (found != null) return found;
            }

            return null;
        }

        private static void AssertOpensOn(string file, string layerName, string buttonName)
        {
            var target = NavigationScan.FindFirstTarget(Open(file, layerName));

            Assert.IsNotNull(target, $"'{layerName}' has nothing a pad can focus");
            Assert.AreEqual(buttonName, target.name,
                $"'{layerName}' opens with the focus on '{target.name}' rather than '{buttonName}' - " +
                $"either the markup was reordered or a '{NavigationScan.FirstClass}' was lost");
        }

        // The requirement in its original words: the menu starts on its first ACTIVE button. `story`
        // and `multiplayer` are `enabled="false"` in the markup because neither exists yet, and this
        // is what proves they are skipped rather than merely looking skipped.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheMainMenuOpensOnLevels_SkippingTheTwoUnbuiltEntries()
            => AssertOpensOn(MenuRoot, "start-menu-screen", "levels");

        [TestCase(MenuRoot, "levels-screen", "back")]
        [TestCase(MenuRoot, "level-view", "play")]
        [TestCase(MenuRoot, "exit-game-view", "quit")]
        [TestCase(GameRoot, "game-pause-view", "continue")]
        [TestCase(GameRoot, "game-result-screen", "restart")]
        [TestCase(Root, "settings-screen", "back")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryScreenOpensOnTheThingThePlayerCameFor(string file, string layer, string button)
            => AssertOpensOn(file, layer, button);

        // A confirmation opens on the answer that can be taken back. A pad player pressing Submit on
        // arrival - which is the same button that opened the window - must not delete a level.
        [TestCase(Root, "dangerous-action-view", "cancel")]
        [TestCase(Root, "level-delete-view", "level-delete-cancel")]
        [TestCase(Root, "storage-consent-view", "storage-consent-cancel")]
        [TestCase(Root, "update-required-view", "update-required-download")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryConfirmationOpensOnItsSafeAnswer(string file, string layer, string button)
            => AssertOpensOn(file, layer, button);

        // Marked rather than merely first, because both windows author something else ahead of the
        // button a player wants: LevelView leads with Back, the error window with Copy.
        [TestCase(MenuRoot, "level-view", "play")]
        [TestCase(Root, "error-screen", "continue")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheScreensThatNeededSayingSoCarryTheMark(string file, string layer, string button)
        {
            var target = NavigationScan.FindFirstTarget(Open(file, layer));

            Assert.IsNotNull(target);
            Assert.AreEqual(button, target.name);
            Assert.IsTrue(target.ClassListContains(NavigationScan.FirstClass),
                $"'{button}' happens to be first today, but nothing says it must be");
        }

        // Non-interactive surfaces must never claim a layer: they are `picking-mode="Ignore"` and
        // would trap focus in a subtree holding nothing focusable at all.
        [TestCase("hint-tooltip-container")]
        [TestCase("stats-overlay")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ThePassiveOverlaysNeverClaimALayer(string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root);
            Assert.IsNotNull(asset);

            var element = Find(asset.Instantiate(), name);
            Assert.IsNotNull(element, $"Root.uxml has no '{name}'");
            Assert.IsNull(NavigationScan.FindLayer(element),
                $"'{name}' draws over everything and picks nothing - it must not own navigation");
            Assert.IsFalse(element.ClassListContains(NavigationScan.LayerClass));
        }
    }
}
