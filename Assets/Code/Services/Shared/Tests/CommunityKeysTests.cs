using BH.Services.Shared.Build;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> The keys a community link's texts are derived from stay inside the key grammar. </summary>
    public class CommunityKeysTests
    {
        [TestCase("discord")]
        [TestCase("github-sdk")]
        [TestCase("bug-report")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DerivedKeys_AreValid(string id)
        {
            Assert.IsTrue(LocalizationKeyFormat.IsValid(CommunityKeys.Title(id), out var titleReason), titleReason);
            Assert.IsTrue(LocalizationKeyFormat.IsValid(CommunityKeys.Description(id), out var bodyReason), bodyReason);
        }

        // The id reaches the key untouched, so an id nobody validated is a malformed key nothing
        // would report until the audit ran - an asset field has no compiler behind it.
        [TestCase("Discord")]
        [TestCase("github_sdk")]
        [TestCase("-discord")]
        [TestCase("")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValidId_RejectsAnIdThatWouldBreakTheGrammar(string id)
        {
            Assert.IsFalse(CommunityKeys.IsValidId(id, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Keys_CarryTheScopeAndDomain()
        {
            Assert.AreEqual("editor-settings_community_discord-title", CommunityKeys.Title("discord"));
            Assert.AreEqual("editor-settings_community_discord-description", CommunityKeys.Description("discord"));
        }
    }
}
