using BH.Core.Models;
using BH.SDK.Rules;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Core.Tests
{
    // THE CURVE IS THE FEATURE, so most of these assert its SHAPE rather than a value: an arrival
    // that reaches its size early and a departure that reaches nothing late are the two things a
    // player actually reads, and both survive a change of ease while a hard-coded sample of the
    // curve would not. The two that do pin numbers pin the ends, which may never move.
    //
    // The hitbox case is the one worth reading twice. It spans two assemblies - the ease lives here
    // and CollisionScale in the SDK - so nothing but a test can state that the spawn's overshoot
    // stays inside the drawn silhouette, and it is exactly the kind of relation that quietly stops
    // holding when somebody makes the pop bouncier.

    public class AvatarPresenceRampTests
    {
        private const float Tolerance = 1e-5f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFreshRamp_IsNotRunning()
        {
            var ramp = new AvatarPresenceRamp();

            Assert.IsFalse(ramp.IsRunning);
            Assert.AreEqual(AvatarPresenceRamp.Phase.None, ramp.Current);
            Assert.IsFalse(ramp.Step(0.1f, out _, out _), "a ramp nobody started must write nothing");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BothHalves_StartAndEndOnTheirOwnEnds()
        {
            Assert.AreEqual(0f, AvatarPresenceRamp.Resolve(AvatarPresenceRamp.Phase.Spawning, 0f), Tolerance);
            Assert.AreEqual(1f, AvatarPresenceRamp.Resolve(AvatarPresenceRamp.Phase.Spawning, 1f), Tolerance);
            Assert.AreEqual(1f, AvatarPresenceRamp.Resolve(AvatarPresenceRamp.Phase.Despawning, 0f), Tolerance);
            Assert.AreEqual(0f, AvatarPresenceRamp.Resolve(AvatarPresenceRamp.Phase.Despawning, 1f), Tolerance);
        }

        // A BIRTH IS A POP: it goes past its own size and comes back. Asserted as "there exists a
        // point above 1" rather than as a peak value, so the ease may be retuned but not reversed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheSpawn_OvershootsItsOwnSize()
        {
            var peak = 0f;
            for (var i = 0; i <= 100; i++)
                peak = math.max(peak, AvatarPresenceRamp.Resolve(AvatarPresenceRamp.Phase.Spawning, i / 100f));

            Assert.Greater(peak, 1f, "a spawn has to read as being put there, which is an overshoot");
        }

        // AND THE OVERSHOOT MAY NOT MAKE THE AVATAR EASIER TO HIT THAN IT LOOKS. CollisionScale is
        // the promise that the hitbox is smaller than the silhouette; this is that promise held
        // against the worst frame of the pop.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheSpawnOvershoot_KeepsTheHitboxInsideTheSilhouette()
        {
            var peak = 0f;
            for (var i = 0; i <= 100; i++)
                peak = math.max(peak, AvatarPresenceRamp.Resolve(AvatarPresenceRamp.Phase.Spawning, i / 100f));

            Assert.Less(AvatarRules.CollisionScale * peak, 0.5f,
                "at the peak of the spawn pop the hitbox must still be smaller than what is drawn");
        }

        // A DEATH IS A DECAY: half the time in, most of the size is already gone. That is what makes
        // it compress to a point and hold rather than blink out, and it is the half of the pair the
        // author asked for by name.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheDespawn_LosesMostOfItsSizeInTheFirstHalf()
        {
            var half = AvatarPresenceRamp.Resolve(AvatarPresenceRamp.Phase.Despawning, 0.5f);

            Assert.Less(half, 0.5f, "a despawn has to read as a decay, not as a linear shrink");
            Assert.Greater(half, 0f, "and it must not be gone before the halfway point either");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheDespawn_NeverGrows()
        {
            var previous = float.MaxValue;
            for (var i = 0; i <= 100; i++)
            {
                var value = AvatarPresenceRamp.Resolve(AvatarPresenceRamp.Phase.Despawning, i / 100f);
                Assert.LessOrEqual(value, previous + Tolerance, $"the despawn grew back at t={i / 100f}");
                previous = value;
            }
        }

        // Stepping past the end lands EXACTLY on the end and says so once - a caller that removes
        // the avatar on `finished` must not be told twice, and one that draws `presence` must not be
        // left a float away from nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AFinishedHalf_LandsExactlyAndReportsOnce()
        {
            var ramp = new AvatarPresenceRamp();
            ramp.BeginDespawn();

            Assert.IsTrue(ramp.Step(AvatarRules.SpawnTime * 2f, out var presence, out var finished));
            Assert.AreEqual(0f, presence, Tolerance);
            Assert.IsTrue(finished);
            Assert.IsFalse(ramp.IsRunning);

            Assert.IsFalse(ramp.Step(0.1f, out _, out var again), "a landed ramp keeps running nothing");
            Assert.IsFalse(again, "and must never report finishing a second time");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ASpawn_ReachesItsFullSizeInSpawnTime()
        {
            var ramp = new AvatarPresenceRamp();
            ramp.BeginSpawn();

            var elapsed = 0f;
            var presence = 0f;
            var finished = false;
            while (elapsed < AvatarRules.SpawnTime * 2f && !finished)
            {
                elapsed += 1f / 60f;
                ramp.Step(1f / 60f, out presence, out finished);
            }

            Assert.IsTrue(finished, "a spawn has to land inside twice its own duration");
            Assert.AreEqual(1f, presence, Tolerance);
            Assert.LessOrEqual(elapsed, AvatarRules.SpawnTime + 1f / 60f);
        }

        // A death during an arrival, or an arrival during a death, is ordinary for a run being
        // rewound - both restart the half rather than blending, and there is no base value to
        // protect because both ends of this ramp are literally 0 and 1.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReEntering_RestartsTheHalfItIsGiven()
        {
            var ramp = new AvatarPresenceRamp();
            ramp.BeginSpawn();
            ramp.Step(AvatarRules.SpawnTime * 0.5f, out _, out _);

            ramp.BeginDespawn();

            Assert.AreEqual(AvatarPresenceRamp.Phase.Despawning, ramp.Current);
            Assert.AreEqual(0f, ramp.Elapsed, Tolerance);

            ramp.Step(0f, out var presence, out _);
            Assert.AreEqual(1f, presence, Tolerance, "a despawn starts from a whole avatar");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Cancel_SettlesOnTheEndItWasHeadingFor()
        {
            var spawning = new AvatarPresenceRamp();
            spawning.BeginSpawn();
            Assert.IsTrue(spawning.Cancel(out var spawned));
            Assert.AreEqual(1f, spawned, Tolerance);
            Assert.IsFalse(spawning.IsRunning);

            var despawning = new AvatarPresenceRamp();
            despawning.BeginDespawn();
            Assert.IsTrue(despawning.Cancel(out var despawned));
            Assert.AreEqual(0f, despawned, Tolerance);

            var idle = new AvatarPresenceRamp();
            Assert.IsFalse(idle.Cancel(out _), "a ramp nobody started must not write a value");
        }
    }
}
