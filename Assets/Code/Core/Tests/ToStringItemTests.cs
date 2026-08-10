using BH.Core.Extensions;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary>
    /// The localized-string fallback chain. A level authored in one language and read in another is
    /// the ordinary case rather than an error, so what matters is that every step of the chain works
    /// and that the last one still shows something.
    /// </summary>
    public class ToStringItemTests
    {
        private static StringLocalized Localized(params (string code, string value)[] entries)
        {
            var localized = new StringLocalized();
            foreach (var (code, value) in entries)
                localized.Strings.Add(new StringLanguage(code, value));
            return localized;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StringValue_IgnoresTheLanguage()
        {
            var value = new StringValue("plain");

            Assert.AreEqual("plain", value.ToStringItem("ru"));
            Assert.AreEqual("plain", value.ToStringItem("en"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ExactCode_Wins()
        {
            var value = Localized(("en", "hello"), ("ru", "привет"));

            Assert.AreEqual("привет", value.ToStringItem("ru"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CodeMatch_IsCaseInsensitive()
        {
            var value = Localized(("EN", "hello"), ("ru", "привет"));

            Assert.AreEqual("hello", value.ToStringItem("en"));
        }

        // A regional variant of the right language beats an unrelated one: an author who wrote one
        // Portuguese meant it for both Brazil and Portugal.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RegionalCode_FallsBackToThePlainLanguage()
        {
            var value = Localized(("en", "hello"), ("pt", "olá"));

            Assert.AreEqual("olá", value.ToStringItem("pt-BR"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ExactRegionalCode_BeatsThePlainLanguage()
        {
            var value = Localized(("pt", "olá"), ("pt-BR", "oi"));

            Assert.AreEqual("oi", value.ToStringItem("pt-BR"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void UnknownLanguage_FallsBackToTheDefaultCode()
        {
            var value = Localized(("ja", "こんにちは"), (ValueRules.DefaultLanguageCode, "hello"));

            Assert.AreEqual("hello", value.ToStringItem("ko"));
        }

        // The last resort, and the reason it exists: a level authored only in one language must still
        // render for everyone else rather than showing a blank line.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoDefaultEither_FallsBackToTheFirstAuthoredEntry()
        {
            var value = Localized(("ja", "こんにちは"), ("ko", "안녕"));

            Assert.AreEqual("こんにちは", value.ToStringItem("de"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoEntriesAtAll_IsEmpty()
        {
            Assert.AreEqual(string.Empty, new StringLocalized().ToStringItem("en"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EmptyLanguage_StillResolvesSomething()
        {
            var value = Localized(("ja", "こんにちは"), ("en", "hello"));

            Assert.AreEqual("hello", value.ToStringItem(string.Empty));
        }
    }
}
