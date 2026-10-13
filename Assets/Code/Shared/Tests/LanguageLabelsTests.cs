using BH.Shared.Localization;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    public class LanguageLabelsTests
    {
        [TestCase("zh", "简体中文 (zh)")]
        [TestCase("zh-Hans", "简体中文 (zh-Hans)")]
        [TestCase("zh-Hant", "繁體中文 (zh-Hant)")]
        [TestCase("zh-TW", "繁體中文 (zh-TW)")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Of_TwoChineseRows_AreToldApartByScript(string code, string expected)
        {
            Assert.AreEqual(expected, LanguageLabels.Of(code));
        }

        [TestCase("ja", "日本語 (ja)")]
        [TestCase("ja-JP", "日本語 (ja-JP)")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Of_Japanese_IsNotReadAsChinese(string code, string expected)
        {
            Assert.AreEqual(expected, LanguageLabels.Of(code));
        }

        [TestCase("ko", "한국어 (ko)")]
        [TestCase("ko-KR", "한국어 (ko-KR)")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Of_Korean_IsNamedInHangul(string code, string expected)
        {
            Assert.AreEqual(expected, LanguageLabels.Of(code));
        }

        [TestCase("es", "Español (es)")]
        [TestCase("es-ES", "Español (es-ES)")]
        [TestCase("es-419", "Español (es-419)")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Of_Spanish_IsCapitalised(string code, string expected)
        {
            Assert.AreEqual(expected, LanguageLabels.Of(code));
        }
    }
}