using BH.Services.Shared.Build;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    [TestFixture]
    public class CommunityLinkUrlTests
    {
        private const string Fallback = "https://bullethero.vertoker.net/en/docs";
        private const string Russian = "https://bullethero.vertoker.net/ru/docs";

        private CommunityLinkAsset _link;

        [SetUp]
        public void SetUp()
        {
            _link = ScriptableObject.CreateInstance<CommunityLinkAsset>();
            var so = new SerializedObject(_link);
            so.FindProperty("_id").stringValue = "docs";
            so.FindProperty("_url").stringValue = Fallback;

            var urls = so.FindProperty("_localizedUrls");
            urls.arraySize = 2;
            urls.GetArrayElementAtIndex(0).FindPropertyRelative("_languageCode").stringValue = "ru";
            urls.GetArrayElementAtIndex(0).FindPropertyRelative("_url").stringValue = Russian;
            urls.GetArrayElementAtIndex(1).FindPropertyRelative("_languageCode").stringValue = "de";
            urls.GetArrayElementAtIndex(1).FindPropertyRelative("_url").stringValue = " ";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_link);

        [TestCase("ru", Russian, TestName = "UrlFor_ALanguageWithAnEntry_ReturnsItsOwnAddress")]
        [TestCase("en", Fallback, TestName = "UrlFor_ALanguageWithoutAnEntry_ReturnsTheFallback")]
        [TestCase("de", Fallback, TestName = "UrlFor_ABlankEntry_ReturnsTheFallback")]
        [TestCase(null, Fallback, TestName = "UrlFor_NoLanguage_ReturnsTheFallback")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UrlFor_PicksTheLanguagesAddress(string language, string expected)
        {
            Assert.AreEqual(expected, _link.UrlFor(language));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryShippedLocale_HasADocsAddressInItsOwnLanguage()
        {
            var docs = AssetDatabase.LoadAssetAtPath<CommunityLinkAsset>(
                "Assets/Settings/Build/CommunityLink_docs.asset");
            Assert.IsNotNull(docs, "CommunityLink_docs.asset is missing.");

            // zh-Hans is what a Simplified device reports while the setting follows the system.
            foreach (var language in new[] { "en", "ru", "zh", "zh-Hans", "zh-Hant", "ja", "ko", "es", "pt", "de", "fr" })
                Assert.AreEqual(SiteLinks.Base + SiteLinks.SiteLanguage(language) + "/docs", docs.UrlFor(language),
                    language);

            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(BuildSpec),
                         new[] { "Assets/Settings/Build Specs" }))
            {
                var spec = AssetDatabase.LoadAssetAtPath<BuildSpec>(AssetDatabase.GUIDToAssetPath(guid));
                CollectionAssert.Contains(spec.CommunityLinks, docs, $"{spec.name} does not link the docs.");
            }
        }
    }
}