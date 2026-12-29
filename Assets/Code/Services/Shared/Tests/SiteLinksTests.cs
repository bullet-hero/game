using BH.Services.Shared.Build;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> The update window's link: one address, the language normalised to a page the site has,
    /// and only https ever handed to the browser. </summary>
    public class SiteLinksTests
    {
        [TestCase("en", "https://bullethero.vertoker.net/en/download")]
        [TestCase("ru", "https://bullethero.vertoker.net/ru/download")]
        [TestCase("ru-RU", "https://bullethero.vertoker.net/ru/download")]
        [TestCase("RU", "https://bullethero.vertoker.net/ru/download")]
        [TestCase("uk", "https://bullethero.vertoker.net/en/download")]
        [TestCase("zh", "https://bullethero.vertoker.net/zh/download")]
        [TestCase("zh-Hans", "https://bullethero.vertoker.net/zh/download")]
        [TestCase("zh-CN", "https://bullethero.vertoker.net/zh/download")]
        [TestCase("zh-Hant", "https://bullethero.vertoker.net/zh-Hant/download")]
        [TestCase("zh-TW", "https://bullethero.vertoker.net/zh-Hant/download")]
        [TestCase("zh-HK", "https://bullethero.vertoker.net/zh-Hant/download")]
        [TestCase("ja", "https://bullethero.vertoker.net/ja/download")]
        [TestCase("ja-JP", "https://bullethero.vertoker.net/ja/download")]
        [TestCase("ko", "https://bullethero.vertoker.net/ko/download")]
        [TestCase("ko-KR", "https://bullethero.vertoker.net/ko/download")]
        [TestCase("es", "https://bullethero.vertoker.net/es/download")]
        [TestCase("es-ES", "https://bullethero.vertoker.net/es/download")]
        [TestCase("es-419", "https://bullethero.vertoker.net/es/download")]
        [TestCase("fr", "https://bullethero.vertoker.net/fr/download")]
        [TestCase("fr-FR", "https://bullethero.vertoker.net/fr/download")]
        [TestCase("fr-CA", "https://bullethero.vertoker.net/fr/download")]
        [TestCase("pt", "https://bullethero.vertoker.net/pt/download")]
        [TestCase("pt-BR", "https://bullethero.vertoker.net/pt/download")]
        [TestCase("de", "https://bullethero.vertoker.net/de/download")]
        [TestCase("de-DE", "https://bullethero.vertoker.net/de/download")]
        [TestCase("", "https://bullethero.vertoker.net/en/download")]
        [TestCase(null, "https://bullethero.vertoker.net/en/download")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Download_IsTheSitePageForAShippedLanguage_EnglishOtherwise(string language, string expected)
        {
            Assert.AreEqual(expected, SiteLinks.Download(language));
        }

        [TestCase("ru-RU", "https://bullethero.vertoker.net/ru/notes/game-privacy-policy")]
        [TestCase("en", "https://bullethero.vertoker.net/en/notes/game-privacy-policy")]
        [TestCase("uk", "https://bullethero.vertoker.net/en/notes/game-privacy-policy")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Note_GamePrivacyPolicy_IsTheNoteForAShippedLanguage(string language, string expected)
        {
            Assert.AreEqual(expected, SiteLinks.Note(language, SiteLinks.GamePrivacyPolicy));
        }

        [TestCase("http://bullethero.vertoker.net/")]
        [TestCase("file:///C:/Windows")]
        [TestCase("hint_settings_general")]
        [TestCase("")]
        [TestCase(null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Open_DropsAnythingThatIsNotHttps(string url)
        {
            Assert.IsFalse(SiteLinks.Open(url));
        }
    }
}