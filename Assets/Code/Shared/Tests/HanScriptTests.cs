using BH.Shared.Localization;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    public class HanScriptTests
    {
        [TestCase("zh-Hant", true)]
        [TestCase("zh-hant", true)]
        [TestCase("zh-Hant-TW", true)]
        [TestCase("zh-TW", true)]
        [TestCase("zh-HK", true)]
        [TestCase("zh-MO", true)]
        [TestCase("zh_TW", true)]
        [TestCase("zh", false)]
        [TestCase("zh-Hans", false)]
        [TestCase("zh-CN", false)]
        [TestCase("zh-SG", false)]
        [TestCase("zh-Hans-TW", false)]
        [TestCase("en", false)]
        [TestCase("ja", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsTraditional_ReadsScriptThenRegion(string code, bool expected)
        {
            Assert.AreEqual(expected, HanScript.IsTraditional(code));
        }

        [TestCase("zh", "zh-Hans")]
        [TestCase("zh-Hans", "zh-Hans")]
        [TestCase("zh-CN", "zh-Hans")]
        [TestCase("zh-TW", "zh-Hant")]
        [TestCase("zh-Hant", "zh-Hant")]
        [TestCase("ja", "ja")]
        [TestCase("ja-JP", "ja")]
        [TestCase("JA", "ja")]
        [TestCase("jv", null)]
        [TestCase("ko", null)]
        [TestCase("ko-KR", null)]
        [TestCase("en", null)]
        [TestCase("es", null)]
        [TestCase("fr", null)]
        [TestCase("pt", null)]
        [TestCase("de", null)]
        [TestCase("", null)]
        [TestCase(null, null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Tag_NamesTheReadersScript(string code, string expected)
        {
            Assert.AreEqual(expected, HanScript.Tag(code));
        }

        [TestCase("zh", true)]
        [TestCase("zh-TW", true)]
        [TestCase("ja", true)]
        [TestCase("ja-JP", true)]
        [TestCase("ko", true)]
        [TestCase("ko-KR", true)]
        [TestCase("KO", true)]
        [TestCase("en", false)]
        [TestCase("ru", false)]
        [TestCase("jv", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ReadsCjk_IsHanOrKorean(string code, bool expected)
        {
            Assert.AreEqual(expected, HanScript.ReadsCjk(code));
        }
    }
}