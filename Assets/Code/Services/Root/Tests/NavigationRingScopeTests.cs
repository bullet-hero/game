using BH.Services.Root.Services;
using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Root.Tests
{
    // Placement of nav-visible: never written to the panel root, outgoing layer cleared.
    // Why: Docs/Architecture/UI_NAVIGATION.md (.nav-visible).

    /// <summary> That the focus-ring class sits on the active layer and on registered ring scopes,
    /// never on the panel root, and that it is cleared off a layer that stops being active. </summary>
    public class NavigationRingScopeTests
    {
        private static VisualElement Layer(string name)
        {
            var element = new VisualElement { name = name };
            element.AddToClassList(NavigationScan.LayerClass);
            return element;
        }

        private static bool HasRing(VisualElement element)
            => element.ClassListContains(NavigationScan.VisibleClass);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ALayerSwap_ClearsTheRingOffTheOutgoingLayer()
        {
            using var service = new UINavigationService();

            var root = new VisualElement();
            var first = Layer("first");
            root.Add(first);

            service.Register(root);
            service.Tick();
            Assert.AreSame(first, service.ActiveLayer, "the only displayed layer is the active one");

            // Standing in for a ring the player turned on: the flag itself is private and needs an
            // event, the placement contract is what is under test.
            first.AddToClassList(NavigationScan.VisibleClass);

            var second = Layer("second");
            root.Add(second);
            service.Tick();

            Assert.AreSame(second, service.ActiveLayer, "the LAST displayed layer wins");
            Assert.IsFalse(HasRing(first), "the outgoing layer keeps no ring");
            Assert.IsFalse(HasRing(root), "the panel root is never written to");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UnregisterRingScope_LeavesTheElementAsItWasFound()
        {
            using var service = new UINavigationService();

            var window = new VisualElement { name = "search-palette-view" };
            window.AddToClassList(NavigationScan.VisibleClass);

            service.RegisterRingScope(window);
            service.RegisterRingScope(window);
            service.UnregisterRingScope(window);

            Assert.IsFalse(HasRing(window));
        }
    }
}
