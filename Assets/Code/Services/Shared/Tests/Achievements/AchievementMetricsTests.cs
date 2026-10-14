using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Statistics;
using BH.Services.Shared.Achievements;
using NUnit.Framework;
using static BH.Services.Shared.Tests.Achievements.AchievementFactsBuilder;

namespace BH.Services.Shared.Tests.Achievements
{
    public class AchievementMetricsTests
    {
        private static long Eval(AchievementMetric metric, AchievementFacts facts) =>
            AchievementMetrics.Evaluate(metric, facts);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FairClears_CountLevelsClearedFairly()
        {
            var facts = With(Level(Fair, 1f), Level(Fair, 1f), Level(Fair, 0.5f));

            Assert.AreEqual(2, Eval(AchievementMetric.FairClears, facts));
        }

        [TestCase(BotKind.Reflex, false, 100, 3)]
        [TestCase(BotKind.None, true, 100, 3)]
        [TestCase(BotKind.None, false, 99, 3)]
        [TestCase(BotKind.None, false, 100, 0)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnUnfairRun_IsNotAFairClear(BotKind bot, bool noCollision, int speedCenti, int lives)
        {
            var facts = With(Level(new RunProfile(lives, speedCenti, true, bot, noCollision), 1f));

            Assert.AreEqual(0, Eval(AchievementMetric.FairClears, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnOwnLevel_IsNotAFairClear_ButIsAnOwnClear()
        {
            var facts = With(Level(Fair, 1f, own: true));

            Assert.AreEqual(0, Eval(AchievementMetric.FairClears, facts));
            Assert.AreEqual(1, Eval(AchievementMetric.OwnClears, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Checkpoints_DoNotMakeARunUnfair()
        {
            var withCheckpoints = With(Level(new RunProfile(3, 100, true, BotKind.None), 1f));
            var without = With(Level(new RunProfile(3, 100, false, BotKind.None), 1f));

            Assert.AreEqual(1, Eval(AchievementMetric.FairClears, withCheckpoints));
            Assert.AreEqual(1, Eval(AchievementMetric.FairClears, without));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FlawlessClears_NeedAFairClearWithNoHit()
        {
            var facts = With(Level(Fair, 1f, hits: 0), Level(Fair, 1f, hits: 2), Level(Fair, 0.5f, hits: 0));

            Assert.AreEqual(1, Eval(AchievementMetric.FlawlessClears, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OneLifeClears_NeedOneLifeAndNoCheckpoints()
        {
            var facts = With(Level(new RunProfile(1, 100, false, BotKind.None), 1f),
                Level(new RunProfile(1, 100, true, BotKind.None), 1f),
                Level(new RunProfile(2, 100, false, BotKind.None), 1f));

            Assert.AreEqual(1, Eval(AchievementMetric.OneLifeClears, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FastClears_NeedSpeedOneAndAHalf()
        {
            var facts = With(Level(new RunProfile(3, 150, true, BotKind.None), 1f),
                Level(new RunProfile(3, 149, true, BotKind.None), 1f));

            Assert.AreEqual(1, Eval(AchievementMetric.FastClears, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ZenClears_RelaxOnlyMortality()
        {
            var facts = With(Level(new RunProfile(0, 100, true, BotKind.None), 1f),
                Level(new RunProfile(0, 100, true, BotKind.Reflex), 1f),
                Level(new RunProfile(0, 90, true, BotKind.None), 1f));

            Assert.AreEqual(1, Eval(AchievementMetric.ZenClears, facts));
            Assert.AreEqual(0, Eval(AchievementMetric.FairClears, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NearMisses_AreNeverClearedLevelsAtNinetyNinePercent()
        {
            var nearOnly = Level(Fair, 0.995f);
            var nearThenCleared = Level(Fair, 0.995f);
            nearThenCleared.SetRecord(new RunProfile(2, 100, true, BotKind.None), Level(Fair, 1f).GetRecord(Fair));

            var facts = With(nearOnly, nearThenCleared, Level(Fair, 0.98f));

            Assert.AreEqual(1, Eval(AchievementMetric.NearMisses, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheAttemptMaxima_ReadOnlyLevelsNotOwn()
        {
            var facts = With(Level(Fair, 1f, attempts: 60), Level(Fair, 0.2f, attempts: 700),
                Level(Fair, 1f, attempts: 900, own: true));

            Assert.AreEqual(60, Eval(AchievementMetric.StubbornClear, facts));
            Assert.AreEqual(700, Eval(AchievementMetric.LevelAttemptsMax, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheEditorMaxima_ReadAnyLevel()
        {
            var a = Level(Fair, 0f, own: true);
            a.Editor.Saves = 12;
            a.Editor.Autosaves = 400;
            a.Editor.TotalEditSeconds = 3 * 3600 + 59;
            var b = Level(Fair, 0f, own: true);
            b.Editor.Saves = 51;

            var facts = With(a, b);

            Assert.AreEqual(51, Eval(AchievementMetric.LevelSavesMax, facts));
            Assert.AreEqual(3, Eval(AchievementMetric.LevelEditHoursMax, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheGlobalMetrics_ReadTheirFields()
        {
            var facts = With();
            var global = facts.Global;
            global.Totals.TotalDeaths = 101;
            global.Streaks.LongestClearStreak = 6;
            global.Avatar.TotalDashes = 1234;
            global.Avatar.TotalDistanceMoved = 99.9;
            global.Screens.GameSeconds = 10 * 3600 - 1;
            global.Screens.EditorSeconds = 2 * 3600;
            global.Tutorial.Completions = 1;
            global.Editor.LevelsCreated = 3;
            global.Editor.LevelsDeleted = 4;
            global.Editor.ObjectsCreated = 5;
            global.Editor.OperationsExecuted = 6;

            Assert.AreEqual(101, Eval(AchievementMetric.TotalDeaths, facts));
            Assert.AreEqual(6, Eval(AchievementMetric.LongestClearStreak, facts));
            Assert.AreEqual(1234, Eval(AchievementMetric.TotalDashes, facts));
            Assert.AreEqual(99, Eval(AchievementMetric.DistanceMoved, facts));
            Assert.AreEqual(9, Eval(AchievementMetric.GameHours, facts));
            Assert.AreEqual(2, Eval(AchievementMetric.EditorHours, facts));
            Assert.AreEqual(1, Eval(AchievementMetric.TutorialCompletions, facts));
            Assert.AreEqual(3, Eval(AchievementMetric.LevelsCreated, facts));
            Assert.AreEqual(4, Eval(AchievementMetric.LevelsDeleted, facts));
            Assert.AreEqual(5, Eval(AchievementMetric.ObjectsCreated, facts));
            Assert.AreEqual(6, Eval(AchievementMetric.OperationsExecuted, facts));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DevicesUsed_CountsDevicesThatSteeredAMinute()
        {
            var facts = With();
            facts.Global.Devices.KeyboardMouseSeconds = 60;
            facts.Global.Devices.GamepadSeconds = 59.9;
            facts.Global.Devices.TouchscreenSeconds = 3600;

            Assert.AreEqual(2, Eval(AchievementMetric.DevicesUsed, facts));
        }
    }
}
