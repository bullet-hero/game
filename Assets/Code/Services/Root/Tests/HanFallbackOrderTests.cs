using BH.Services.Root.Services;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    public class HanFallbackOrderTests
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
        public void IsTraditionalChinese_ReadsScriptThenRegion(string code, bool expected)
        {
            Assert.AreEqual(expected, SettingsApplier.IsTraditionalChinese(code));
        }

        [TestCase("zh", "zh-Hans")]
        [TestCase("zh-Hans", "zh-Hans")]
        [TestCase("zh-CN", "zh-Hans")]
        [TestCase("zh-TW", "zh-Hant")]
        [TestCase("zh-Hant", "zh-Hant")]
        [TestCase("en", null)]
        [TestCase("ja", null)]
        [TestCase("", null)]
        [TestCase(null, null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HanLanguageTag_NamesTheReadersScript(string code, string expected)
        {
            Assert.AreEqual(expected, SettingsApplier.HanLanguageTag(code));
        }
    }
}