using System;
using BH.Shared.Extensions;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Shared.Tests
{
    public class UIElementsExtensionsTests
    {
        // ==================== GetProgress ====================

        private static Scroller MakeScroller(float lowValue, float highValue, float value)
            => new() { lowValue = lowValue, highValue = highValue, value = value };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetProgress_AtLowValue_ReturnsZero()
        {
            var scroller = MakeScroller(0f, 10f, 0f);
            Assert.AreEqual(0f, scroller.GetProgress(), 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetProgress_AtHighValue_ReturnsOne()
        {
            var scroller = MakeScroller(0f, 10f, 10f);
            Assert.AreEqual(1f, scroller.GetProgress(), 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetProgress_Halfway_ReturnsPointFive()
        {
            var scroller = MakeScroller(0f, 10f, 5f);
            Assert.AreEqual(0.5f, scroller.GetProgress(), 1e-4f);
        }

        // ==================== SubscribeCallback / SubscribeCallbackValue: null guards ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeCallback_NullHandler_ThrowsArgumentNullException()
        {
            CallbackEventHandler handler = null;
            Assert.Throws<ArgumentNullException>(() => handler.SubscribeCallback<ClickEvent>(_ => { }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeCallback_NullCallback_ThrowsArgumentNullException()
        {
            var button = new Button();
            Assert.Throws<ArgumentNullException>(() => button.SubscribeCallback<ClickEvent>(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeCallbackValue_NullControl_ThrowsArgumentNullException()
        {
            IntegerField control = null;
            Assert.Throws<ArgumentNullException>(() => control.SubscribeCallbackValue(_ => { }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeCallbackValue_NullCallback_ThrowsArgumentNullException()
        {
            var field = new IntegerField();
            Assert.Throws<ArgumentNullException>(() =>
                field.SubscribeCallbackValue((EventCallback<ChangeEvent<int>>)null));
        }

        // ==================== SubscribeValueChanged (Scroller): null guards ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeValueChanged_ActionFloat_NullScroller_Throws()
        {
            Scroller scroller = null;
            Assert.Throws<ArgumentNullException>(() => scroller.SubscribeValueChanged((Action<float>)(_ => { })));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeValueChanged_ActionFloat_NullCallback_Throws()
        {
            var scroller = new Scroller();
            Assert.Throws<ArgumentNullException>(() => scroller.SubscribeValueChanged((Action<float>)null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeValueChanged_ParameterlessAction_NullScroller_Throws()
        {
            Scroller scroller = null;
            Assert.Throws<ArgumentNullException>(() => scroller.SubscribeValueChanged((Action)(() => { })));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeValueChanged_ActionScroller_NullScroller_Throws()
        {
            Scroller scroller = null;
            Assert.Throws<ArgumentNullException>(() => scroller.SubscribeValueChanged((Action<Scroller>)(_ => { })));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeProgressChanged_NullScroller_Throws()
        {
            Scroller scroller = null;
            Assert.Throws<ArgumentNullException>(() => scroller.SubscribeProgressChanged(_ => { }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SubscribeProgressChanged_NullCallback_Throws()
        {
            var scroller = new Scroller();
            Assert.Throws<ArgumentNullException>(() => scroller.SubscribeProgressChanged(null));
        }

        // ==================== IsDisplayedInHierarchy ====================

        private static (VisualElement root, VisualElement middle, VisualElement leaf) MakeChain()
        {
            var root = new VisualElement();
            var middle = new VisualElement();
            var leaf = new VisualElement();
            root.Add(middle);
            middle.Add(leaf);
            return (root, middle, leaf);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsDisplayedInHierarchy_NothingHidden_ReturnsTrue()
        {
            var (_, _, leaf) = MakeChain();
            Assert.IsTrue(leaf.IsDisplayedInHierarchy());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsDisplayedInHierarchy_ElementItselfHidden_ReturnsFalse()
        {
            var (_, _, leaf) = MakeChain();
            leaf.style.display = DisplayStyle.None;
            Assert.IsFalse(leaf.IsDisplayedInHierarchy());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsDisplayedInHierarchy_AncestorHidden_ReturnsFalse()
        {
            var (root, _, leaf) = MakeChain();
            root.style.display = DisplayStyle.None;
            Assert.IsFalse(leaf.IsDisplayedInHierarchy());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsDisplayedInHierarchy_HiddenAncestorReshown_ReturnsTrue()
        {
            var (root, _, leaf) = MakeChain();
            root.style.display = DisplayStyle.None;
            root.style.display = DisplayStyle.Flex;
            Assert.IsTrue(leaf.IsDisplayedInHierarchy());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsDisplayedInHierarchy_NullElement_ReturnsFalse()
        {
            VisualElement element = null;
            Assert.IsFalse(element.IsDisplayedInHierarchy());
        }

        // ==================== StopLabelValueEchoes ====================

        // The dispatch itself cannot be exercised here - a ChangeEvent is only sent by an element
        // attached to a live panel, which EditMode has none of. What IS testable is the rule the
        // guard turns on, and it is the whole of it: a field's CAPTION is a Label, and the element
        // reporting its VALUE never is. Both halves are read off real controls rather than asserted
        // about types, because the day a DropdownField's caption stops being a Label is the day this
        // guard silently stops working - and the day its input becomes one is the day it silences
        // typing.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsLabelValueEcho_FieldCaption_IsAnEcho()
        {
            Assert.IsTrue(UIElementsExtensions.IsLabelValueEcho(new DropdownField("Language").labelElement));
            Assert.IsTrue(UIElementsExtensions.IsLabelValueEcho(new TextField("Name").labelElement));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsLabelValueEcho_FieldItself_IsNotAnEcho()
        {
            Assert.IsFalse(UIElementsExtensions.IsLabelValueEcho(new DropdownField("Language")));
            Assert.IsFalse(UIElementsExtensions.IsLabelValueEcho(new TextField("Name")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsLabelValueEcho_TextFieldInput_IsNotAnEcho()
        {
            var field = new TextField("Name");
            var input = field.Q("unity-text-input");
            Assert.IsNotNull(input, "TextField no longer names its input element 'unity-text-input'.");

            var text = input.Q<TextElement>();
            Assert.IsNotNull(text, "TextField no longer keeps its text in a TextElement under its input.");
            Assert.IsFalse(UIElementsExtensions.IsLabelValueEcho(text));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void StopLabelValueEchoes_NullRoot_ThrowsArgumentNullException()
        {
            VisualElement root = null;
            Assert.Throws<ArgumentNullException>(() => root.StopLabelValueEchoes());
        }
    }
}