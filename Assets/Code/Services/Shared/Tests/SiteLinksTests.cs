using BH.Services.Shared.Build;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> The update window's link: one address, the language normalised to a page the site has,
    /// and only https ever handed to the browser. </summary>
    public class SiteLinksTests
    {
        [TestCase("en", "https://bullethero.space/en/download")]
        [TestCase("ru", "https://bullethero.space/ru/download")]
        [TestCase("ru-RU", "https://bullethero.space/ru/download")]
        [TestCase("RU", "https://bullethero.space/ru/download")]
        [TestCase("uk", "https://bullethero.space/en/download")]
        [TestCase("zh", "https://bullethero.space/zh/download")]
        [TestCase("zh-Hans", "https://bullethero.space/zh/download")]
        [TestCase("zh-CN", "https://bullethero.space/zh/download")]
        [TestCase("zh-Hant", "https://bullethero.space/zh-Hant/download")]
        [TestCase("zh-TW", "https://bullethero.space/zh-Hant/download")]
        [TestCase("zh-HK", "https://bullethero.space/zh-Hant/download")]
        [TestCase("ja", "https://bullethero.space/ja/download")]
        [TestCase("ja-JP", "https://bullethero.space/ja/download")]
        [TestCase("ko", "https://bullethero.space/ko/download")]
        [TestCase("ko-KR", "https://bullethero.space/ko/download")]
        [TestCase("es", "https://bullethero.space/es/download")]
        [TestCase("es-ES", "https://bullethero.space/es/download")]
        [TestCase("es-419", "https://bullethero.space/es/download")]
        [TestCase("fr", "https://bullethero.space/fr/download")]
        [TestCase("fr-FR", "https://bullethero.space/fr/download")]
        [TestCase("fr-CA", "https://bullethero.space/fr/download")]
        [TestCase("pt", "https://bullethero.space/pt/download")]
        [TestCase("pt-BR", "https://bullethero.space/pt/download")]
        [TestCase("de", "https://bullethero.space/de/download")]
        [TestCase("de-DE", "https://bullethero.space/de/download")]
        [TestCase("", "https://bullethero.space/en/download")]
        [TestCase(null, "https://bullethero.space/en/download")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Download_IsTheSitePageForAShippedLanguage_EnglishOtherwise(string language, string expected)
        {
            Assert.AreEqual(expected, SiteLinks.Download(language));
        }

        [TestCase("ru-RU", "https://bullethero.space/ru/notes/game-privacy-policy")]
        [TestCase("en", "https://bullethero.space/en/notes/game-privacy-policy")]
        [TestCase("uk", "https://bullethero.space/en/notes/game-privacy-policy")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Note_GamePrivacyPolicy_IsTheNoteForAShippedLanguage(string language, string expected)
        {
            Assert.AreEqual(expected, SiteLinks.Note(language, SiteLinks.GamePrivacyPolicy));
        }

        [TestCase("http://bullethero.space/")]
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