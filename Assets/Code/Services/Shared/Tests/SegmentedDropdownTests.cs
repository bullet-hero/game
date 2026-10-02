using System.Collections.Generic;
using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // THE MENU BACKGROUND KEPT COMING BACK AS `None`, and this is the lock on why. A segmented face
    // whose group may not be empty lets Unity select button 0 by itself whenever the group is
    // rebuilt, and that arrives as a ChangeEvent indistinguishable from a press - so a language
    // switch (which fires at boot when the stored language differs from the phone's) wrote the
    // enum's first member into the setting and the debounced save put it on disk.
    //
    // A LIVE PANEL, because the defect IS an event. An element with no panel dispatches nothing in
    // EditMode (LocalizedEnumDropdownNotifyTests says the same), so a panel-free version of these
    // cases would pass against the broken code too. The editor window is the cheapest panel there
    // is; the last case is what proves its events really arrive.
    [TestFixture]
    public class SegmentedDropdownTests
    {
        private static readonly List<string> English = new() { "None", "Shapes", "Bot" };
        private static readonly List<string> Russian = new() { "Ничего", "Фигуры", "Бот" };
        private const int Bot = 2;

        private EditorWindow _window;
        private DropdownField _dropdown;
        private SegmentedDropdown _segmented;
        private ToggleButtonGroup _group;
        private List<int> _seen;

        [SetUp]
        public void SetUp()
        {
            _window = ScriptableObject.CreateInstance<EditorWindow>();
            _window.Show();

            _dropdown = new DropdownField { choices = new List<string>(English), index = Bot };
            _window.rootVisualElement.Add(_dropdown);
            _segmented = new SegmentedDropdown(_dropdown);
            _group = _dropdown.Q<ToggleButtonGroup>();

            // The index each change carried, read when it fires - what a binder would have saved.
            _seen = new List<int>();
            _dropdown.RegisterValueChangedCallback(_ => _seen.Add(_dropdown.index));
        }

        [TearDown]
        public void TearDown()
        {
            _segmented?.Dispose();
            if (_window != null) _window.Close();
            _segmented = null;
            _window = null;
            _dropdown = null;
            _group = null;
            _seen = null;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LanguageChange_KeepsTheValue()
        {
            // What LocalizedEnumDropdown does on LanguageChanged: new strings, index restored.
            _dropdown.choices = new List<string>(Russian);
            _dropdown.index = Bot;
            _segmented.Refresh();

            AssertStillBot();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ChoiceCountChange_RebuildsWithoutPickingTheFirstMember()
        {
            _dropdown.choices = new List<string> { "None", "Shapes", "Bot", "Fourth" };
            _dropdown.index = Bot;
            _segmented.Refresh();

            AssertStillBot();
            Assert.That(_group.childCount, Is.EqualTo(4));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PressOnTheLitSegment_KeepsItLit()
        {
            _group.value = new ToggleButtonGroupState(0UL, English.Count);

            AssertStillBot();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void PressOnAnotherSegment_SetsTheDropdown()
        {
            var state = new ToggleButtonGroupState(0UL, English.Count);
            state[1] = true;
            _group.value = state;

            Assert.That(_dropdown.index, Is.EqualTo(1));
            Assert.That(_seen, Is.EqualTo(new[] { 1 }),
                "The panel must deliver the press, or every case above proves nothing.");
        }

        private void AssertStillBot()
        {
            Assert.That(_dropdown.index, Is.EqualTo(Bot), "the dropdown's value moved");
            Assert.That(_seen, Has.All.EqualTo(Bot), "a change carried another member: " + string.Join(", ", _seen));
            Assert.That(FirstActive(_group.value), Is.EqualTo(Bot), "the face does not show the value");
        }

        private static int FirstActive(ToggleButtonGroupState state)
        {
            for (var i = 0; i < state.length; i++)
                if (state[i])
                    return i;
            return -1;
        }
    }
}