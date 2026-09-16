using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.Services.Shared.Statistics;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Services.Shared.Tests
{
    [TestFixture]
    public class RunAccumulatorTests
    {
        private const int Duration = 600;

        private static RunAccumulator Started(int lives = 3)
        {
            var accumulator = new RunAccumulator();
            accumulator.Begin(LevelId.NewId(), new RunProfile(lives, 100, true, BotKind.None),
                Duration, 42, lives, 0L, 0.0);
            return accumulator;
        }

        // Frames are given as OFFSETS into the level - F puts one on the timeline - because what
        // an accumulator measures is how far a run GOT.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Begin_OpensTheRun()
        {
            var accumulator = new RunAccumulator();
            Assert.IsFalse(accumulator.IsOpen);

            accumulator.Begin(LevelId.NewId(), default, Duration, 1, 3, 0L, 0.0);

            Assert.IsTrue(accumulator.IsOpen);
            Assert.AreEqual(RunOutcome.Open, accumulator.Outcome);
        }

        // TRAP 2, THE HEART OF IT. With the default settings a death rewinds the level to its last
        // checkpoint and play continues, so the playhead goes BACKWARDS inside one run. Progress
        // has to be the furthest point reached, or a player fighting through a hard section would
        // watch their recorded progress fall as they made it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SampleFrame_ProgressIsAMaximum_NotTheLastFrame()
        {
            var accumulator = Started();

            accumulator.SampleFrame(F(100));
            accumulator.SampleFrame(F(500));
            accumulator.SampleFrame(F(120)); // rewound to a checkpoint

            var snapshot = accumulator.Close(RunOutcome.Ended);

            Assert.AreEqual(F(500), snapshot.BestFrame);
            Assert.AreEqual(500f / (Duration - 1), snapshot.BestProgress, 0.0001f);
        }

        // CLEARED IS 100%, WHATEVER THE ARITHMETIC LANDS ON. The two facts are independent - what a
        // run reached, and what ended it - and only the second one is what the result screen claims,
        // so a clear may never be shown beside a number short of the whole level.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Close_AClearedRunIsTheWholeLevel()
        {
            var accumulator = Started();
            accumulator.SampleFrame(FrameRules.LastFrameOf(Duration));

            var snapshot = accumulator.Close(RunOutcome.Cleared);

            Assert.AreEqual(1f, snapshot.BestProgress, 0.0001f);
            Assert.AreEqual("100.0%", StatisticsMath.FormatProgress(snapshot.BestProgress));
        }

        // The same trap from the other side: a death does not end the run, so several of them have
        // to fit inside one attempt.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ARunSurvivesSeveralDeaths()
        {
            var accumulator = Started();

            accumulator.SampleFrame(100);
            accumulator.AddDeath(100, 0, false);
            accumulator.AddCheckpointRestart();
            Assert.IsTrue(accumulator.IsOpen, "A death must not close the run on its own");

            accumulator.SampleFrame(300);
            accumulator.AddDeath(300, 200, true);
            accumulator.AddCheckpointRestart();

            var snapshot = accumulator.Close(RunOutcome.Ended);

            Assert.AreEqual(2, snapshot.Deaths);
            Assert.AreEqual(2, snapshot.CheckpointRestarts);
            Assert.AreEqual(1, accumulator.DeathsBeforeCheckpoint);
            Assert.AreEqual(1, accumulator.DeathsByCheckpoint[200]);
        }

        // Lives are READ at the close rather than accumulated, because a checkpoint respawn hands
        // them back mid-run: a running tally would end up negative or stale.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetLivesLeft_TakesTheLatestValue()
        {
            var accumulator = Started();

            accumulator.SetLivesLeft(2);
            accumulator.SetLivesLeft(1);
            accumulator.SetLivesLeft(3); // respawn handed the lives back

            Assert.AreEqual(3, accumulator.Close(RunOutcome.Ended).LivesLeft);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Close_IsIdempotent()
        {
            var accumulator = Started();
            accumulator.SampleFrame(400);

            var first = accumulator.Close(RunOutcome.Cleared);
            var second = accumulator.Close(RunOutcome.Ended);

            Assert.AreEqual(RunOutcome.Cleared, second.Outcome, "The first outcome wins");
            Assert.AreEqual(first.BestFrame, second.BestFrame);
        }

        // Everything is ignored once the run is closed, so a late event from a subscription that
        // has not been torn down yet cannot land in the next run.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AClosedRunIgnoresEverything()
        {
            var accumulator = Started();
            accumulator.SampleFrame(100);
            accumulator.Close(RunOutcome.Ended);

            accumulator.SampleFrame(600);
            accumulator.AddHit(600);
            accumulator.AddDeath(600, 0, false);
            accumulator.AddRealSeconds(100.0);
            accumulator.AddSimulatedFrames(1000);

            var snapshot = accumulator.Peek();

            Assert.AreEqual(100, snapshot.BestFrame);
            Assert.AreEqual(0, snapshot.Hits);
            Assert.AreEqual(0, snapshot.Deaths);
            Assert.AreEqual(0.0, snapshot.RealSeconds);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Begin_ClearsThePreviousRun()
        {
            var accumulator = Started();
            accumulator.SampleFrame(500);
            accumulator.AddHit(500);
            accumulator.AddDeath(500, 100, true);
            accumulator.Close(RunOutcome.Ended);

            accumulator.Begin(LevelId.NewId(), default, Duration, 1, 3, 0L, 0.0);
            var snapshot = accumulator.Peek();

            Assert.AreEqual(0, snapshot.BestFrame);
            Assert.AreEqual(0, snapshot.Hits);
            Assert.AreEqual(0, snapshot.Deaths);
            Assert.AreEqual(0, accumulator.DeathsByCheckpoint.Count);
            Assert.AreEqual(0, accumulator.DeathBuckets[StatisticsMath.BucketOf(500, Duration, 64)]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void LongestCleanFrames_IsMeasuredFromTheLastHit()
        {
            var accumulator = Started();

            accumulator.SampleFrame(200); // 200 clean
            accumulator.AddHit(200);
            accumulator.SampleFrame(250); // 50 since the hit
            accumulator.AddHit(250);
            accumulator.SampleFrame(600); // 350 since the hit - the longest stretch

            var snapshot = accumulator.Close(RunOutcome.Cleared);

            Assert.AreEqual(350, snapshot.LongestCleanFrames);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AvatarTotals_AreCreditedAsDeltas()
        {
            var accumulator = new RunAccumulator();
            accumulator.Begin(LevelId.NewId(), default, Duration, 1, 3, dashesSoFar: 100L,
                distanceSoFar: 50.0);

            accumulator.SetAvatarTotals(105L, 75.5);

            var snapshot = accumulator.Close(RunOutcome.Ended);

            Assert.AreEqual(5, snapshot.Dashes, "Only what this run added counts");
            Assert.AreEqual(25.5, snapshot.DistanceMoved, 0.0001);
        }

        // The avatar is rebuilt between levels and its counters go back to zero. Crediting a
        // negative delta would subtract from the totals, so the accumulator rebases instead.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AvatarTotals_RebaseWhenTheCountersRestart()
        {
            var accumulator = new RunAccumulator();
            accumulator.Begin(LevelId.NewId(), default, Duration, 1, 3, dashesSoFar: 100L,
                distanceSoFar: 50.0);

            accumulator.SetAvatarTotals(2L, 1.0); // avatar was rebuilt
            accumulator.SetAvatarTotals(6L, 4.0);

            var snapshot = accumulator.Close(RunOutcome.Ended);

            Assert.AreEqual(4, snapshot.Dashes);
            Assert.AreEqual(3.0, snapshot.DistanceMoved, 0.0001);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RealSecondsAndFrames_Accumulate()
        {
            var accumulator = Started();

            accumulator.AddRealSeconds(1.5);
            accumulator.AddRealSeconds(2.5);
            accumulator.AddRealSeconds(-10.0);
            accumulator.AddSimulatedFrames(60);
            accumulator.AddSimulatedFrames(60);

            var snapshot = accumulator.Close(RunOutcome.Ended);

            Assert.AreEqual(4.0, snapshot.RealSeconds, 0.0001);
            Assert.AreEqual(120, snapshot.FramesSimulated);
        }

        // A level with no measured length cannot be bucketed, and nothing may be accumulated
        // against it either - Begin on such a level leaves the accumulator closed rather than
        // collecting numbers that would later have nowhere to go.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARunWithNoLevelLengthNeverOpens()
        {
            var accumulator = new RunAccumulator();
            accumulator.Begin(LevelId.NewId(), default, 0, 1, 3, 0L, 0.0);

            Assert.IsFalse(accumulator.IsOpen);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Histograms_FileHitsAndDeathsWhereTheyHappened()
        {
            var accumulator = Started();

            accumulator.AddDeath(0, 0, false);
            accumulator.AddDeath(Duration - 1, 0, false);
            accumulator.AddHit(Duration / 2);

            var first = StatisticsMath.BucketOf(0, Duration, 64);
            var last = StatisticsMath.BucketOf(Duration - 1, Duration, 64);
            var middle = StatisticsMath.BucketOf(Duration / 2, Duration, 64);

            Assert.AreEqual(1, accumulator.DeathBuckets[first]);
            Assert.AreEqual(1, accumulator.DeathBuckets[last]);
            Assert.AreEqual(1, accumulator.HitBuckets[middle]);
        }

        // The full path a run takes into the two files, with the merge doing the folding.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MergeDifficulty_FoldsTheRunIntoTheLevelFile()
        {
            var accumulator = Started();
            accumulator.AddDeath(100, 0, false);
            accumulator.AddDeath(300, 200, true);
            accumulator.AddDeath(300, 200, true);
            accumulator.AddHit(300);
            accumulator.Close(RunOutcome.Ended);

            var stats = new LevelStatistics(LevelId.NewId());
            StatisticsMath.MergeDifficulty(stats.Difficulty, accumulator);

            Assert.AreEqual(Duration, stats.Difficulty.BucketFrameDuration);
            Assert.AreEqual(1, stats.Difficulty.DeathsBeforeCheckpoint);
            Assert.AreEqual(2, stats.Difficulty.DeathsByCheckpoint[200].Deaths);
            Assert.AreEqual(1, stats.Difficulty.DeathsByBucket[StatisticsMath.BucketOf(100, Duration, 64)]);
            Assert.AreEqual(1, stats.Difficulty.HitsByBucket[StatisticsMath.BucketOf(300, Duration, 64)]);
        }

        // A level that changed length invalidates every bucket, since a bucket names a fraction of
        // it. The merge is what notices, so the stale histogram cannot survive one more run.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MergeDifficulty_DropsHistogramsWhenTheLevelChangedLength()
        {
            var stats = new LevelStatistics(LevelId.NewId());

            var first = Started();
            first.AddDeath(300, 0, false);
            first.Close(RunOutcome.Ended);
            StatisticsMath.MergeDifficulty(stats.Difficulty, first);

            Assert.AreEqual(1, stats.Difficulty.DeathsBeforeCheckpoint);

            var second = new RunAccumulator();
            second.Begin(LevelId.NewId(), default, Duration * 2, 1, 3, 0L, 0.0);
            second.AddDeath(100, 0, false);
            second.Close(RunOutcome.Ended);
            StatisticsMath.MergeDifficulty(stats.Difficulty, second);

            Assert.AreEqual(Duration * 2, stats.Difficulty.BucketFrameDuration);
            Assert.AreEqual(1, stats.Difficulty.DeathsBeforeCheckpoint,
                "The old count belonged to a level of a different length");
        }
    }
}
