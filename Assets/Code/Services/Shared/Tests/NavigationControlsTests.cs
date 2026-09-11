using System.Collections.Generic;
using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // WHAT A COMPOSITE CONTROL LOOKS LIKE TO THE WALK, measured against real UI Toolkit controls
    // rather than assumed. Every one of these is a `BaseField` that delegates focus, so the element
    // navigation actually lands on is an inner child whose name and class are Unity's business and
    // have already changed between versions - which is exactly why it is pinned here rather than
    // reasoned about at the call site.
    //
    // The two controls on the level screen's launch options are the ones that prompted it: a
    // ToggleButtonGroup and a SliderInt, stacked, and a pad could reach neither in a way the player
    // could see.

    /// <summary> That the composite controls a screen is built from are reachable, and that a
    /// slider keeps its own axis. </summary>
    [TestFixture]
    public class NavigationControlsTests
    {
        private static List<VisualElement> CollectIn(VisualElement container)
        {
            var collected = new List<VisualElement>();
            NavigationScan.Collect(container, collected);
            return collected;
        }

        // A ToggleButtonGroup's own input delegates focus; its BUTTONS are the targets, which is
        // what makes each option separately reachable instead of the group being one stop.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AToggleButtonGroup_OffersEveryButton()
        {
            var layer = new VisualElement();
            var group = new ToggleButtonGroup();
            group.Add(new Button { name = "one" });
            group.Add(new Button { name = "two" });
            layer.Add(group);

            var collected = CollectIn(layer);

            CollectionAssert.AreEqual(new[] { "one", "two" }, collected.ConvertAll(e => e.name));
            Assert.IsFalse(NavigationScan.IsNavigable(group), "the group itself delegates focus");
        }

        // A slider is ONE stop, and it is its input container rather than the control - the control
        // delegates, the dragger and the tracker are not focusable at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ASlider_OffersExactlyOneTarget_AndItIsInsideTheControl()
        {
            var layer = new VisualElement();
            var slider = new SliderInt { name = "life-slider", lowValue = 0, highValue = 16 };
            layer.Add(slider);

            var collected = CollectIn(layer);

            Assert.AreEqual(1, collected.Count);
            Assert.IsTrue(slider.Contains(collected[0]));
            Assert.IsFalse(NavigationScan.IsNavigable(slider), "the slider itself delegates focus");
        }

        // The axis the control reads is its own; the cross axis is what lets the player leave.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AHorizontalSlider_OwnsLeftAndRightAndNothingElse()
        {
            var layer = new VisualElement();
            var slider = new SliderInt { direction = SliderDirection.Horizontal };
            layer.Add(slider);

            var target = CollectIn(layer)[0];

            Assert.IsTrue(NavigationScan.OwnsDirection(layer, target, NavDirection.Left));
            Assert.IsTrue(NavigationScan.OwnsDirection(layer, target, NavDirection.Right));
            Assert.IsFalse(NavigationScan.OwnsDirection(layer, target, NavDirection.Up));
            Assert.IsFalse(NavigationScan.OwnsDirection(layer, target, NavDirection.Down));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AVerticalSlider_OwnsTheOtherAxis()
        {
            var layer = new VisualElement();
            var slider = new Slider { direction = SliderDirection.Vertical };
            layer.Add(slider);

            var target = CollectIn(layer)[0];

            Assert.IsTrue(NavigationScan.OwnsDirection(layer, target, NavDirection.Up));
            Assert.IsFalse(NavigationScan.OwnsDirection(layer, target, NavDirection.Right));
        }

        // A CARET OWNS EVERY DIRECTION, which a slider does not. `UI/Navigate`'s Keyboard scheme is
        // bound to WASD as well as the arrows, so typing `w` into a field raised an Up move and the
        // ring carried the focus out of the field mid-word; the arrows moved the ring instead of the
        // caret for the same reason. Nothing is trapped by this - `ExcludeTextEntry` keeps every text
        // field out of directional navigation, so only a pointer can put focus in one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AFocusedTextField_OwnsEveryDirection()
        {
            var layer = new VisualElement();
            var field = new TextField();
            layer.Add(field);

            // The ring lands on the inner input rather than on the field, so the walk has to find the
            // field as an ancestor of whatever carries focus.
            var target = field.Q("unity-text-input") ?? (VisualElement)field;

            Assert.IsTrue(NavigationScan.OwnsDirection(layer, target, NavDirection.Up));
            Assert.IsTrue(NavigationScan.OwnsDirection(layer, target, NavDirection.Down));
            Assert.IsTrue(NavigationScan.OwnsDirection(layer, target, NavDirection.Left));
            Assert.IsTrue(NavigationScan.OwnsDirection(layer, target, NavDirection.Right));

            Assert.IsTrue(NavigationScan.OwnsDirection(layer, new IntegerField(), NavDirection.Right),
                "every field IsTextEntry names puts a caret somewhere");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnOrdinaryButton_OwnsNoDirection()
        {
            var layer = new VisualElement();
            var button = new Button();
            layer.Add(button);

            Assert.IsFalse(NavigationScan.OwnsDirection(layer, button, NavDirection.Left));
        }

        // The level browser's results, in shape: a scrolling list under a row of controls. A move
        // from inside the list has to be answered by the list first - see FindScrollScope.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindScrollScope_AnswersTheNearestScrollingAncestor()
        {
            var layer = new VisualElement();
            var toolbar = new Button { name = "refresh" };
            var scroll = new ScrollView();
            var card = new Button { name = "card" };

            layer.Add(toolbar);
            layer.Add(scroll);
            scroll.Add(card);

            Assert.AreSame(scroll.contentContainer, NavigationScan.FindScrollScope(layer, card));
            Assert.IsNull(NavigationScan.FindScrollScope(layer, toolbar),
                "a control outside every list is not scoped to one");
        }

        // A layer that IS the scrolling container scopes to nothing: there is no outer search left
        // to fall back to, so scoping would be a distinction with no difference.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindScrollScope_StopsAtTheLayer()
        {
            var scroll = new ScrollView();
            var card = new Button();
            scroll.Add(card);

            Assert.IsNull(NavigationScan.FindScrollScope(scroll, card));
        }
    }
}
