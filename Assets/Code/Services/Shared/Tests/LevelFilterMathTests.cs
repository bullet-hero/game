using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Utils.Performance;
using BH.Services.Shared.Levels;
using BH.Services.Shared.Statistics;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // EVERY GROUP OF THE FILTERS WINDOW, one rule at a time and then the edges between them. The window
    // applies live, so a wrong answer here is a level that silently vanishes from somebody's list.
    [TestFixture]
    internal class LevelFilterMathTests
    {
        private static readonly DateTime Now = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);

        private static LevelFacts Facts(string source = "local", bool unread = false, bool newer = false,
            LevelAiFilter ai = LevelAiFilter.Unspecified, float duration = 90f,
            AgeRating age = AgeRating.Everyone, bool @protected = false, IReadOnlyList<string> tags = null,
            LevelProgressBadge? badge = null, PerformanceBand performance = PerformanceBand.Unknown)
            => new(source, unread, newer, ai, duration, age, 0, @protected, tags,
                badge.HasValue, badge ?? default, performance);

        private static LevelProgressBadge Played(int clears = 0, bool unassisted = false,
            DateTime lastPlayed = default)
            => new(0.5f, 3, clears, unassisted, lastPlayed);

        private static bool Matches(LevelFilter filter, in LevelFacts facts, bool hasProgress = true)
            => LevelFilterMath.Matches(filter, facts, hasProgress, Now);

        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        [TestCase(true)]
        [TestCase(false)]
        public void Default_PassesAPlainLevel(bool hasProgress)
        {
            Assert.IsTrue(Matches(new LevelFilter(), Facts(), hasProgress));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Performance_EachBandIsItsOwnBit_AndUnknownIsOneOfThem()
        {
            var filter = new LevelFilter { Performance = LevelPerformanceFilter.Holds | LevelPerformanceFilter.Unknown };

            Assert.IsTrue(Matches(filter, Facts(performance: PerformanceBand.Holds)));
            Assert.IsTrue(Matches(filter, Facts(performance: PerformanceBand.Unknown)));
            Assert.IsFalse(Matches(filter, Facts(performance: PerformanceBand.Tight)));
            Assert.IsFalse(Matches(filter, Facts(performance: PerformanceBand.Drops)));
            Assert.IsFalse(Matches(filter, Facts(performance: PerformanceBand.SevereDrops)));
            Assert.IsFalse(Matches(filter, Facts(performance: PerformanceBand.DoesNotHold)));
            Assert.AreEqual(1, filter.ActiveCount(false));

            filter.Reset();
            Assert.AreEqual(LevelPerformanceFilter.All, filter.Performance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Source_MutedHidesOnlyItsOwn()
        {
            var filter = new LevelFilter();
            filter.MutedSources.Add("builtin");

            Assert.IsFalse(Matches(filter, Facts("builtin")));
            Assert.IsTrue(Matches(filter, Facts("local")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Newer_HiddenOnlyWhenAsked()
        {
            var filter = new LevelFilter();
            Assert.IsTrue(Matches(filter, Facts(newer: true)));

            filter.HideNewer = true;
            Assert.IsFalse(Matches(filter, Facts(newer: true)));
            Assert.IsTrue(Matches(filter, Facts()));
        }

        // Nothing of an unread level was read, so no metadata group may judge it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Unread_SkipsEveryMetadataGroup()
        {
            var filter = new LevelFilter { Ai = LevelAiFilter.Yes, MinSeconds = 60, IncludeUnknownDuration = false };
            filter.RequiredTags.Add("hard");

            Assert.IsTrue(Matches(filter, Facts(unread: true, newer: true, duration: 0f)));
        }

        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        [TestCase(LevelAiFilter.Yes)]
        [TestCase(LevelAiFilter.No)]
        [TestCase(LevelAiFilter.Unspecified)]
        public void Ai_SingleBitPassesOnlyItsOwn(LevelAiFilter mask)
        {
            var filter = new LevelFilter { Ai = mask };

            foreach (var level in new[] { LevelAiFilter.Yes, LevelAiFilter.No, LevelAiFilter.Unspecified })
                Assert.AreEqual(level == mask, Matches(filter, Facts(ai: level)), level.ToString());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Length_UnknownPassesWithNoBounds()
        {
            var filter = new LevelFilter { IncludeUnknownDuration = false };
            Assert.IsTrue(Matches(filter, Facts(duration: 0f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Length_UnknownFollowsItsToggleUnderABound()
        {
            var filter = new LevelFilter { MaxSeconds = 120 };
            Assert.IsTrue(Matches(filter, Facts(duration: 0f)));
            Assert.IsTrue(Matches(filter, Facts(duration: float.NaN)));

            filter.IncludeUnknownDuration = false;
            Assert.IsFalse(Matches(filter, Facts(duration: 0f)));
            Assert.IsFalse(Matches(filter, Facts(duration: float.MaxValue)));
        }

        // 119.9 s reads 1:59 on the card, so a bound of 1:59 lets it through.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Length_ComparesFlooredSeconds()
        {
            var filter = new LevelFilter { MaxSeconds = 119 };
            Assert.IsTrue(Matches(filter, Facts(duration: 119.9f)));
            Assert.IsFalse(Matches(filter, Facts(duration: 120f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Length_MinIsInclusive()
        {
            var filter = new LevelFilter { MinSeconds = 60 };
            Assert.IsTrue(Matches(filter, Facts(duration: 60f)));
            Assert.IsFalse(Matches(filter, Facts(duration: 59.9f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Age_CapsAndUnratedFollowsItsToggle()
        {
            var filter = new LevelFilter { MaxAge = AgeRating.Age12 };
            Assert.IsTrue(Matches(filter, Facts(age: AgeRating.Age12)));
            Assert.IsFalse(Matches(filter, Facts(age: AgeRating.Age16)));
            Assert.IsTrue(Matches(filter, Facts(age: AgeRating.Unrated)));

            filter.IncludeUnrated = false;
            Assert.IsFalse(Matches(filter, Facts(age: AgeRating.Unrated)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Protected_HiddenOnlyWhenAsked()
        {
            var filter = new LevelFilter();
            Assert.IsTrue(Matches(filter, Facts(@protected: true)));

            filter.HideProtected = true;
            Assert.IsFalse(Matches(filter, Facts(@protected: true)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Tags_ExclusionIgnoresCase()
        {
            var filter = new LevelFilter();
            filter.ExcludedTags.Add("hard");

            Assert.IsFalse(Matches(filter, Facts(tags: new[] { "Hard" })));
            Assert.IsTrue(Matches(filter, Facts(tags: new[] { "Easy" })));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Tags_UntaggedPassesExclusionAndFailsRequirement()
        {
            var excluding = new LevelFilter();
            excluding.ExcludedTags.Add("hard");
            Assert.IsTrue(Matches(excluding, Facts()));

            var requiring = new LevelFilter();
            requiring.RequiredTags.Add("hard");
            Assert.IsFalse(Matches(requiring, Facts()));
            Assert.IsFalse(Matches(requiring, Facts(tags: Array.Empty<string>())));
        }

        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        [TestCase(LevelTagMode.All, false)]
        [TestCase(LevelTagMode.Any, true)]
        public void Tags_ModeDecidesAPartialMatch(LevelTagMode mode, bool expected)
        {
            var filter = new LevelFilter { TagMode = mode };
            filter.RequiredTags.Add("hard");
            filter.RequiredTags.Add("music");

            Assert.AreEqual(expected, Matches(filter, Facts(tags: new[] { "HARD", "remix" })));
            Assert.IsTrue(Matches(filter, Facts(tags: new[] { "Music", "Hard" })));
        }

        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        [TestCase(LevelProgressFilter.Unplayed)]
        [TestCase(LevelProgressFilter.Started)]
        [TestCase(LevelProgressFilter.Cleared)]
        [TestCase(LevelProgressFilter.ClearedByBot)]
        public void Progress_EachClassPassesOnlyItsOwnBit(LevelProgressFilter mask)
        {
            var filter = new LevelFilter { Progress = mask };
            var cases = new (LevelProgressFilter State, LevelFacts Facts)[]
            {
                (LevelProgressFilter.Unplayed, Facts()),
                (LevelProgressFilter.Unplayed, Facts(badge: default(LevelProgressBadge))),
                (LevelProgressFilter.Started, Facts(badge: Played())),
                (LevelProgressFilter.Cleared, Facts(badge: Played(1, true))),
                (LevelProgressFilter.ClearedByBot, Facts(badge: Played(1, false))),
            };

            foreach (var (state, facts) in cases)
                Assert.AreEqual(state == mask, Matches(filter, facts), state.ToString());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Progress_IgnoredWithoutAProgressSource()
        {
            var filter = new LevelFilter { Progress = LevelProgressFilter.Cleared, Recent = LevelRecentWindow.Day };
            Assert.IsTrue(Matches(filter, Facts(), false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Recent_WeekWindow()
        {
            var filter = new LevelFilter { Recent = LevelRecentWindow.Week };

            Assert.IsTrue(Matches(filter, Facts(badge: Played(lastPlayed: Now.AddDays(-6)))));
            Assert.IsFalse(Matches(filter, Facts(badge: Played(lastPlayed: Now.AddDays(-8)))));
            Assert.IsFalse(Matches(filter, Facts()));
        }
    }
}
