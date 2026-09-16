using System;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Rules;
using BH.Services.Shared.Statistics;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    [TestFixture]
    public class StatisticsMathTests
    {
        private static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        private static RunSnapshot Run(RunOutcome outcome, int bestFrame = 300, int frameDuration = 600,
            int hits = 0, int deaths = 0, int dashes = 0, int livesLeft = 3, int checkpointRestarts = 0,
            double realSeconds = 10.0, long framesSimulated = 300, double distance = 0.0, int seed = 7,
            BotKind bot = BotKind.None)
            => new(LevelId.NewId(), new RunProfile(3, 100, true, bot), outcome, bestFrame,
                StatisticsMath.ProgressOf(bestFrame, frameDuration), hits, deaths, dashes,
                checkpointRestarts, livesLeft, 0, realSeconds, framesSimulated, distance, seed,
                frameDuration);

        // Frames are given as OFFSETS into the level - F puts one on the timeline - because what
        // the statistics measure is how far a run GOT, not the frame's own number.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        #region Buckets

        // FrameDuration is a COUNT, so the last legal frame is FrameDuration - 1 and has to land in
        // the last bucket rather than one past the end of the array.
        [TestCase(0, 600, 64, 0)]
        [TestCase(599, 600, 64, 63)]
        [TestCase(600, 600, 64, 63)]
        [TestCase(1000, 600, 64, 63)]
        [TestCase(300, 600, 64, 32)]
        [TestCase(-5, 600, 64, 0)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BucketOf_StaysInsideTheHistogram(int frame, int duration, int count, int expected)
        {
            // The case's frame is an OFFSET into the level - what the histogram measures is how far
            // the run got, not the frame's own number.
            Assert.AreEqual(expected, StatisticsMath.BucketOf(F(frame), duration, count));
        }

        // A level with no length is one nothing has measured yet, and there is no honest bucket for
        // it - so the answer is "nowhere" rather than bucket zero, which would pile every such
        // sample onto the start of the level.
        [TestCase(0)]
        [TestCase(-1)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BucketOf_RefusesAnUnmeasuredLevel(int duration)
        {
            Assert.AreEqual(-1, StatisticsMath.BucketOf(10, duration, 64));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BucketOf_NeverLeavesTheArrayForAnyFrame()
        {
            const int duration = 977;
            for (var frame = 0; frame <= duration + 50; frame++)
            {
                var bucket = StatisticsMath.BucketOf(frame, duration, StatisticsRules.BucketCount);
                Assert.GreaterOrEqual(bucket, 0);
                Assert.Less(bucket, StatisticsRules.BucketCount);
            }
        }

        #endregion

        #region Progress

        // The halfway cases are spelled over an ODD length on purpose: progress divides by the span
        // between the first frame and the last, which is one less than the level's own length, so
        // 300 frames into a 601-frame level is the exact middle and 300 into a 600-frame one is not.
        [TestCase(0, 600, 0f)]
        [TestCase(300, 601, 0.5f)]
        [TestCase(599, 600, 1f)]
        [TestCase(600, 600, 1f)]
        [TestCase(900, 600, 1f)]
        [TestCase(-10, 600, 0f)]
        [TestCase(300, 0, 0f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ProgressOf_ClampsToTheLevel(int frame, int duration, float expected)
        {
            Assert.AreEqual(expected, StatisticsMath.ProgressOf(F(frame), duration), 0.0001f);
        }

        // THE 99.9% BUG, PINNED. A playhead is clamped to the last FRAME and never reaches the end
        // boundary, so a run that survived the whole level stands on LastFrameOf - and that has to
        // read as the whole level rather than as one frame short of it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ProgressOf_LastFrameIsTheWholeLevel()
        {
            Assert.AreEqual(1f, StatisticsMath.ProgressOf(FrameRules.LastFrameOf(600), 600), 0.0001f);
            Assert.AreEqual("100.0%",
                StatisticsMath.FormatProgress(StatisticsMath.ProgressOf(FrameRules.LastFrameOf(600), 600)));
        }

        // A one-frame level has no span to divide by, and its only frame is both ends at once.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ProgressOf_OneFrameLevelIsAllOrNothing()
        {
            Assert.AreEqual(1f, StatisticsMath.ProgressOf(FrameRules.MinFrame, 1), 0.0001f);
            Assert.AreEqual(0f, StatisticsMath.ProgressOf(FrameRules.NoFrame, 1), 0.0001f);
        }

        #endregion

        #region Records

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsBetter_FirstRunOfAProfileAlwaysWins()
        {
            Assert.IsTrue(StatisticsMath.IsBetter(null, Run(RunOutcome.Ended)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsBetter_PrefersFurtherFirst()
        {
            var current = new BestRun(0.5f, 300, 0, 0, 3, 1, new Version(1, 0), Now);

            Assert.IsTrue(StatisticsMath.IsBetter(current, Run(RunOutcome.Ended, bestFrame: 400, hits: 9)));
            Assert.IsFalse(StatisticsMath.IsBetter(current, Run(RunOutcome.Ended, bestFrame: 200, hits: 0)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsBetter_ThenFewerHits_ThenMoreLives_ThenFewerDashes()
        {
            var current = new BestRun(0.5f, 300, 5, 10, 2, 1, new Version(1, 0), Now);

            // Same frame, fewer hits.
            Assert.IsTrue(StatisticsMath.IsBetter(current, Run(RunOutcome.Ended, hits: 4, livesLeft: 0)));
            Assert.IsFalse(StatisticsMath.IsBetter(current, Run(RunOutcome.Ended, hits: 6, livesLeft: 3)));

            // Same frame and hits, more lives left.
            Assert.IsTrue(StatisticsMath.IsBetter(current, Run(RunOutcome.Ended, hits: 5, livesLeft: 3)));
            Assert.IsFalse(StatisticsMath.IsBetter(current, Run(RunOutcome.Ended, hits: 5, livesLeft: 1)));

            // Same everything, fewer dashes.
            Assert.IsTrue(StatisticsMath.IsBetter(current,
                Run(RunOutcome.Ended, hits: 5, livesLeft: 2, dashes: 9)));
            Assert.IsFalse(StatisticsMath.IsBetter(current,
                Run(RunOutcome.Ended, hits: 5, livesLeft: 2, dashes: 11)));
        }

        #endregion

        #region Merging into a level file

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MergeRun_CountsEveryAttempt()
        {
            var stats = new LevelStatistics(LevelId.NewId());

            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared), true, Now, new Version(1, 0));
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Ended, deaths: 2, hits: 3), true, Now, new Version(1, 0));
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Restarted), true, Now, new Version(1, 0));

            Assert.AreEqual(3, stats.Attempts);
            Assert.AreEqual(1, stats.Clears);
            Assert.AreEqual(2, stats.Deaths);
            Assert.AreEqual(3, stats.Hits);
            Assert.AreEqual(1, stats.Quits, "A restart is a run the player walked away from");
        }

        // The one thing a restart must never do. LevelStopped fires on a restart exactly as it does
        // on a real ending, so a merge that inferred the outcome would count one here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MergeRun_ARestartIsNeverAClear()
        {
            var stats = new LevelStatistics(LevelId.NewId());

            StatisticsMath.MergeRun(stats, Run(RunOutcome.Restarted, bestFrame: FrameRules.EndBoundaryOf(600)), true, Now,
                new Version(1, 0));

            Assert.AreEqual(1, stats.Attempts);
            Assert.AreEqual(0, stats.Clears);
            Assert.AreEqual(default(DateTime), stats.FirstClearUtc);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MergeRun_BestProgressOnlyEverRises()
        {
            var stats = new LevelStatistics(LevelId.NewId());

            StatisticsMath.MergeRun(stats, Run(RunOutcome.Ended, bestFrame: 500), true, Now, new Version(1, 0));
            Assert.AreEqual(500, stats.BestFrame);

            StatisticsMath.MergeRun(stats, Run(RunOutcome.Ended, bestFrame: 100), true, Now, new Version(1, 0));
            Assert.AreEqual(500, stats.BestFrame, "A worse run must not lower the best");

            StatisticsMath.MergeRun(stats, Run(RunOutcome.Ended, bestFrame: 550), true, Now, new Version(1, 0));
            Assert.AreEqual(550, stats.BestFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MergeRun_FirstClearIsStampedOnce()
        {
            var stats = new LevelStatistics(LevelId.NewId());
            var later = Now.AddDays(1);

            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared), true, Now, new Version(1, 0));
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared), true, later, new Version(1, 0));

            Assert.AreEqual(Now, stats.FirstClearUtc);
            Assert.AreEqual(2, stats.Clears);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MergeRun_FirstPlayedIsStampedOnceAndLastPlayedMoves()
        {
            var stats = new LevelStatistics(LevelId.NewId());
            var later = Now.AddHours(5);

            StatisticsMath.MergeRun(stats, Run(RunOutcome.Ended), true, Now, new Version(1, 0));
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Ended), true, later, new Version(1, 0));

            Assert.AreEqual(Now, stats.FirstPlayedUtc);
            Assert.AreEqual(later, stats.LastPlayedUtc);
        }

        // THE EDITOR RULE. A run launched from the editor plays a level that exists only in memory,
        // so it may count towards how much the level was played and must not touch what it plays
        // like: no record, no best progress, no first clear.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MergeRun_WithoutRecording_TouchesCountersOnly()
        {
            var stats = new LevelStatistics(LevelId.NewId());

            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared, bestFrame: FrameRules.EndBoundaryOf(600), deaths: 1, hits: 2),
                false, Now, new Version(1, 0));

            Assert.AreEqual(1, stats.Attempts);
            Assert.AreEqual(1, stats.Clears);
            Assert.AreEqual(1, stats.Deaths);
            Assert.AreEqual(2, stats.Hits);

            Assert.AreEqual(0, stats.BestFrame, "An editor run must not set a best progress");
            Assert.AreEqual(0f, stats.BestProgress);
            Assert.AreEqual(default(DateTime), stats.FirstClearUtc);
            Assert.AreEqual(0, stats.Records.Count, "An editor run must not file a record");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MergeRun_FilesTheRecordUnderItsOwnProfile()
        {
            var stats = new LevelStatistics(LevelId.NewId());

            var easy = new RunSnapshot(stats.LevelId, new RunProfile(5, 50, true, BotKind.None),
                RunOutcome.Cleared, 600, 1f, 0, 0, 0, 0, 5, 0, 10.0, 600, 0.0, 1, 600);
            var hard = new RunSnapshot(stats.LevelId, new RunProfile(1, 200, false, BotKind.None),
                RunOutcome.Ended, 300, 0.5f, 4, 1, 0, 0, 0, 0, 10.0, 300, 0.0, 2, 600);

            StatisticsMath.MergeRun(stats, easy, true, Now, new Version(1, 0));
            StatisticsMath.MergeRun(stats, hard, true, Now, new Version(1, 0));

            Assert.AreEqual(2, stats.Records.Count);
            Assert.AreEqual(600, stats.GetRecord(easy.Profile).Frame);
            Assert.AreEqual(300, stats.GetRecord(hard.Profile).Frame);
        }

        #endregion

        #region Merging into the global file

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MergeRun_Global_SumsAndTracksTheStreak()
        {
            var global = new GameStatistics();
            var level = LevelId.NewId();

            StatisticsMath.MergeRun(global, Run(RunOutcome.Cleared, deaths: 0, hits: 1, dashes: 4,
                framesSimulated: 600, distance: 12.5), level, 1, Now);
            StatisticsMath.MergeRun(global, Run(RunOutcome.Cleared, deaths: 0, hits: 0, dashes: 2,
                framesSimulated: 600, distance: 7.5), level, 2, Now);

            Assert.AreEqual(2, global.Totals.TotalAttempts);
            Assert.AreEqual(2, global.Totals.TotalClears);
            Assert.AreEqual(1, global.Totals.TotalHits);
            Assert.AreEqual(1200, global.Totals.TotalFramesSimulated);
            Assert.AreEqual(6, global.Avatar.TotalDashes);
            Assert.AreEqual(20.0, global.Avatar.TotalDistanceMoved, 0.0001);
            Assert.AreEqual(2, global.Streaks.CurrentClearStreak);
            Assert.AreEqual(level, global.Streaks.MostPlayedLevelId);
            Assert.AreEqual(2, global.Streaks.MostPlayedAttempts);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MergeRun_Global_ALostRunBreaksTheStreak()
        {
            var global = new GameStatistics();
            var level = LevelId.NewId();

            StatisticsMath.MergeRun(global, Run(RunOutcome.Cleared), level, 1, Now);
            StatisticsMath.MergeRun(global, Run(RunOutcome.Cleared), level, 2, Now);
            StatisticsMath.MergeRun(global, Run(RunOutcome.Ended), level, 3, Now);

            Assert.AreEqual(0, global.Streaks.CurrentClearStreak);
            Assert.AreEqual(2, global.Streaks.LongestClearStreak);
        }

        #endregion

        #region Formatting

        [TestCase(0.0, "0:00")]
        [TestCase(9.4, "0:09")]
        [TestCase(65.0, "1:05")]
        [TestCase(599.0, "9:59")]
        [TestCase(3600.0, "1:00:00")]
        [TestCase(3725.0, "1:02:05")]
        [TestCase(-5.0, "0:00")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatSeconds_GrowsToHoursOnlyWhenItHasTo(double seconds, string expected)
        {
            Assert.AreEqual(expected, StatisticsMath.FormatSeconds(seconds));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatProgress_ClampsToTheLevel()
        {
            Assert.AreEqual("0.0%", StatisticsMath.FormatProgress(-1f));
            Assert.AreEqual("100.0%", StatisticsMath.FormatProgress(2f));
            Assert.AreEqual("50.0%", StatisticsMath.FormatProgress(0.5f));
        }

        #endregion

        #region Badge

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BadgeOf_IsEmptyForALevelNeverPlayed()
        {
            Assert.IsFalse(StatisticsMath.BadgeOf(null).HasValue);
            Assert.IsFalse(StatisticsMath.BadgeOf(new LevelStatistics(LevelId.NewId())).HasValue);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BadgeOf_CarriesTheThreeNumbersACardShows()
        {
            var stats = new LevelStatistics(LevelId.NewId());
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared, bestFrame: FrameRules.EndBoundaryOf(600)), true, Now,
                new Version(1, 0));

            var badge = StatisticsMath.BadgeOf(stats);

            Assert.IsTrue(badge.HasValue);
            Assert.IsTrue(badge.Cleared);
            Assert.AreEqual(1, badge.Attempts);
            Assert.AreEqual(1f, badge.BestProgress, 0.0001f);
        }

        // A BOT CLEAR IS A REAL CLEAR AND A DIFFERENT CARD. The badge has to separate the two, and
        // it can only do so through the records - `Clears` is profile-blind - so these four pin the
        // reading rather than the drawing.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BadgeOf_MarksAClearTheBotDidNotDrive()
        {
            var stats = new LevelStatistics(LevelId.NewId());
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared, bestFrame: FrameRules.EndBoundaryOf(600)), true, Now,
                new Version(1, 0));

            var badge = StatisticsMath.BadgeOf(stats);

            Assert.IsTrue(badge.ClearedUnassisted);
            Assert.IsFalse(badge.ClearedByBotOnly);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BadgeOf_MarksALevelOnlyABotEverFinished()
        {
            var stats = new LevelStatistics(LevelId.NewId());
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared, bestFrame: FrameRules.EndBoundaryOf(600), bot: BotKind.Reflex),
                true, Now, new Version(1, 0));

            var badge = StatisticsMath.BadgeOf(stats);

            Assert.IsTrue(badge.Cleared, "a bot clear is still a clear");
            Assert.IsFalse(badge.ClearedUnassisted);
            Assert.IsTrue(badge.ClearedByBotOnly);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BadgeOf_PrefersTheUnassistedClearWhenBothExist()
        {
            var stats = new LevelStatistics(LevelId.NewId());
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared, bestFrame: FrameRules.EndBoundaryOf(600), bot: BotKind.Reflex),
                true, Now, new Version(1, 0));
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Cleared, bestFrame: FrameRules.EndBoundaryOf(600)), true, Now,
                new Version(1, 0));

            var badge = StatisticsMath.BadgeOf(stats);

            Assert.IsTrue(badge.ClearedUnassisted);
            Assert.IsFalse(badge.ClearedByBotOnly);
        }

        // A record that never reached the end proves nothing about finishing, whoever set it - the
        // full progress is what stands in for an outcome a BestRun does not carry.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClearedUnassisted_IgnoresARecordThatStoppedShort()
        {
            var stats = new LevelStatistics(LevelId.NewId());
            StatisticsMath.MergeRun(stats, Run(RunOutcome.Ended, bestFrame: 300), true, Now,
                new Version(1, 0));

            Assert.IsFalse(StatisticsMath.ClearedUnassisted(stats));
        }

        #endregion
    }
}
