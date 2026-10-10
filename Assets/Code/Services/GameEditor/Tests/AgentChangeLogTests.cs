using BH.SDK.Agent.Messages;
using BH.Services.GameEditor.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class AgentChangeLogTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Since_ReturnsOnlyNewerEntries_OldestFirst()
        {
            var log = new AgentChangeLog(8);
            log.Record(1, AgentChangeSource.Author, "a", null);
            log.Record(2, AgentChangeSource.Ai, "b", "caption");
            log.Record(3, AgentChangeSource.Author, "c", null);

            var changes = log.Since(1, out var truncated);

            Assert.IsFalse(truncated);
            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual(2, changes[0].Revision);
            Assert.AreEqual(AgentChangeSource.Ai, changes[0].Source);
            Assert.AreEqual("caption", changes[0].Caption);
            Assert.AreEqual(3, changes[1].Revision);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FullRing_ForgetsTheOldest_AndReportsTruncationOnlyForCallersBehindIt()
        {
            var log = new AgentChangeLog(2);
            log.Record(1, AgentChangeSource.Author, "a", null);
            log.Record(2, AgentChangeSource.Author, "b", null);
            log.Record(3, AgentChangeSource.Author, "c", null);

            Assert.AreEqual(2, log.Count);

            var behind = log.Since(0, out var truncatedBehind);
            Assert.IsTrue(truncatedBehind, "revision 1 is gone");
            Assert.AreEqual(2, behind.Count);

            log.Since(1, out var truncatedCaughtUp);
            Assert.IsFalse(truncatedCaughtUp, "a caller that saw revision 1 lost nothing");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Reset_DropsEverything_AndTruncatesOlderCallers()
        {
            var log = new AgentChangeLog(4);
            log.Record(1, AgentChangeSource.Author, "a", null);

            log.Reset(5);

            Assert.AreEqual(0, log.Count);
            log.Since(2, out var truncated);
            Assert.IsTrue(truncated);
            log.Since(5, out var current);
            Assert.IsFalse(current);
        }
    }
}
