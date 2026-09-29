using System;
using System.Collections.Generic;
using BH.Shared.Localization;
using NUnit.Framework;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Shared.Tests
{
    // ONE METHOD, AND THE WHOLE PROJECT'S SETTINGS SCREEN RESTS ON IT. `SetValueWithoutNotify` did
    // notify: UniRx's ReactiveProperty raises on every distinct write, so "without notify" covered
    // the DropdownField and nothing else, while eighteen pushes in SettingsValues are written
    // against the opposite belief. Where the pushed value is the stored one that only cost a
    // redundant save; where it is NOT - `ShowScreenOrientation` displays the window's measured shape
    // on desktop - dragging a window across a square aspect wrote an orientation the player never
    // chose and had DisplayApplier re-apply the window mid-drag.
    //
    // Only the silent direction is pinned here. The other one - a push must not leave the player's
    // own pick unheard - needs a ChangeEvent, and an element with no panel dispatches none in
    // EditMode; the last case says what stands in for it.
    [TestFixture]
    public class LocalizedEnumDropdownNotifyTests
    {
        private enum Mode
        {
            First,
            Second,
            Third,
        }

        private DropdownField _field;
        private LocalizedEnumDropdown<Mode> _dropdown;
        private IDisposable _registration;

        [SetUp]
        public void SetUp()
        {
            _field = new DropdownField();
            _dropdown = new LocalizedEnumDropdown<Mode>(_field, new FakeText());
            _registration = _dropdown.Register();
        }

        [TearDown]
        public void TearDown()
        {
            _registration?.Dispose();
            _dropdown?.Dispose();
            _registration = null;
            _dropdown = null;
            _field = null;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValueWithoutNotify_RaisesNothing()
        {
            var raised = new List<Mode>();

            // A ReactiveProperty publishes its current value on Subscribe, so the count starts at
            // one and the assert is about what came AFTER.
            using var subscription = _dropdown.Value.Subscribe(raised.Add);
            var before = raised.Count;

            _dropdown.SetValueWithoutNotify(Mode.Third);

            Assert.That(raised.Count, Is.EqualTo(before),
                "A push must not read back as the player having chosen anything.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValueWithoutNotify_StillMovesTheValue()
        {
            _dropdown.SetValueWithoutNotify(Mode.Third);

            Assert.That(_dropdown.Value.Value, Is.EqualTo(Mode.Third));
            Assert.That(_field.index, Is.EqualTo((int)Mode.Third));
        }

        // A subscriber attached AFTER a silent push must still see where the control actually is -
        // otherwise "silent" would mean "stale", which is a different bug in the same place.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValueWithoutNotify_LeavesTheValueReadableByALateSubscriber()
        {
            _dropdown.SetValueWithoutNotify(Mode.Second);

            var seen = new List<Mode>();
            using var subscription = _dropdown.Value.Subscribe(seen.Add);

            Assert.That(seen, Is.EqualTo(new[] { Mode.Second }));
        }

        // THE OTHER DIRECTION CANNOT BE COVERED HERE, and that is a property of EditMode rather than
        // a gap left open: `BaseField.value`'s setter reports a change by sending a ChangeEvent, and
        // an element with no panel dispatches nothing - the same reason BusyButtonViewTests asserts
        // no layout. So "the player's own pick is still heard" is a hand check (Settings > any enum
        // row: move it, leave the screen, come back - the new value is there), and what stands in for
        // it here is the registration itself: a push must not tear the field's callback off, or the
        // player's pick would go silent too.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValueWithoutNotify_LeavesTheFieldCallbackRegistered()
        {
            _dropdown.SetValueWithoutNotify(Mode.Third);

            var raised = new List<Mode>();
            using var subscription = _dropdown.Value.Subscribe(raised.Add);

            // Unregistering is what Unregister/Dispose do, and neither ran - so a second push still
            // moves the control, which a torn-down wrapper would not.
            _dropdown.SetValueWithoutNotify(Mode.First);

            Assert.That(_field.index, Is.EqualTo((int)Mode.First));
            Assert.That(_dropdown.Value.Value, Is.EqualTo(Mode.First));
            Assert.That(raised.Count, Is.EqualTo(1), "Still only the value published on Subscribe.");
        }

        private sealed class FakeText : ILocalizedText
        {
            private readonly Subject<Unit> _changed = new();

            public IObservable<Unit> LanguageChanged => _changed;
            public IReadOnlyList<string> AvailableLanguages { get; } = new List<string>();
            public string CurrentLanguage => null;

            /// <summary> Always a miss: every caller then falls back exactly as it does in a build
            /// whose table has no entry for the key, which is the case that must keep working. </summary>
            public bool TryGet(string key, out string text)
            {
                text = null;
                return false;
            }

            public string Get(string key) => key;
            public string GetOr(string key, string fallback) => fallback;
            public string Get(string key, params object[] args) => key;

            public bool TryGetTemplate(string key, string languageCode, out string text)
            {
                text = null;
                return false;
            }

            public IReadOnlyList<string> KeysWithPrefix(string prefix) => new List<string>();
        }
    }
}
