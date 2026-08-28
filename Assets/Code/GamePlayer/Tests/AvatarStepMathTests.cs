using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.Shared;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // THE ARITHMETIC A BAKED ROUTE IS CERTIFIED AGAINST. AvatarController calls this for the avatar a
    // player drives and the warm bot's verifier calls it to replay a route it is about to promise is
    // damage-free - so a defect here is not a movement bug, it is a bot confidently walking into a
    // hazard it told itself it would clear.
    //
    // Every case below is a property the extraction had to preserve, not a property invented for it:
    // each one is a line of AvatarController that carries its own comment explaining a bug it fixed.

    /// <summary> <see cref="AvatarStepMath"/> - one frame of avatar movement. </summary>
    [TestFixture]
    public class AvatarStepMathTests
    {
        private const float Tolerance = 1e-5f;

        private const float MoveSpeed = 10f;
        private const float DashSpeed = 50f;
        private const float KnockoutSpeed = 2f;

        private static AvatarStepSpeeds Speeds(float scale = 1f)
            => new(MoveSpeed, DashSpeed, KnockoutSpeed, scale);

        private static AvatarStepState Walking(float2 position = default)
            => new(position, 0f, false, false, false, float2.zero, float2.zero);

        private static AvatarStepState Dashing(float2 dashDirection, float2 position = default)
            => new(position, 0f, true, false, true, dashDirection, float2.zero);

        private static AvatarStepState Knocked(float2 knockoutDirection, bool inDash = false,
            float2 position = default)
            => new(position, 0f, inDash, true, inDash, float2.zero, knockoutDirection);

        #region Speed scale

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetSpeedScale_NeutralInputs_IsOne()
            => Assert.AreEqual(1f, AvatarStepMath.GetSpeedScale(1f, 1f, 1f), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetSpeedScale_ZeroInfluence_IgnoresSize()
            => Assert.AreEqual(2f, AvatarStepMath.GetSpeedScale(9f, 2f, 0f), Tolerance);

        #endregion

        #region Direction mode

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_NoInput_MovesNothingAndIsNotMoving()
        {
            var result = AvatarStepMath.Step(Walking(new float2(3f, 4f)), false, float2.zero,
                float2.zero, Speeds(), 0.1f);

            Assert.IsFalse(result.Moving);
            Assert.AreEqual(3f, result.Position.x, Tolerance);
            Assert.AreEqual(4f, result.Position.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_Direction_TravelsSpeedTimesDelta()
        {
            var result = AvatarStepMath.Step(Walking(), false, float2.zero, new float2(1f, 0f),
                Speeds(), 0.1f);

            Assert.IsTrue(result.Moving);
            Assert.AreEqual(MoveSpeed * 0.1f, result.Position.x, Tolerance);
        }

        // The length of the direction IS the fraction of full speed - it is what a bot's throttle and
        // an analog stick both ride on, and normalizing it here would silence both.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_HalfLengthDirection_TravelsHalfAsFar()
        {
            var full = AvatarStepMath.Step(Walking(), false, float2.zero, new float2(1f, 0f),
                Speeds(), 0.1f);
            var half = AvatarStepMath.Step(Walking(), false, float2.zero, new float2(0.5f, 0f),
                Speeds(), 0.1f);

            Assert.AreEqual(full.Position.x * 0.5f, half.Position.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Step_Scale_MultipliesTheTravel()
        {
            var result = AvatarStepMath.Step(Walking(), false, float2.zero, new float2(1f, 0f),
                Speeds(0.5f), 0.1f);

            Assert.AreEqual(MoveSpeed * 0.5f * 0.1f, result.Position.x, Tolerance);
        }

        #endregion

        #region Target mode

        // Landing exactly ON the target is what makes the next frame's distance exactly zero. A step
        // of the remaining distance leaves a float-epsilon residue the same size as the "is there any
        // distance left" test, which made a held, motionless cursor flicker between moving and stopped.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_TargetWithinOneStep_SnapsExactlyOntoIt()
        {
            var target = new float2(0.25f, 0f);
            var result = AvatarStepMath.Step(Walking(), true, target, float2.zero, Speeds(), 0.1f);

            Assert.AreEqual(target.x, result.Position.x);
            Assert.AreEqual(target.y, result.Position.y);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_TargetFurtherThanOneStep_ChasesAtWalkSpeed()
        {
            var result = AvatarStepMath.Step(Walking(), true, new float2(100f, 0f), float2.zero,
                Speeds(), 0.1f);

            Assert.IsTrue(result.Moving);
            Assert.AreEqual(MoveSpeed * 0.1f, result.Position.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_StandingOnTarget_IsArrivedAndNotMoving()
        {
            var position = new float2(5f, 5f);
            var result = AvatarStepMath.Step(Walking(position), true,
                position + new float2(AvatarStepMath.ArrivedDistance * 0.5f, 0f), float2.zero,
                Speeds(), 0.1f);

            Assert.IsTrue(result.Arrived);
            Assert.IsFalse(result.Moving);
            Assert.AreEqual(position.x, result.Position.x, Tolerance);
        }

        #endregion

        #region Micro movement

        // WHAT THIS PINS IS THE DIFFERENCE BETWEEN "MOVING" AND "TRAVELLING", and it was a real
        // defect rather than a nicety: a followed route hands the avatar a target a few hundredths of
        // a unit away every frame, and TargetSpeed answered with the full walking speed because it
        // was read off the setting rather than off the travel. The avatar's own move trail is emitted
        // at that velocity, so during those small steps the particles were launched as if it were
        // sprinting while it crawled - and they sat under it instead of trailing behind it.
        //
        // The POSITION must not move by any of this. The snap onto the target was already exact; what
        // changed is only what the step reports about itself.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_TargetCloserThanOneStep_ReportsTheSpeedActuallyTravelled()
        {
            const float dt = 0.1f;
            var target = new float2(0.25f, 0f);
            var result = AvatarStepMath.Step(Walking(), true, target, float2.zero, Speeds(), dt);

            Assert.IsTrue(result.Moving);
            Assert.AreEqual(0.25f / dt, result.TargetSpeed, Tolerance);
            Assert.Less(result.TargetSpeed, MoveSpeed);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_TargetFurtherThanOneStep_StillReportsFullWalkSpeed()
        {
            var result = AvatarStepMath.Step(Walking(), true, new float2(100f, 0f), float2.zero,
                Speeds(), 0.1f);

            Assert.AreEqual(MoveSpeed, result.TargetSpeed, Tolerance);
        }

        // The throttle is measured after the per-frame scaling, so a level that halves the player's
        // speed halves what full speed MEANS rather than making every step read as a crawl.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_ScaledSpeed_ThrottlesAgainstTheScaledSpeed()
        {
            const float dt = 0.1f;
            var result = AvatarStepMath.Step(Walking(), true, new float2(100f, 0f), float2.zero,
                Speeds(0.5f), dt);

            Assert.AreEqual(MoveSpeed * 0.5f, result.TargetSpeed, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_ThrottledApproach_LandsOnTheTargetExactly()
        {
            var target = new float2(0.03f, 0.04f);
            var result = AvatarStepMath.Step(Walking(), true, target, float2.zero, Speeds(), 0.1f);

            Assert.AreEqual(target.x, result.Position.x);
            Assert.AreEqual(target.y, result.Position.y);
        }

        // NEITHER OF THE TWO UNCONTROLLED BRANCHES MAY BE THROTTLED. Both cover a distance the
        // balance is built on rather than closing on a point, and clamping either to what is left in
        // front of it is the bug the dash's own header describes: a dash with the target nearby would
        // do nothing at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_DashTowardsANearTarget_KeepsFullDashSpeed()
        {
            var result = AvatarStepMath.Step(Dashing(new float2(1f, 0f)), true, new float2(0.01f, 0f),
                float2.zero, Speeds(), 0.1f);

            Assert.AreEqual(DashSpeed, result.TargetSpeed, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Step_KnockedBackTowardsANearTarget_KeepsFullKnockoutSpeed()
        {
            var result = AvatarStepMath.Step(Knocked(new float2(0f, 1f)), true, new float2(0.01f, 0f),
                float2.zero, Speeds(), 0.1f);

            Assert.AreEqual(KnockoutSpeed, result.TargetSpeed, Tolerance);
        }

        #endregion

        #region Dash

        // A dash covers dashSpeed * dashTime by design. Clamping it to the distance left would make a
        // dash with the target nearby do nothing at all, which destroys the fixed dash distance the
        // whole dashSpeed/dashTime balance is built on.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_DashingPastANearTarget_OvershootsInsteadOfSnapping()
        {
            var target = new float2(0.25f, 0f);
            var result = AvatarStepMath.Step(Dashing(new float2(1f, 0f)), true, target, float2.zero,
                Speeds(), 0.1f);

            Assert.AreEqual(DashSpeed * 0.1f, result.Position.x, Tolerance);
            Assert.Greater(result.Position.x, target.x);
        }

        // A dash keeps the direction it was LAUNCHED with rather than re-aiming at the target every
        // frame: a re-aimed dash reverses the moment it overshoots and covers nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_DashingAwayFromTheTarget_KeepsTheLaunchDirection()
        {
            var result = AvatarStepMath.Step(Dashing(new float2(-1f, 0f)), true, new float2(10f, 0f),
                float2.zero, Speeds(), 0.1f);

            Assert.Less(result.Position.x, 0f);
        }

        // Launched from a standstill there is no direction to keep, so it goes where the avatar faces.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_DashingWithNoLaunchDirection_UsesTheIdleAngle()
        {
            var state = new AvatarStepState(float2.zero, BHMath.HalfPI, true, false, false,
                float2.zero, float2.zero);

            var result = AvatarStepMath.Step(state, false, float2.zero, float2.zero, Speeds(), 0.1f);

            Assert.AreEqual(0f, result.Position.x, Tolerance);
            Assert.AreEqual(DashSpeed * 0.1f, result.Position.y, Tolerance);
        }

        #endregion

        #region Damage outranks everything

        // "Uncontrolled" is an ORDERING, not a flag: a dash that still steered during a knockback
        // would let the player cancel their own knockback by pressing a button.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_InDamage_IgnoresTheInputAndFliesTheKnockout()
        {
            var result = AvatarStepMath.Step(Knocked(new float2(0f, 1f)), false, float2.zero,
                new float2(1f, 0f), Speeds(), 0.1f);

            Assert.AreEqual(0f, result.Position.x, Tolerance);
            Assert.AreEqual(KnockoutSpeed * 0.1f, result.Position.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Step_InDamageAndInDash_StillFliesTheKnockout()
        {
            var result = AvatarStepMath.Step(Knocked(new float2(0f, 1f), inDash: true), false,
                float2.zero, new float2(1f, 0f), Speeds(), 0.1f);

            Assert.AreEqual(KnockoutSpeed * 0.1f, result.Position.y, Tolerance);
        }

        #endregion
    }
}
