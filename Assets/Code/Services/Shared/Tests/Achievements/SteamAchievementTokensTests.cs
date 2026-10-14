using System.Collections.Generic;
using BH.Services.Editor.Achievements;
using NUnit.Framework;

namespace BH.Services.Shared.Tests.Achievements
{
    public class SteamAchievementTokensTests
    {
        // The shape Steamworks exports: its own numbering, with gaps where an achievement was deleted.
        private const string SteamExport = "\"lang\"\n{\n\t\"Language\"\t\"english\"\n\t\"Tokens\"\n\t{\n" +
                                           "\t\t\"NEW_ACHIEVEMENT_2_0_NAME\"\t\"Learning the ropes\"\n" +
                                           "\t\t\"NEW_ACHIEVEMENT_2_0_DESC\"\t\"Complete the tutorial\"\n" +
                                           "\t\t\"NEW_ACHIEVEMENT_2_3_NAME\"\t\"Author's \\\"test\\\"\"\n" +
                                           "\t\t\"NEW_ACHIEVEMENT_2_3_DESC\"\t\"Clear your own level\"\n" +
                                           "\t}\n}\n";

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Tokens_AreMatchedByEnglishName_NotByOrder()
        {
            var names = SteamAchievementTokens.ParseNames(SteamExport);
            var tokens = SteamAchievementTokens.Map(names, new Dictionary<string, string>
            {
                ["author_test"] = "Author's \"test\"",
                ["tutorial_done"] = "Learning the ropes",
                ["not_created"] = "Nowhere on Steam",
            });

            Assert.AreEqual("NEW_ACHIEVEMENT_2_0", tokens["tutorial_done"]);
            Assert.AreEqual("NEW_ACHIEVEMENT_2_3", tokens["author_test"]);
            Assert.IsFalse(tokens.ContainsKey("not_created"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AWrittenFile_ReadsBackItsOwnTokens()
        {
            var vdf = SteamAchievementTokens.Write("russian", new[]
            {
                ("NEW_ACHIEVEMENT_2_0", "Первый \"урок\"", "Пройдите обучение"),
            });

            StringAssert.Contains("\"Language\"\t\"russian\"", vdf);
            Assert.AreEqual("Первый \"урок\"", SteamAchievementTokens.ParseNames(vdf)["NEW_ACHIEVEMENT_2_0"]);
        }
    }
}
