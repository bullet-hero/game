using BH.SDK.Agent;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Audio;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> Which AI calls wait between each other, for how long, and the silence they are made in.
    /// </summary>
    public class AgentPacingTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Writes_ArePaced_ReadsAndTheTransportAreNot()
        {
            Assert.IsTrue(AgentPacing.IsPaced(AgentProtocol.Methods.EditBatch));
            Assert.IsTrue(AgentPacing.IsPaced(AgentProtocol.Methods.HistoryUndo));
            Assert.IsTrue(AgentPacing.IsPaced(AgentProtocol.Methods.GeneratorRun));

            Assert.IsFalse(AgentPacing.IsPaced(AgentProtocol.Methods.PlaybackSet), "pause answers at once");
            Assert.IsFalse(AgentPacing.IsPaced(AgentProtocol.Methods.PlayheadSet), "the timeline answers at once");
            Assert.IsFalse(AgentPacing.IsPaced(AgentProtocol.Methods.ViewCapture));
            Assert.IsFalse(AgentPacing.IsPaced(AgentProtocol.Methods.MusicPlay));
            Assert.IsFalse(AgentPacing.IsPaced(AgentProtocol.Methods.LevelOutline));
            Assert.IsFalse(AgentPacing.IsPaced(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheWait_IsWhatIsLeftOfTheDelay_SinceTheLastEnd()
        {
            Assert.AreEqual(0.06, AgentPacing.Remaining(0.1, 10, 10.04), 1e-9);
            Assert.AreEqual(0.0, AgentPacing.Remaining(0.1, 10, 10.5), "the delay already passed");
            Assert.AreEqual(0.0, AgentPacing.Remaining(0.1, -1, 0), "no call before");
            Assert.AreEqual(0.0, AgentPacing.Remaining(0, 10, 10), "0 is no delay");
            Assert.AreEqual(0.0, AgentPacing.Remaining(double.NaN, 10, 10));
            Assert.AreEqual(AgentLocalSettings.MaxOperationDelay, AgentPacing.Remaining(100, 10, 10), 1e-9);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheSilence_LastsUntilEveryHoldEnds_AndADoubleDisposeCountsOnce()
        {
            var silence = new UiSoundSilence();
            var outer = silence.Hold();
            var inner = silence.Hold();

            inner.Dispose();
            inner.Dispose();
            Assert.IsTrue(silence.IsHeld);

            outer.Dispose();
            Assert.IsFalse(silence.IsHeld);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheDefaultDelay_IsATenthOfASecond()
        {
            Assert.AreEqual(0.1f, new AgentLocalSettings().OperationDelay);
        }
    }
}
