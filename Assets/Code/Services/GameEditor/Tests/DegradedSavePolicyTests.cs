using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // THE RULE IS TWO BOOLS AND IS EXACTLY THE KIND THAT ROTS SILENTLY. Nothing in the editor shows
    // a backup that was not taken, and the file it would have preserved is gone by the time anybody
    // notices - so "it is obviously right" is how it breaks.

    /// <summary> That a level opened degraded owes exactly one backup, and that the debt neither
    /// survives the save that pays it nor follows the next level opened. </summary>
    [TestFixture]
    public class DegradedSavePolicyTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACleanLevel_OwesNothing()
        {
            var policy = new DegradedSavePolicy();
            policy.OnLevelOpened(false);

            Assert.IsFalse(policy.OpenedDegraded);
            Assert.IsFalse(policy.BackupOwed);
            Assert.IsFalse(policy.TryTakeBackupDebt());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ADegradedLevel_OwesABackupOnTheFirstSaveAndOnlyTheFirst()
        {
            var policy = new DegradedSavePolicy();
            policy.OnLevelOpened(true);

            Assert.IsTrue(policy.BackupOwed);
            Assert.IsTrue(policy.TryTakeBackupDebt(), "the first save takes the backup");
            Assert.IsFalse(policy.TryTakeBackupDebt(), "the second save has nothing left to preserve");
            Assert.IsFalse(policy.TryTakeBackupDebt());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PayingTheDebt_DoesNotUnmarkTheSession()
        {
            // The two are different questions: the debt is about the next WRITE, the mark is about
            // the level that is open - and anything asking "is what I am looking at complete" reads
            // the second one long after the first is settled.
            var policy = new DegradedSavePolicy();
            policy.OnLevelOpened(true);
            policy.TryTakeBackupDebt();

            Assert.IsTrue(policy.OpenedDegraded);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACleanOpen_ClearsWhatTheLastLevelLeft()
        {
            var policy = new DegradedSavePolicy();
            policy.OnLevelOpened(true);
            policy.OnLevelOpened(false);

            Assert.IsFalse(policy.OpenedDegraded, "one level's degradation must not follow the next");
            Assert.IsFalse(policy.TryTakeBackupDebt());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACreatedLevel_LostNothingByConstruction()
        {
            var policy = new DegradedSavePolicy();
            policy.OnLevelOpened(true);
            policy.OnLevelCreated();

            Assert.IsFalse(policy.OpenedDegraded);
            Assert.IsFalse(policy.TryTakeBackupDebt());
        }
    }
}
