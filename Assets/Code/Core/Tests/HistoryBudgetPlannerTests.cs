using BH.Core.Models.Controls;
using BH.Core.Utils;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The pair that matters is the DEFAULT (a fresh settings.json carries the negative): a desktop must
    // not get a ceiling by accident and a phone must. Pure static, like AudioLoadPlannerTests.
    public class HistoryBudgetPlannerTests
    {
        [TestCase(PlatformKind.Desktop, HistoryBudgetPlanner.Unlimited)]
        [TestCase(PlatformKind.Mobile, HistoryBudgetPlanner.MobileObjects)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheDefault_LetsTheDeviceDecide(PlatformKind platform, int expected)
        {
            Assert.AreEqual(expected, HistoryBudgetPlanner.Resolve(-1, platform));
        }

        [TestCase(PlatformKind.Desktop)]
        [TestCase(PlatformKind.Mobile)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnAuthoredZero_TurnsTheCeilingOff_OnEveryPlatform(PlatformKind platform)
        {
            Assert.AreEqual(HistoryBudgetPlanner.Unlimited, HistoryBudgetPlanner.Resolve(0, platform));
        }

        [TestCase(PlatformKind.Desktop)]
        [TestCase(PlatformKind.Mobile)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnAuthoredNumber_IsTakenAsItStands(PlatformKind platform)
        {
            Assert.AreEqual(12345, HistoryBudgetPlanner.Resolve(12345, platform));
        }
    }
}
