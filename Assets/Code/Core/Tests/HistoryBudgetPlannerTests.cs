using BH.Core.Models.Controls;
using BH.Core.Utils;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Three values and two platforms, and the pair that matters is the DEFAULT one: a fresh
    // settings.json carries the negative, so what it resolves to is what almost every session runs
    // with. A desktop getting a ceiling by accident would evict an author's branches for nothing, and
    // a phone not getting one leaves the case this whole budget was written for unguarded.
    //
    // AudioLoadPlannerTests' shape - a pure static, no player, no settings file.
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
