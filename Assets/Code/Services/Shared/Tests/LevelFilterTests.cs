using BH.SDK.Models.Enums.Meta;
using BH.Services.Shared.Levels;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // WHAT THE BAR AND THE WINDOW EACH OWN. Reset and the count both act on the window's groups only;
    // the bar's controls say what they are doing by being on screen.
    [TestFixture]
    internal class LevelFilterTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Reset_LeavesTheBarAlone()
        {
            var filter = new LevelFilter
            {
                Query = "abc", Sort = LevelSort.Title, Reversed = true,
                Ai = LevelAiFilter.No, MinSeconds = 30, HideProtected = true, MaxAge = AgeRating.Age6,
            };
            filter.MutedSources.Add("builtin");
            filter.RequiredTags.Add("hard");

            filter.Reset();

            Assert.AreEqual("abc", filter.Query);
            Assert.AreEqual(LevelSort.Title, filter.Sort);
            Assert.IsTrue(filter.Reversed);
            Assert.IsTrue(filter.MutedSources.Contains("builtin"));
            Assert.AreEqual(0, filter.ActiveCount(true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ActiveCount_CountsGroups()
        {
            var filter = new LevelFilter();
            Assert.AreEqual(0, filter.ActiveCount(true));

            filter.Ai = LevelAiFilter.Yes;
            filter.MinSeconds = 60;
            filter.MaxSeconds = 120;
            Assert.AreEqual(2, filter.ActiveCount(true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ActiveCount_ProgressGroupsNeedAProgressSource()
        {
            var filter = new LevelFilter { Progress = LevelProgressFilter.Cleared, Recent = LevelRecentWindow.Week };

            Assert.AreEqual(0, filter.ActiveCount(false));
            Assert.AreEqual(2, filter.ActiveCount(true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ActiveCount_TagModeAloneIsNotAFilter()
        {
            var filter = new LevelFilter { TagMode = LevelTagMode.Any };
            Assert.AreEqual(0, filter.ActiveCount(true));
        }
    }
}
