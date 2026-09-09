using BH.Core.Models;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // THE ONE PIECE OF ARITHMETIC IN THE CHECKPOINT FEATURE, and until it was lifted out of
    // `Services.Game`'s CheckpointService nothing could reach it: that assembly's only test project
    // is the PlayMode bot corpus, where every case is 5_extreme and a run plays whole levels. So the
    // clock's ease down and back up was covered by nothing at all, and every one of its failure
    // modes is silent rather than loud - a level that comes back at nine tenths of its speed, a
    // respawn that seeks while the clock is already running again, a seek issued once per frame.
    //
    // Three properties carry the whole thing, and each is a bug that has an obvious wrong answer:
    //
    //   THE RUN ENDS AT THE SPEED IT WAS LAUNCHED AT, exactly - not within a float of it, and not at
    //     whatever fraction a second death interrupted the first ramp at.
    //   RESPAWN IS REPORTED ON EXACTLY ONE STEP, the one that finishes the slowdown. A step later
    //     and the seek lands on a clock that has begun running; every step and the level seeks per
    //     frame forever.
    //   AN IDLE RAMP WRITES NOTHING. `Step` and `Cancel` are called on every frame of every run,
    //     including the overwhelming majority in which nobody has died, and a write there would
    //     overwrite a speed the launch options chose.

    /// <summary> CheckpointRamp: the two halves of a respawn's slowdown, where the seek falls, and
    /// what a cancelled or re-entered ramp leaves behind. </summary>
    public class CheckpointRampTests
    {
        private const float Ramp = 0.5f;
        private const float Tolerance = 1e-5f;

        #region Idle

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFreshRamp_IsNotRunning()
        {
            var ramp = new CheckpointRamp();

            Assert.IsFalse(ramp.IsRunning);
            Assert.AreEqual(CheckpointRamp.Phase.None, ramp.Current);
        }

        // Every frame of every ordinary run comes through here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SteppingAnIdleRamp_WritesNothing()
        {
            var ramp = new CheckpointRamp();

            Assert.IsFalse(ramp.Step(0.016f, Ramp, out _, out var respawn));
            Assert.IsFalse(respawn);
            Assert.IsFalse(ramp.IsRunning);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CancellingAnIdleRamp_WritesNothing()
        {
            var ramp = new CheckpointRamp();

            Assert.IsFalse(ramp.Cancel(out _),
                "a level starting would have overwritten a clock nothing had bent");
        }

        #endregion

        #region Slowing down

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BeginSlowdown_CapturesTheSpeedItIsGiven()
        {
            var ramp = new CheckpointRamp();

            ramp.BeginSlowdown(1.5f);

            Assert.IsTrue(ramp.IsRunning);
            Assert.AreEqual(CheckpointRamp.Phase.SlowingDown, ramp.Current);
            Assert.AreEqual(1.5f, ramp.BaseSpeed, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HalfWayDown_TheClockIsHalfTheRunsSpeed()
        {
            var ramp = new CheckpointRamp();
            ramp.BeginSlowdown(2f);

            Assert.IsTrue(ramp.Step(Ramp / 2f, Ramp, out var speed, out var respawn));

            Assert.AreEqual(1f, speed, Tolerance);
            Assert.IsFalse(respawn, "the seek was issued before the clock had stopped");
        }

        // THE STEP THE SEEK BELONGS TO, and the phase has already moved on by the time the caller
        // sees it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheStepThatFinishesTheSlowdown_ReportsTheRespawnOnAStoppedClock()
        {
            var ramp = new CheckpointRamp();
            ramp.BeginSlowdown(1f);

            ramp.Step(Ramp, Ramp, out var speed, out var respawn);

            Assert.IsTrue(respawn);
            Assert.AreEqual(0f, speed, Tolerance, "the seek was issued on a clock still running");
            Assert.AreEqual(CheckpointRamp.Phase.SpeedingUp, ramp.Current);
            Assert.AreEqual(0f, ramp.Elapsed, Tolerance, "the second half started part-way through");
        }

        // A frame long enough to cross the whole ramp must not drive the clock past zero into
        // reverse.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ADeltaLongerThanTheRamp_ClampsRatherThanOvershooting()
        {
            var ramp = new CheckpointRamp();
            ramp.BeginSlowdown(1f);

            ramp.Step(Ramp * 10f, Ramp, out var speed, out var respawn);

            Assert.IsTrue(respawn);
            Assert.AreEqual(0f, speed, Tolerance);
        }

        #endregion

        #region Speeding up

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BeginSpeedUp_StartsTheSecondHalfAlone()
        {
            var ramp = new CheckpointRamp();

            ramp.BeginSpeedUp(1.25f);

            Assert.AreEqual(CheckpointRamp.Phase.SpeedingUp, ramp.Current);
            Assert.AreEqual(1.25f, ramp.BaseSpeed, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FinishingTheSpeedUp_LandsExactlyOnTheRunsOwnSpeed()
        {
            var ramp = new CheckpointRamp();
            ramp.BeginSpeedUp(0.75f);

            ramp.Step(Ramp, Ramp, out var speed, out var respawn);

            Assert.AreEqual(0.75f, speed, "the run came back at something other than its own speed");
            Assert.IsFalse(respawn, "the second half issued a seek of its own");
            Assert.IsFalse(ramp.IsRunning);
        }

        #endregion

        #region A whole sequence

        // The shape a player sees: down to a stop, one seek, back up, and nothing afterwards.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AWholeRespawn_DipsToZeroOnceAndReturnsToTheRunsSpeed()
        {
            const float baseSpeed = 1.5f;
            const float delta = 1f / 60f;

            var ramp = new CheckpointRamp();
            ramp.BeginSlowdown(baseSpeed);

            var respawns = 0;
            var lowest = float.PositiveInfinity;
            var last = baseSpeed;
            var steps = 0;

            while (ramp.IsRunning && steps++ < 1000)
            {
                ramp.Step(delta, Ramp, out var speed, out var respawn);

                if (respawn) respawns++;
                lowest = speed < lowest ? speed : lowest;
                last = speed;

                Assert.GreaterOrEqual(speed, 0f, "the clock ran backwards");
                Assert.LessOrEqual(speed, baseSpeed + Tolerance, "the clock overshot the run's speed");
            }

            Assert.AreEqual(1, respawns, "the seek was issued a number of times other than once");
            // Compared against a loose floor rather than exactly zero: the sixty steps accumulate
            // in float, so the last one before the clamp can land a hair above it.
            Assert.LessOrEqual(lowest, 1e-3f, "the clock never actually stopped");
            Assert.AreEqual(baseSpeed, last, Tolerance);
            Assert.IsFalse(ramp.IsRunning);
        }

        // A ramp that has finished stays finished - the level must not seek again on the next frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AFinishedRamp_ReportsNothingFurther()
        {
            var ramp = new CheckpointRamp();
            ramp.BeginSlowdown(1f);

            ramp.Step(Ramp, Ramp, out _, out _);
            ramp.Step(Ramp, Ramp, out _, out _);

            Assert.IsFalse(ramp.IsRunning);
            Assert.IsFalse(ramp.Step(1f, Ramp, out _, out var respawn));
            Assert.IsFalse(respawn);
        }

        #endregion

        #region Re-entry and cancellation

        // THE ONE A SECOND DEATH DEPENDS ON. Re-entering restarts the slowdown, and the base speed
        // stays the run's own rather than becoming the fraction the first ramp had reached.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASecondDeathInsideARamp_KeepsTheRunsOriginalSpeed()
        {
            const float baseSpeed = 2f;

            var ramp = new CheckpointRamp();
            ramp.BeginSlowdown(baseSpeed);

            // Down to a stop and part-way back up, then die again on the reduced clock.
            ramp.Step(Ramp, Ramp, out _, out _);
            ramp.Step(Ramp / 4f, Ramp, out var reduced, out _);

            Assert.Less(reduced, baseSpeed, "the fixture did not actually reach a reduced speed");

            ramp.BeginSlowdown(reduced);

            Assert.AreEqual(CheckpointRamp.Phase.SlowingDown, ramp.Current);
            Assert.AreEqual(baseSpeed, ramp.BaseSpeed, Tolerance,
                "the ramp adopted its own midpoint as the run's speed");

            ramp.Step(Ramp, Ramp, out _, out _);
            ramp.Step(Ramp, Ramp, out var final, out _);

            Assert.AreEqual(baseSpeed, final, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Cancelling_HandsBackTheRunsSpeedAndStops()
        {
            var ramp = new CheckpointRamp();
            ramp.BeginSlowdown(1.75f);
            ramp.Step(Ramp / 2f, Ramp, out _, out _);

            Assert.IsTrue(ramp.Cancel(out var restored));
            Assert.AreEqual(1.75f, restored, Tolerance);
            Assert.IsFalse(ramp.IsRunning);
            Assert.AreEqual(0f, ramp.Elapsed, Tolerance);
        }

        // A degenerate duration must complete rather than divide by it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARampOfNoDuration_CompletesImmediately()
        {
            var ramp = new CheckpointRamp();
            ramp.BeginSlowdown(1f);

            ramp.Step(0f, 0f, out var speed, out var respawn);

            Assert.IsTrue(respawn);
            Assert.AreEqual(0f, speed, Tolerance);
            Assert.IsFalse(float.IsNaN(speed));
        }

        #endregion
    }
}
