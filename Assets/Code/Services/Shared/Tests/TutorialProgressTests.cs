using BH.Services.Shared.Arena;
using BH.Services.Shared.Tutorial;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary> The tutorial's steps: each measured from its own start, a hit restarting only the
    /// step it happened in, and the attacks each step asks the arena for. </summary>
    [TestFixture]
    public class TutorialProgressTests
    {
        private const float Frame = 1f / 60f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Move_CountsFromTheDistanceItWasEnteredWith()
        {
            var progress = new TutorialProgress();

            // The player wandered 100 units before opening the tutorial; none of it counts.
            progress.Advance(Sample(distance: 100));
            progress.Advance(Sample(distance: 100 + TutorialProgress.MoveDistance - 1));
            Assert.AreEqual(TutorialStep.Move, progress.Step);

            var tick = progress.Advance(Sample(distance: 100 + TutorialProgress.MoveDistance));
            Assert.IsTrue(tick.StepChanged);
            Assert.AreEqual(TutorialStep.Dash, progress.Step);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Dash_NeedsItsDashesAfterTheStepBegan()
        {
            var progress = AtStep(TutorialStep.Dash);

            progress.Advance(Sample(dashes: 5));
            Assert.AreEqual(TutorialStep.Dash, progress.Step);

            progress.Advance(Sample(dashes: 5 + TutorialProgress.DashesNeeded - 1));
            Assert.AreEqual(TutorialStep.Dash, progress.Step);
            Assert.AreEqual((TutorialProgress.DashesNeeded - 1f) / TutorialProgress.DashesNeeded,
                progress.StepFraction, 1e-5f);

            progress.Advance(Sample(dashes: 5 + TutorialProgress.DashesNeeded));
            Assert.AreEqual(TutorialStep.Dodge, progress.Step);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Dodge_FiresItsVolleysSlowed()
        {
            var progress = AtStep(TutorialStep.Dodge);

            var first = progress.Advance(Sample());

            Assert.AreEqual(TutorialProgress.DodgePace, first.Pace);
            Assert.AreEqual(1f, default(TutorialTick).Pace, "a default tick fires at the arena's own pace");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ADeath_RestartsTheStepAndMarksItFailed()
        {
            var progress = AtStep(TutorialStep.Dodge);
            Run(progress, TutorialProgress.DodgeSeconds - 1f);
            Assert.Greater(progress.StepFraction, 0.5f);

            var death = progress.Advance(Sample(died: true));

            Assert.IsTrue(death.Failed);
            Assert.AreEqual(0f, progress.StepFraction);
            Assert.AreEqual(TutorialStep.Dodge, progress.Step);
            Assert.IsTrue(progress.IsFailed(TutorialStep.Dodge));

            // The whole step again, from its first volley.
            Assert.IsTrue(progress.Advance(Sample()).Fire);
            Run(progress, TutorialProgress.DodgeSeconds - 1f);
            Assert.AreEqual(TutorialStep.Dodge, progress.Step);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PassingAFailedStep_ClearsTheFailure()
        {
            var progress = AtStep(TutorialStep.Dash);
            progress.Advance(Sample(died: true));
            Assert.IsTrue(progress.IsFailed(TutorialStep.Dash));

            progress.Advance(Sample());
            progress.Advance(Sample(dashes: TutorialProgress.DashesNeeded));

            Assert.IsFalse(progress.IsFailed(TutorialStep.Dash));
            Assert.IsTrue(progress.IsPassed(TutorialStep.Dash));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASkippedStep_IsComeBackTo_AndDoneNeedsEveryStep()
        {
            var progress = new TutorialProgress();

            // Straight to the last step, skipping all four before it.
            progress.Select(TutorialStep.ChooseMode);
            progress.Advance(Sample(modeConfirmed: true));
            Assert.IsTrue(progress.IsPassed(TutorialStep.ChooseMode));
            Assert.AreEqual(TutorialStep.Move, progress.Step, "wrapped round to the first step not passed");
            Assert.IsFalse(progress.IsDone);

            progress.Advance(Sample());
            progress.Advance(Sample(TutorialProgress.MoveDistance));
            Assert.AreEqual(TutorialStep.Dash, progress.Step);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectingAPassedStep_PlaysItAgainAndKeepsItPassed()
        {
            var progress = AtStep(TutorialStep.Dodge);

            progress.Select(TutorialStep.Move);

            Assert.AreEqual(TutorialStep.Move, progress.Step);
            Assert.IsTrue(progress.IsPassed(TutorialStep.Move));

            // Passed again: on to the first step still open, not to the one after Move.
            progress.Advance(Sample());
            progress.Advance(Sample(TutorialProgress.MoveDistance));
            Assert.AreEqual(TutorialStep.Dodge, progress.Step);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Dodge_FiresVolleysAndAHitRestartsTheTimer()
        {
            var progress = AtStep(TutorialStep.Dodge);

            var first = progress.Advance(Sample());
            Assert.IsTrue(first.Fire, "the first volley goes up at once");
            Assert.AreEqual(ArenaAttackKind.Volley, first.Attack);

            Run(progress, TutorialProgress.DodgeSeconds - 1f);
            progress.Advance(Sample(damaged: true));
            Run(progress, TutorialProgress.DodgeSeconds - 1f);
            Assert.AreEqual(TutorialStep.Dodge, progress.Step, "the hit sent the timer back to zero");

            Run(progress, 2f);
            Assert.AreEqual(TutorialStep.DashThrough, progress.Step);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DashThrough_PassesOnlyWithADashAndNoHit()
        {
            var progress = AtStep(TutorialStep.DashThrough);

            var fire = progress.Advance(Sample(dashes: 0));
            Assert.IsTrue(fire.Fire);
            Assert.AreEqual(ArenaAttackKind.ClosingRing, fire.Attack);

            // A ring that cleared with no dash is a failure: the next ring goes up.
            progress.Advance(Sample(dashes: 0, hazards: 1));
            var retry = progress.Advance(Sample(dashes: 0, hazards: 0));
            Assert.AreEqual(TutorialStep.DashThrough, progress.Step);
            Assert.IsTrue(retry.Fire);

            // Dashed, but got hit: still a failure.
            progress.Advance(Sample(dashes: 1, hazards: 1, damaged: true));
            progress.Advance(Sample(dashes: 1, hazards: 0));
            Assert.AreEqual(TutorialStep.DashThrough, progress.Step);

            // Dashed and untouched - one ring is not enough yet.
            progress.Advance(Sample(dashes: 1, hazards: 1));
            progress.Advance(Sample(dashes: 2, hazards: 1));
            var next = progress.Advance(Sample(dashes: 2, hazards: 0));
            Assert.AreEqual(TutorialStep.DashThrough, progress.Step);
            Assert.IsTrue(next.Fire, "the second ring goes up at once");
            Assert.IsFalse(next.Failed);

            // The second ring, dashed and untouched.
            progress.Advance(Sample(dashes: 2, hazards: 1));
            progress.Advance(Sample(dashes: 3, hazards: 1));
            progress.Advance(Sample(dashes: 3, hazards: 0));
            Assert.AreEqual(TutorialStep.ChooseMode, progress.Step);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DashThrough_AFailedRingKeepsThePassedOne()
        {
            var progress = AtStep(TutorialStep.DashThrough);

            // One ring passed.
            progress.Advance(Sample(dashes: 0));
            progress.Advance(Sample(dashes: 0, hazards: 1));
            progress.Advance(Sample(dashes: 1, hazards: 1));
            progress.Advance(Sample(dashes: 1, hazards: 0));
            Assert.AreEqual(1f / TutorialProgress.RingsNeeded, progress.StepFraction, 1e-5f);

            // The next one runs out with no dash: a failure, but the passed one still counts.
            progress.Advance(Sample(dashes: 1, hazards: 1));
            var failed = progress.Advance(Sample(dashes: 1, hazards: 0));
            Assert.IsTrue(failed.Failed);
            Assert.AreEqual(1f / TutorialProgress.RingsNeeded, progress.StepFraction, 1e-5f);

            // So one more pass finishes the step.
            progress.Advance(Sample(dashes: 1, hazards: 1));
            progress.Advance(Sample(dashes: 2, hazards: 1));
            progress.Advance(Sample(dashes: 2, hazards: 0));
            Assert.AreEqual(TutorialStep.ChooseMode, progress.Step);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DashThrough_FiresAgainWhenTheRingNeverShowedUp()
        {
            var progress = AtStep(TutorialStep.DashThrough);
            progress.Advance(Sample());

            var refired = false;
            for (var t = 0f; t <= TutorialProgress.RefireSeconds + Frame; t += Frame)
                refired |= progress.Advance(Sample()).Fire;

            Assert.IsTrue(refired);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Dodge_AHitAfterSomeProgress_ReportsAFailure()
        {
            var progress = AtStep(TutorialStep.Dodge);
            Run(progress, 1f);

            Assert.IsTrue(progress.Advance(Sample(damaged: true)).Failed);
            Assert.AreEqual(0f, progress.StepFraction);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DashThrough_FillsInStages_AndAHitEmptiesIt()
        {
            var progress = AtStep(TutorialStep.DashThrough);
            progress.Advance(Sample());
            Assert.AreEqual(0f, progress.StepFraction, "no ring up yet");

            progress.Advance(Sample(hazards: 1));
            Assert.AreEqual(1f / 3f / TutorialProgress.RingsNeeded, progress.StepFraction, 1e-5f, "the ring is up");

            progress.Advance(Sample(dashes: 1, hazards: 1));
            Assert.AreEqual(2f / 3f / TutorialProgress.RingsNeeded, progress.StepFraction, 1e-5f, "the dash is in");

            var hit = progress.Advance(Sample(dashes: 1, hazards: 1, damaged: true));
            Assert.IsTrue(hit.Failed);
            Assert.AreEqual(0f, progress.StepFraction);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ChooseMode_EndsTheTutorial()
        {
            var progress = AtStep(TutorialStep.ChooseMode);

            progress.Advance(Sample());
            Assert.IsFalse(progress.IsDone);

            progress.Advance(Sample(modeConfirmed: true));
            Assert.IsTrue(progress.IsDone);
            Assert.AreEqual(default(TutorialTick).Fire, progress.Advance(Sample()).Fire);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Restart_GoesBackToMove()
        {
            var progress = AtStep(TutorialStep.ChooseMode);

            progress.Restart();

            Assert.AreEqual(TutorialStep.Move, progress.Step);
            Assert.AreEqual(0f, progress.StepFraction);
            Assert.IsFalse(progress.IsPassed(TutorialStep.Move));
        }

        private static TutorialSample Sample(double distance = 0, long dashes = 0, bool damaged = false,
            int hazards = 0, bool modeConfirmed = false, bool died = false) =>
            new(Frame, distance, dashes, damaged, hazards, modeConfirmed, died);

        private static void Run(TutorialProgress progress, float seconds)
        {
            for (var t = 0f; t < seconds; t += Frame) progress.Advance(Sample());
        }

        // Walks the real steps rather than poking state in, so a test of one step can never pass
        // against a machine the earlier steps would not have left it in.
        private static TutorialProgress AtStep(TutorialStep step)
        {
            var progress = new TutorialProgress();
            var distance = 0.0;
            var dashCount = 0L;

            while (progress.Step < step)
            {
                switch (progress.Step)
                {
                    case TutorialStep.Move:
                        progress.Advance(Sample(distance));
                        distance += TutorialProgress.MoveDistance;
                        progress.Advance(Sample(distance));
                        break;
                    case TutorialStep.Dash:
                        progress.Advance(Sample(distance, dashCount));
                        dashCount += TutorialProgress.DashesNeeded;
                        progress.Advance(Sample(distance, dashCount));
                        break;
                    case TutorialStep.Dodge:
                        // Stops on the frame the step passes - running on would enter the next
                        // step and fire its ring before the test ever sees it.
                        while (progress.Step == TutorialStep.Dodge) progress.Advance(Sample(distance, dashCount));
                        break;
                    case TutorialStep.DashThrough:
                        progress.Advance(Sample(distance, dashCount));
                        progress.Advance(Sample(distance, dashCount, hazards: 1));
                        progress.Advance(Sample(distance, ++dashCount, hazards: 1));
                        progress.Advance(Sample(distance, dashCount));
                        break;
                    case TutorialStep.ChooseMode:
                        progress.Advance(Sample(modeConfirmed: true));
                        break;
                }
            }

            // Nothing of the step asked for has been sampled yet, so its baseline is taken on the
            // caller's first sample - whatever totals that one carries.
            Assert.AreEqual(step, progress.Step);
            return progress;
        }
    }
}