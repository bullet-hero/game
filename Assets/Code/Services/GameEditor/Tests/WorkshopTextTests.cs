using System.Collections.Generic;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Services;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The language a Workshop item's title goes up in: the setting's first choice, then the author's,
    // then English, then the first one written - and why each step was passed over.

    /// <summary> WorkshopText's order and pick. </summary>
    public class WorkshopTextTests
    {
        private static StringLocalized Localized(params (string Code, string Value)[] entries)
        {
            var list = new List<StringLanguage>();
            foreach (var (code, value) in entries) list.Add(new StringLanguage { LanguageCode = code, Value = value });
            return new StringLocalized(list);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EnglishFirst_WinsOverTheAuthorsLanguage()
        {
            var order = WorkshopText.Order(WorkshopText.English, "ru");
            var text = WorkshopText.Pick(Localized(("ru", "Уровень"), ("en", "Level")), order, out var language, null);

            Assert.AreEqual("Level", text);
            Assert.AreEqual("en", language);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AMissingLanguage_IsNoted_AndTheNextStepIsTaken()
        {
            var notes = new List<string>();
            var text = WorkshopText.Pick(Localized(("ru", "Уровень")), WorkshopText.Order("en", "ru"), out var language, notes);

            Assert.AreEqual("Уровень", text);
            Assert.AreEqual("ru", language);
            CollectionAssert.AreEqual(new[] { "no 'en'" }, notes);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoKnownLanguage_FallsBackToTheFirstWritten()
        {
            var notes = new List<string>();
            var text = WorkshopText.Pick(Localized(("de", ""), ("ja", "レベル")), WorkshopText.Order("en", "ru"),
                out var language, notes);

            Assert.AreEqual("レベル", text);
            Assert.AreEqual("ja", language);
            Assert.AreEqual(3, notes.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APlainText_IsTakenAsWritten()
        {
            var notes = new List<string>();
            Assert.AreEqual("Level", WorkshopText.Pick(new StringValue("Level"), WorkshopText.Order("en", "ru"),
                out var language, notes));
            Assert.IsNull(language);
            CollectionAssert.AreEqual(new[] { "not localized, taken as written" }, notes);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheOrder_DropsRepeats_AndMatchesByBaseLanguage()
        {
            CollectionAssert.AreEqual(new[] { "zh-Hans", "en" }, WorkshopText.Order("zh-Hans", "zh"));
            Assert.IsTrue(WorkshopText.SameLanguage("pt", "pt-BR"));
        }
    }
}
