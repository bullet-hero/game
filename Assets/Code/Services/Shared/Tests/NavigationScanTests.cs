using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // Every case here builds a DETACHED tree - no panel, no layout pass, no editor window. That is
    // possible because the two facts `NavigationScan` reads answer correctly on a detached element:
    // an inline `style.display` resolves through `resolvedStyle` with nothing attached, and
    // `enabledInHierarchy` is computed from the chain rather than from a layout. Both were measured
    // before this fixture was written, and both are what the engine's own `NavigateFocusRing.IsActive`
    // tests - so a tree this fixture calls navigable is one the ring would agree about.
    //
    // What is NOT here, deliberately: anything about `NavigateFocusRing` itself, about a
    // `NavigationMoveEvent` arriving from a pad, or about `Focus()` landing. That type is `internal`,
    // the event needs a live panel, and a device needs a device - the same honest limit
    // `Specifics.Steam` records about itself.

    /// <summary> That the tree walks behind gamepad navigation pick the right layer and the right
    /// first target. </summary>
    public class NavigationScanTests
    {
        private static VisualElement Layer(string name)
        {
            var element = new VisualElement { name = name };
            element.AddToClassList(NavigationScan.LayerClass);
            return element;
        }

        private static Button Btn(string name) => new() { name = name };

        private static VisualElement Hidden(VisualElement element)
        {
            element.style.display = DisplayStyle.None;
            return element;
        }

        #region FindLayer

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindLayer_WithNoLayerAnywhere_AnswersNull()
        {
            var root = new VisualElement();
            root.Add(new VisualElement());
            root.Add(Btn("plain"));

            Assert.IsNull(NavigationScan.FindLayer(root));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindLayer_TakesTheLastLayerInDocumentOrder()
        {
            var root = new VisualElement();
            root.Add(Layer("first"));
            root.Add(Layer("second"));

            Assert.AreEqual("second", NavigationScan.FindLayer(root).name);
        }

        // The whole reason document order is read live rather than tabulated: this is what
        // `dangerous-action-container` sitting after `settings-screen` in Root.uxml means.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindLayer_SkipsAHiddenLayerAndTakesTheOneBeforeIt()
        {
            var root = new VisualElement();
            root.Add(Layer("screen"));
            root.Add(Hidden(Layer("modal")));

            Assert.AreEqual("screen", NavigationScan.FindLayer(root).name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindLayer_TakesANestedLayerOverTheOneHoldingIt()
        {
            var root = new VisualElement();
            var screen = Layer("screen");
            screen.Add(Layer("modal-inside-the-screen"));
            root.Add(screen);

            Assert.AreEqual("modal-inside-the-screen", NavigationScan.FindLayer(root).name);
        }

        // The defect this whole rule exists for: `game-pause-view` is a SIBLING of `game-screen`
        // inside one host, not an entry in `overlay-host`, so a design that only looked at overlays
        // would leave the pause menu untrapped and the screen behind it reachable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindLayer_TakesAModalAuthoredBesideItsScreenRatherThanTheScreen()
        {
            var host = new VisualElement { name = "screen-host" };
            host.Add(Layer("game-screen"));
            host.Add(Layer("game-pause-view"));

            Assert.AreEqual("game-pause-view", NavigationScan.FindLayer(host).name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindLayer_NeverDescendsIntoASkippedSubtree()
        {
            var root = new VisualElement();
            var skipped = new VisualElement { name = "skipped" };
            skipped.AddToClassList(NavigationScan.SkipClass);
            skipped.Add(Layer("buried"));
            root.Add(Layer("real"));
            root.Add(skipped);

            Assert.AreEqual("real", NavigationScan.FindLayer(root).name);
        }

        // A disabled ancestor is how the trap itself works, so a layer under one must read as gone -
        // otherwise closing a modal would resolve back to a layer nobody re-enabled yet.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindLayer_IgnoresALayerUnderADisabledAncestor()
        {
            var root = new VisualElement();
            var branch = new VisualElement { name = "branch" };
            branch.Add(Layer("under-a-disabled-branch"));
            root.Add(Layer("live"));
            root.Add(branch);

            branch.SetEnabled(false);

            Assert.AreEqual("live", NavigationScan.FindLayer(root).name);
        }

        #endregion

        #region FindFirstTarget

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindFirstTarget_OfNothing_AnswersNull()
        {
            Assert.IsNull(NavigationScan.FindFirstTarget(null));
            Assert.IsNull(NavigationScan.FindFirstTarget(new VisualElement()));
        }

        // The requirement in one case: a screen starts on its first ACTIVE button, and an authored
        // `enabled="false"` is what `story` and `multiplayer` carry in StartMenuScreen.uxml.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindFirstTarget_SkipsDisabledButtonsAndTakesTheFirstActiveOne()
        {
            var layer = Layer("start-menu");
            var story = Btn("story");
            var multiplayer = Btn("multiplayer");
            story.SetEnabled(false);
            multiplayer.SetEnabled(false);

            layer.Add(story);
            layer.Add(Btn("levels"));
            layer.Add(multiplayer);

            Assert.AreEqual("levels", NavigationScan.FindFirstTarget(layer).name);
        }

        // A level browser's search field is the first focusable thing on that screen, and landing
        // there would type every key press into it instead of moving.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindFirstTarget_PrefersAButtonOverAnEarlierField()
        {
            var layer = Layer("browser");
            layer.Add(new TextField { name = "search" });
            layer.Add(Btn("back"));

            Assert.AreEqual("back", NavigationScan.FindFirstTarget(layer).name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindFirstTarget_WithNoButtonAtAll_FallsBackToAnythingNavigable()
        {
            var layer = Layer("fields-only");
            layer.Add(new Label { name = "caption" });
            layer.Add(new TextField { name = "search" });

            var target = NavigationScan.FindFirstTarget(layer);

            // A TextField delegates focus, so the target is its inner input rather than the field -
            // which is exactly where the engine's own ring lands too.
            Assert.IsNotNull(target);
            Assert.IsTrue(NavigationScan.IsNavigable(target));
            Assert.IsTrue(layer.Contains(target));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindFirstTarget_HonoursTheMarkedElementOverEverythingBeforeIt()
        {
            var layer = Layer("level-view");
            layer.Add(Btn("back"));
            var play = Btn("play");
            play.AddToClassList(NavigationScan.FirstClass);
            layer.Add(play);

            Assert.AreEqual("play", NavigationScan.FindFirstTarget(layer).name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindFirstTarget_NeverEntersASkippedSubtree()
        {
            var layer = Layer("screen");
            var skipped = new VisualElement();
            skipped.AddToClassList(NavigationScan.SkipClass);
            skipped.Add(Btn("buried"));
            layer.Add(skipped);
            layer.Add(Btn("reachable"));

            Assert.AreEqual("reachable", NavigationScan.FindFirstTarget(layer).name);
        }

        // A nested layer's contents belong to that layer. Reaching into them would focus a modal's
        // button while the screen behind it is still the active layer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindFirstTarget_NeverEntersANestedLayer()
        {
            var layer = Layer("screen");
            var nested = Layer("modal");
            nested.Add(Btn("inside-the-modal"));
            layer.Add(nested);
            layer.Add(Btn("on-the-screen"));

            Assert.AreEqual("on-the-screen", NavigationScan.FindFirstTarget(layer).name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindFirstTarget_SkipsAHiddenBranch()
        {
            var layer = Layer("screen");
            var hidden = Hidden(new VisualElement());
            hidden.Add(Btn("invisible"));
            layer.Add(hidden);
            layer.Add(Btn("visible"));

            Assert.AreEqual("visible", NavigationScan.FindFirstTarget(layer).name);
        }

        #endregion

        #region Text entry and tab headers

        // Until there is an on-screen keyboard, a pad reaching a field gets a caret it cannot fill.
        // `tabIndex = -1` says that to the ENGINE's ring, which is the only ring that decides where
        // a directional move lands.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ExcludeTextEntry_TakesAFieldOutOfNavigationAndLeavesEverythingElseAlone()
        {
            var layer = Layer("screen");
            var field = new TextField { name = "search" };
            var button = Btn("back");
            layer.Add(field);
            layer.Add(button);

            var moved = NavigationScan.ExcludeTextEntry(layer);

            Assert.Greater(moved, 0, "the field's focusable descendant should have been excluded");
            Assert.AreEqual(-1, field.tabIndex, "the field itself");
            Assert.IsNull(NavigationScan.FindFirst(field, _ => true),
                "nothing under the field is a navigation target any more");
            Assert.AreEqual(0, button.tabIndex, "a button beside it is untouched");
        }

        // A pointer must still reach it: `tabIndex` steers the ring, and the focus controller does
        // not consult the ring for a click. `focusable = false` would have taken the mouse away too,
        // which is why it is not what this does.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ExcludeTextEntry_LeavesTheFieldFocusableForAPointer()
        {
            var field = new TextField();
            var layer = Layer("screen");
            layer.Add(field);

            NavigationScan.ExcludeTextEntry(layer);

            Assert.IsTrue(field.focusable, "a click must still be able to focus it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ExcludeTextEntry_CountsNothingOnASecondPass()
        {
            var layer = Layer("screen");
            layer.Add(new TextField());

            Assert.Greater(NavigationScan.ExcludeTextEntry(layer), 0);
            Assert.AreEqual(0, NavigationScan.ExcludeTextEntry(layer), "already excluded");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsTextEntry_NamesTheControlsThatPutACaretSomewhere()
        {
            Assert.IsTrue(NavigationScan.IsTextEntry(new TextField()));
            Assert.IsTrue(NavigationScan.IsTextEntry(new IntegerField()));
            Assert.IsTrue(NavigationScan.IsTextEntry(new FloatField()));
            Assert.IsTrue(NavigationScan.IsTextEntry(new Vector2Field()));

            Assert.IsFalse(NavigationScan.IsTextEntry(new Button()));
            Assert.IsFalse(NavigationScan.IsTextEntry(new Toggle()));
            Assert.IsFalse(NavigationScan.IsTextEntry(new Slider()), "a slider is edited by moving, not typing");
            Assert.IsFalse(NavigationScan.IsTextEntry(null));
        }

        // Without this the settings screen is two islands: the header row and the open tab's
        // content, with an unfocusable strip between them and no way across.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IncludeTabHeaders_MakesEveryTabStripReachable()
        {
            var layer = Layer("settings");
            var view = new TabView();
            view.Add(new Tab("one"));
            view.Add(new Tab("two"));
            layer.Add(view);

            var included = NavigationScan.IncludeTabHeaders(layer);

            Assert.AreEqual(2, included);
            foreach (var child in view.Children())
            {
                if (child is not Tab tab) continue;

                Assert.IsTrue(tab.tabHeader.focusable, "the header takes focus");
                Assert.IsTrue(NavigationScan.IsNavigable(tab.tabHeader), "and the ring would take it");
            }

            Assert.AreEqual(0, NavigationScan.IncludeTabHeaders(layer), "already included");
        }

        #endregion

        #region The two predicates

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsNavigable_MatchesWhatTheEnginesOwnRingWouldTake()
        {
            Assert.IsFalse(NavigationScan.IsNavigable(null), "null");
            Assert.IsFalse(NavigationScan.IsNavigable(new VisualElement()), "a plain element is not focusable");
            Assert.IsFalse(NavigationScan.IsNavigable(new Label()), "a label is not focusable");
            Assert.IsTrue(NavigationScan.IsNavigable(new Button()), "a button is");
            Assert.IsTrue(NavigationScan.IsNavigable(new VisualElement { focusable = true }),
                "focusable = true is all a plain element needs");

            // Composite controls delegate to an inner input, so the ring skips the control itself.
            Assert.IsFalse(NavigationScan.IsNavigable(new Toggle()), "a toggle delegates focus");
            Assert.IsFalse(NavigationScan.IsNavigable(new TextField()), "a text field delegates focus");

            Assert.IsFalse(NavigationScan.IsNavigable(new Button { tabIndex = -1 }),
                "a negative tabIndex is how an element opts out");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsDisplayed_TestsBothHalvesTheEngineDoes()
        {
            Assert.IsFalse(NavigationScan.IsDisplayed(null), "null");

            var element = new VisualElement();
            Assert.IsTrue(NavigationScan.IsDisplayed(element), "a fresh element is displayed and enabled");

            element.SetEnabled(false);
            Assert.IsFalse(NavigationScan.IsDisplayed(element), "disabled is not displayed, for the ring");

            element.SetEnabled(true);
            element.style.display = DisplayStyle.None;
            Assert.IsFalse(NavigationScan.IsDisplayed(element), "display: none resolves with no panel");
        }

        #endregion
    }
}