using System;
using System.Collections.Generic;
using BH.Shared.Localization;
using BH.Shared.Utils;
using NUnit.Framework;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Shared.Tests
{
    // The two things worth pinning about text built in C#: it follows a language change, and it
    // stops following an element that is gone. Everything else here is arithmetic on key strings.

    [TestFixture]
    public class LocalizedBinderTests
    {
        private enum TestWrapMode
        {
            Clamp,
            PingPong,
            Loop,
        }

        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        [TestCase("PingPong", ExpectedResult = "ping-pong")]
        [TestCase("Clamp", ExpectedResult = "clamp")]
        [TestCase("MSAA", ExpectedResult = "msaa")]
        [TestCase("MsaaMode", ExpectedResult = "msaa-mode")]
        [TestCase("T32", ExpectedResult = "t32")]
        [TestCase("", ExpectedResult = "")]
        public string ToKebabCase_SplitsOnWordBoundariesOnly(string name) => EnumKeys.ToKebabCase(name);

        // An acronym must not become one segment per letter: "MSAAMode" is two words, and a key of
        // "m-s-a-a-mode" would be both unreadable and a different key from the one anyone writing
        // the table by hand would guess.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Key_SatisfiesTheProjectKeyGrammar()
        {
            var key = EnumKeys.Key(TestWrapMode.PingPong);

            Assert.AreEqual("enum_test-wrap-mode_ping-pong", key);
            Assert.IsTrue(LocalizationKeyFormat.IsValid(key, out var reason), reason);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BindText_AppliesImmediately_AndAgainOnLanguageChange()
        {
            var text = new FakeText();
            text.Set("menu_common_play", "Play");

            using var binder = new LocalizedBinder(text);
            var label = new Label();
            binder.BindText(label, "menu_common_play");

            Assert.AreEqual("Play", label.text);

            text.Set("menu_common_play", "Играть");
            text.ChangeLanguage();

            Assert.AreEqual("Играть", label.text);
        }

        // A miss must stay legible rather than blank: a label showing its key is a bug report, an
        // empty one is a layout that silently collapsed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BindText_MissingKey_ShowsTheKey()
        {
            using var binder = new LocalizedBinder(new FakeText());
            var label = new Label();

            binder.BindText(label, "menu_common_absent");

            Assert.AreEqual("menu_common_absent", label.text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BindLabel_WritesTheFieldLabel_NotItsValue()
        {
            var text = new FakeText();
            text.Set("settings_audio_volume", "Volume");

            using var binder = new LocalizedBinder(text);
            var field = new Slider();
            binder.BindLabel(field, "settings_audio_volume");

            Assert.AreEqual("Volume", field.label);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Unbind_StopsFollowingTheLanguage()
        {
            var text = new FakeText();
            text.Set("menu_common_play", "Play");

            using var binder = new LocalizedBinder(text);
            var label = new Label();
            binder.BindText(label, "menu_common_play");
            binder.Unbind(label);

            text.Set("menu_common_play", "Играть");
            text.ChangeLanguage();

            Assert.AreEqual("Play", label.text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BindText_SmartFormatArguments_AreReEvaluatedOnLanguageChange()
        {
            var text = new FakeText();
            text.Set("editor_history_undo", "Undo {0}");
            var operation = "Move";

            using var binder = new LocalizedBinder(text);
            var label = new Label();
            binder.BindText(label, "editor_history_undo", () => new object[] { operation });

            Assert.AreEqual("Undo Move", label.text);

            text.Set("editor_history_undo", "Отменить {0}");
            operation = "Сдвиг";
            text.ChangeLanguage();

            Assert.AreEqual("Отменить Сдвиг", label.text);
        }

        // The regression the wrapper exists for: with localized choices, reading the value back as
        // TEXT (Enum.Parse over dropdown.value) throws in every language but the one it was written
        // in. The selection is an index, and an index survives translation.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnumDropdown_SelectionSurvivesALanguageChange()
        {
            var text = new FakeText();
            text.Set(EnumKeys.Key(TestWrapMode.Clamp), "Clamp");
            text.Set(EnumKeys.Key(TestWrapMode.PingPong), "Ping Pong");
            text.Set(EnumKeys.Key(TestWrapMode.Loop), "Loop");

            var field = new DropdownField();
            using var dropdown = new LocalizedEnumDropdown<TestWrapMode>(field, text);
            using (dropdown.Register())
            {
                dropdown.SetValueWithoutNotify(TestWrapMode.PingPong);
                Assert.AreEqual("Ping Pong", field.value);

                text.Set(EnumKeys.Key(TestWrapMode.Clamp), "Обрезать");
                text.Set(EnumKeys.Key(TestWrapMode.PingPong), "Туда-обратно");
                text.Set(EnumKeys.Key(TestWrapMode.Loop), "Зациклить");
                text.ChangeLanguage();

                Assert.AreEqual(1, field.index);
                Assert.AreEqual("Туда-обратно", field.value);
                Assert.AreEqual(TestWrapMode.PingPong, dropdown.Value.Value);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnumDropdown_MissingKey_FallsBackToTheMemberName()
        {
            var field = new DropdownField();
            using var dropdown = new LocalizedEnumDropdown<TestWrapMode>(field, new FakeText());
            using (dropdown.Register())
            {
                CollectionAssert.AreEqual(new[] { "Clamp", "PingPong", "Loop" }, field.choices);
            }
        }

        // A subset is what several inspectors offer, and the index must address the OFFERED list
        // rather than the enum - otherwise a subset silently selects the wrong member.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnumDropdown_Subset_IndexesTheOfferedValues()
        {
            var field = new DropdownField();
            var offered = new[] { TestWrapMode.Clamp, TestWrapMode.Loop };
            using var dropdown = new LocalizedEnumDropdown<TestWrapMode>(field, new FakeText(), offered);
            using (dropdown.Register())
            {
                dropdown.SetValueWithoutNotify(TestWrapMode.Loop);

                Assert.AreEqual(1, field.index);
                Assert.AreEqual(TestWrapMode.Loop, dropdown.Value.Value);
            }
        }

        private sealed class FakeText : ILocalizedText
        {
            private readonly Dictionary<string, string> _entries = new();
            private readonly Subject<Unit> _changed = new();

            public IObservable<Unit> LanguageChanged => _changed;

            /// <summary> What a fake ships. Empty unless a test says otherwise - nothing here reads
            /// it, and a fake answering a question nobody asked is a fake that can lie. </summary>
            public IReadOnlyList<string> AvailableLanguages { get; set; } = new List<string>();
            public string CurrentLanguage { get; set; }

            public void Set(string key, string text) => _entries[key] = text;
            public void ChangeLanguage() => _changed.OnNext(Unit.Default);

            /// <summary> Nothing bound to a UI element reads a language other than the current one,
            /// so this always misses - a caller falls back exactly as it would in a build. </summary>
            public bool TryGetTemplate(string key, string languageCode, out string text)
            {
                text = null;
                return false;
            }

            public bool TryGet(string key, out string text)
            {
                text = null;
                if (string.IsNullOrEmpty(key)) return false;
                return _entries.TryGetValue(key, out text) && !string.IsNullOrEmpty(text);
            }

            public string Get(string key) => TryGet(key, out var text) ? text : key;

            public string GetOr(string key, string fallback) => TryGet(key, out var text) ? text : fallback;

            public string Get(string key, params object[] args)
                => TryGet(key, out var text) ? string.Format(text, args) : key;

            public IReadOnlyList<string> KeysWithPrefix(string prefix)
            {
                var found = new List<string>();
                foreach (var key in _entries.Keys)
                    if (key.StartsWith(prefix, StringComparison.Ordinal))
                        found.Add(key);
                found.Sort(StringComparer.Ordinal);
                return found;
            }
        }
    }
}
