using BH.Services.Shared.Audio;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // A control with no sound class stays silent; the chain's ORDER is the behaviour (close = icon button).

    /// <summary> Which sound a control's press makes, resolved from its USS classes. </summary>
    public class UiSoundClassifierTests
    {
        private static VisualElement Element(params string[] classes)
        {
            var element = new VisualElement();
            foreach (var name in classes) element.AddToClassList(name);
            return element;
        }

        [TestCase("btn1")]
        [TestCase("btn-text1")]
        [TestCase("btn-icon1")]
        [TestCase("btn-safe1")]
        [TestCase("hint-btn")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnOrdinaryButton_Clicks(string className)
        {
            Assert.IsTrue(UiSoundClassifier.TryResolveClick(Element(className), out var sound));
            Assert.AreEqual(UiSound.Click, sound);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ACheckedButton_Switches()
        {
            Assert.IsTrue(UiSoundClassifier.TryResolveClick(Element("btn-check1"), out var sound));
            Assert.AreEqual(UiSound.Switch, sound);
        }

        // A real toggle is answered by the press, not ChangeEvent<bool> (a pushed value clicked at boot).
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void APressOnAToggleCheckmark_AnswersAsTheToggle()
        {
            var toggle = new Toggle();
            toggle.AddToClassList("toggle1");

            var checkmark = toggle.Q(className: "unity-toggle__checkmark");
            Assert.IsNotNull(checkmark, "Unity's own Toggle still builds a checkmark");

            Assert.IsTrue(UiSoundClassifier.TryResolveControl(checkmark, out var control, out var sound));
            Assert.AreSame(toggle, control);
            Assert.AreEqual(UiSound.Switch, sound);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AContextMenuItem_Selects()
        {
            Assert.IsTrue(UiSoundClassifier.TryResolveClick(Element("context-menu-item"), out var sound));
            Assert.AreEqual(UiSound.Select, sound);
        }

        // A Tab's header lives in the TabView rather than in the Tab, so it can carry none of this
        // project's classes and Unity's own name is the only handle there is.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ATabHeader_Selects()
        {
            Assert.IsTrue(UiSoundClassifier.TryResolveClick(Element("unity-tab__header"), out var sound));
            Assert.AreEqual(UiSound.Select, sound);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ACloseButton_OutranksTheIconButtonItAlsoIs()
        {
            var element = Element("btn-icon1", "btn-icon--close");

            Assert.IsTrue(UiSoundClassifier.TryResolveClick(element, out var sound));
            Assert.AreEqual(UiSound.Close, sound);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ADangerousButton_OutranksTheButtonItAlsoIs()
        {
            var element = Element("btn1", "btn-dangerous1");

            Assert.IsTrue(UiSoundClassifier.TryResolveClick(element, out var sound));
            Assert.AreEqual(UiSound.Drop, sound);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ADangerousCheck_OutranksTheCheckedButtonItAlsoIs()
        {
            var element = Element("btn-check1", "btn-check-dangerous1");

            Assert.IsTrue(UiSoundClassifier.TryResolveClick(element, out var sound));
            Assert.AreEqual(UiSound.Drop, sound);
        }

        // THE DEFAULT THE WHOLE DESIGN RESTS ON. Anything not recognized is silent, so the sound
        // means "you hit something pressable" rather than "you pressed".
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnUnknownElement_IsSilent()
        {
            Assert.IsFalse(UiSoundClassifier.TryResolveClick(Element("bg1"), out _));
            Assert.IsFalse(UiSoundClassifier.TryResolveClick(Element(), out _));
        }

        // A click's target is whatever leaf sat under the cursor, so the label inside a button has
        // to answer as the button.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AChildOfAButton_AnswersAsTheButton()
        {
            var button = Element("btn1");
            var label = new Label();
            button.Add(label);

            Assert.IsTrue(UiSoundClassifier.TryResolveControl(label, out var control, out var sound));
            Assert.AreSame(button, control);
            Assert.AreEqual(UiSound.Click, sound);
        }

        // THE WALK IS BOUNDED, and this is why: the panel root is an ancestor of everything, so an
        // unbounded walk would eventually find some container wearing a control class and report a
        // press on empty space as a button.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AFarAncestor_IsNotReached()
        {
            var button = Element("btn1");

            var current = button;
            for (var depth = 0; depth <= UiSoundClassifier.MaxAncestorDepth; depth++)
            {
                var child = new VisualElement();
                current.Add(child);
                current = child;
            }

            Assert.IsFalse(UiSoundClassifier.TryResolveClick(current, out _));
        }

        // A press on a disabled element reaches enabled ancestors (the router on the panel root): no sound.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ADisabledControl_IsSilent()
        {
            var button = Element("btn1");
            button.SetEnabled(false);

            Assert.IsFalse(UiSoundClassifier.TryResolveClick(button, out _));
        }

        // The shape the bug actually took: the press lands on the label inside the disabled button,
        // and every ancestor above it is perfectly enabled.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AChildOfADisabledButton_IsSilent()
        {
            var root = new VisualElement();
            var button = Element("btn1");
            var label = new Label();

            root.Add(button);
            button.Add(label);
            button.SetEnabled(false);

            Assert.IsFalse(UiSoundClassifier.TryResolveClick(label, out _));
        }

        // `enabledInHierarchy`, not `enabledSelf`: a control inside a disabled panel is exactly as
        // unpressable as one disabled directly, and that is how whole rows are greyed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AControlInsideADisabledPanel_IsSilent()
        {
            var panel = new VisualElement();
            var button = Element("btn1");
            panel.Add(button);
            panel.SetEnabled(false);

            Assert.IsTrue(button.enabledSelf, "the button itself was never disabled");
            Assert.IsFalse(UiSoundClassifier.TryResolveClick(button, out _));
        }

        // Re-enabling has to bring the sound back - the guard is a live read, not a latch.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AReEnabledControl_SoundsAgain()
        {
            var button = Element("btn1");
            button.SetEnabled(false);
            button.SetEnabled(true);

            Assert.IsTrue(UiSoundClassifier.TryResolveClick(button, out var sound));
            Assert.AreEqual(UiSound.Click, sound);
        }

        // The control, not the target, is what hover compares against - moving across a button's
        // own label must not retrigger inside one button.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TwoChildrenOfOneButton_ResolveToTheSameControl()
        {
            var button = Element("btn1");
            var first = new Label();
            var second = new VisualElement();
            button.Add(first);
            button.Add(second);

            UiSoundClassifier.TryResolveControl(first, out var a, out _);
            UiSoundClassifier.TryResolveControl(second, out var b, out _);

            Assert.AreSame(a, b);
        }
    }
}
