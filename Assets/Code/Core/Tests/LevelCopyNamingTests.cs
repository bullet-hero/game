using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Localization;
using NUnit.Framework;
using UniRx;

namespace BH.Core.Tests
{
    // Naming a copy is three separate decisions, and each has a way of going wrong that only shows
    // up on somebody else's data: the wrong language for a name that carries several, a number that
    // collides with a copy already made, and a name at the length limit that the suffix pushes past
    // it - producing a copy that fails validation the moment it is saved.
    public class LevelCopyNamingTests
    {
        private sealed class Text : ILocalizedText
        {
            private readonly Dictionary<string, string> _current = new(StringComparer.Ordinal);
            private readonly Dictionary<string, string> _perLanguage = new(StringComparer.Ordinal);

            public IObservable<Unit> LanguageChanged => new Subject<Unit>();
            public IReadOnlyList<string> AvailableLanguages { get; } = new List<string> { "en", "ru" };
            public string CurrentLanguage => "en";

            public Text()
            {
                _current[LevelCopyNaming.SuffixKey] = "{0} (copy)";
                _current[LevelCopyNaming.NumberedSuffixKey] = "{0} (copy {1})";
                _perLanguage["en/" + LevelCopyNaming.SuffixKey] = "{0} (copy)";
                _perLanguage["ru/" + LevelCopyNaming.SuffixKey] = "{0} (копия)";
                _perLanguage["en/" + LevelCopyNaming.NumberedSuffixKey] = "{0} (copy {1})";
                _perLanguage["ru/" + LevelCopyNaming.NumberedSuffixKey] = "{0} (копия {1})";
            }

            // What the real service does to a Smart entry resolved with no arguments: every
            // placeholder formats into nothing. Naming a copy through this is the defect that
            // produced " (copy)" with no name in front of it.
            public bool TryGet(string key, out string text)
            {
                text = null;
                if (!_current.TryGetValue(key, out var raw)) return false;

                text = string.Format(raw, string.Empty, string.Empty);
                return true;
            }

            public bool TryGetTemplate(string key, string languageCode, out string text)
                => languageCode == null
                    ? _current.TryGetValue(key, out text)
                    : _perLanguage.TryGetValue(languageCode + "/" + key, out text);

            public string Get(string key) => TryGet(key, out var text) ? text : key;
            public string GetOr(string key, string fallback) => TryGet(key, out var text) ? text : fallback;

            public string Get(string key, params object[] args)
                => _current.TryGetValue(key, out var raw) ? string.Format(raw, args) : key;

            public IReadOnlyList<string> KeysWithPrefix(string prefix) => new List<string>();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_PlainName_TakesTheCurrentLanguage()
        {
            var copy = (StringValue)LevelCopyNaming.Apply(new StringValue { Value = "Volcano" }, new Text(), 1);
            Assert.AreEqual("Volcano (copy)", copy.Value);
        }

        // THE ONE THIS EXISTS FOR: each language is suffixed in ITSELF. A Russian name must not read
        // "Вулкан (copy)" because the player happens to be running the game in English - the name
        // belongs to the level, not to whoever is looking at it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_LocalizedName_SuffixesEachLanguageInItsOwn()
        {
            var name = new StringLocalized(
                new StringLanguage("en", "Volcano"),
                new StringLanguage("ru", "Вулкан"));

            var copy = (StringLocalized)LevelCopyNaming.Apply(name, new Text(), 1);

            Assert.AreEqual("Volcano (copy)", copy.Strings[0].Value);
            Assert.AreEqual("Вулкан (копия)", copy.Strings[1].Value);
        }

        // A language the game does not ship falls back to the current locale rather than to nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_LanguageTheGameDoesNotShip_FallsBackToTheCurrentOne()
        {
            var name = new StringLocalized(new StringLanguage("ja", "火山"));

            var copy = (StringLocalized)LevelCopyNaming.Apply(name, new Text(), 1);

            Assert.AreEqual("火山 (copy)", copy.Strings[0].Value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Apply_SecondCopy_IsNumbered()
        {
            var copy = (StringValue)LevelCopyNaming.Apply(new StringValue { Value = "Volcano" }, new Text(), 2);
            Assert.AreEqual("Volcano (copy 2)", copy.Value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveFreeNumber_SkipsTheNamesAlreadyTaken()
        {
            var taken = new List<string> { "Volcano (copy)", "Volcano (copy 2)" };

            Assert.AreEqual(3, LevelCopyNaming.ResolveFreeNumber("Volcano", new Text(), taken));
            Assert.AreEqual(1, LevelCopyNaming.ResolveFreeNumber("Other", new Text(), taken));
            Assert.AreEqual(1, LevelCopyNaming.ResolveFreeNumber("Volcano", new Text(), new List<string>()));
        }

        // StringLanguage.Value carries [RuleStringMax(MaxGameString)], so a name already at the
        // limit would otherwise produce a copy that no longer validates.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Format_NameAtTheLimit_StaysWithinIt()
        {
            var name = new string('x', ValueRules.MaxGameString);

            var copy = LevelCopyNaming.Format("{0} (copy)", name, 1);

            Assert.LessOrEqual(copy.Length, ValueRules.MaxGameString);
            Assert.IsTrue(copy.EndsWith(" (copy)"), "the suffix survives, the name is what gives way");
        }

        // Trimming the COMPOSED string could cut a surrogate pair in half and leave half a character
        // at the end; trimming the input cannot.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Format_NameEndingInASurrogatePair_IsNotSplit()
        {
            var name = new string('x', ValueRules.MaxGameString - 8) + "🌋🌋";

            var copy = LevelCopyNaming.Format("{0} (copy)", name, 1);

            Assert.LessOrEqual(copy.Length, ValueRules.MaxGameString);
            foreach (var c in copy)
                Assert.IsFalse(char.IsHighSurrogate(c) && copy.IndexOf(c) == copy.Length - 8,
                    "a lone high surrogate would not be a character at all");
            Assert.IsTrue(copy.EndsWith(" (copy)"));
        }
    }
}