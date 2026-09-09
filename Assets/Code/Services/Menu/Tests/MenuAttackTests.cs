using System.Collections.Generic;
using System.Linq;
using System.Text;
using BH.SDK.Models.Primitives;
using BH.SDK.Transforms;
using BH.Services.Menu.Models;
using BH.Services.Menu.Services.Attacks;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.Menu.Tests
{
    // THE MENU'S ARENA IS THE PROJECT'S DEMO, AND IT IS ALSO THE ONE PLACE A HAZARD IS EMITTED WITH
    // NO LEVEL BEHIND IT. Six presets place every hazard the player sees behind the main menu, and
    // the bot dodging them is REACTIVE rather than predictive: an inframe object holds one keyframe
    // per field, so the reflex ring sees K identical snapshots and the arena runs `RingSlots` = 1.
    // A dodger with no lead time cannot thread a gap that needs timing - so a wave that closes the
    // field is not a hard moment, it is an unfair one, and the presets are tuned around exactly that.
    //
    // WHAT MAKES ALL SIX TESTABLE IS ONE DECISION IN `IMenuAttack`: the spawner is an ARGUMENT and
    // the context is a struct. No level, no `LevelState`, no pool, no camera - a recording spawner
    // and a `MenuAttackContext` are the whole fixture, which is what `IHazardSpawner`'s own header
    // says it is for. Everything below is therefore ordinary EditMode arithmetic over what the six
    // presets actually placed.
    //
    // FOUR PROPERTIES ARE CHECKED FOR EVERY PRESET, and each is a way the arena has of going wrong
    // without looking wrong:
    //
    //   it never exceeds its own `MaxHazardsPerWave`  - the director refuses an attack the arena has
    //     no room for, and it decides using that number, so a preset that overshoots it fills the
    //     field past the cap that keeps the field open;
    //   it never exceeds `FreeCapacity`               - the same cap seen from the other side, and
    //     the one a spawner at its limit reports by refusing;
    //   it stops the moment a spawn is refused        - a preset that keeps calling past a `false`
    //     has decided the cap is advisory;
    //   it is reproducible from its seed              - the arena is not authored content, but a
    //     wave that differs per call cannot be reasoned about at all, and the seed is the only
    //     thing an author can hold on to.
    //
    // Placement itself is checked per preset where the preset has something specific to promise -
    // a volley is born OUTSIDE the frame so it enters rather than appearing, an aimed shot is aimed
    // at the avatar, a bloom leaves a clearance around it.

    /// <summary> The six menu-arena attack presets: what they place, how many, and that a seed
    /// reproduces it. </summary>
    public class MenuAttackTests
    {
        private const float Tolerance = 1e-4f;

        // The real arena: 17.8 x 10 world units, the numbers every shipped speed is chosen against.
        private const float ArenaWidth = 17.8f;
        private const float ArenaHeight = 10f;

        /// <summary> Records what an attack placed instead of building anything. </summary>
        private sealed class RecordingSpawner : IHazardSpawner
        {
            public readonly List<(ShapeId Shape, ShapeId Collider, RectTransform2D Transform,
                float4 Color, MenuHazard Hazard)> Spawned = new();

            /// <summary> How many more it will accept before refusing. </summary>
            public int Capacity = int.MaxValue;

            public int Refusals { get; private set; }

            public bool TrySpawn(ShapeId shapeId, ShapeId colliderId, in RectTransform2D transform,
                float4 color, in MenuHazard hazard)
            {
                if (Spawned.Count >= Capacity)
                {
                    Refusals++;
                    return false;
                }

                Spawned.Add((shapeId, colliderId, transform, color, hazard));
                return true;
            }
        }

        private static MenuAttackTuning Tuning() => new(0.5f, 0.35f, new float4(1f, 0.3f, 0.3f, 1f));

        private static RectTransform2D Camera() => new(float2.zero, 0f, new float2(ArenaWidth, ArenaHeight));

        private static MenuAttackContext Context(int freeCapacity = 64, uint seed = 12345u,
            float2 avatar = default)
            => new(Camera(), avatar, freeCapacity, seed);

        /// <summary> The six shipped presets, with the shape of the numbers they ship with. </summary>
        private static IEnumerable<(string Name, IMenuAttack Attack)> Presets()
        {
            var tuning = Tuning();

            yield return ("Volley", new VolleyAttack(tuning, 7, 6f));
            yield return ("Rain", new RainAttack(tuning, 7, 5f, 0.35f));
            yield return ("Aimed", new AimedAttack(tuning, 3, 4f));
            yield return ("Bloom", new BloomAttack(tuning, 0.5f, 2.5f, 3f));
            yield return ("Sweep", new SweepAttack(tuning, 1.5f, 0.4f, 4f, 0.9f));
            yield return ("ClosingRing", new ClosingRingAttack(tuning, 2.5f, 1.2f));
        }

        private static string Report(List<string> failures)
        {
            var builder = new StringBuilder();
            builder.Append(failures.Count).Append(" preset(s) break the arena's contract:");
            foreach (var failure in failures) builder.Append('\n').Append("  ").Append(failure);
            return builder.ToString();
        }

        #region What every preset promises

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryPreset_PlacesSomething()
        {
            var failures = new List<string>();

            foreach (var (name, attack) in Presets())
            {
                var spawner = new RecordingSpawner();
                attack.Emit(spawner, Context());

                if (spawner.Spawned.Count == 0)
                    failures.Add($"{name} placed nothing at all - every other check below is vacuous");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // The director refuses an attack the arena has no room for, and it decides with this number.
        // A preset that places more than it declares fills the field past the cap that keeps it open.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoPreset_PlacesMoreThanItDeclares()
        {
            var failures = new List<string>();

            foreach (var (name, attack) in Presets())
            {
                // Several seeds, because a count can depend on a random draw.
                for (var seed = 1u; seed <= 24u; seed++)
                {
                    var spawner = new RecordingSpawner();
                    attack.Emit(spawner, Context(seed: seed));

                    if (spawner.Spawned.Count > attack.MaxHazardsPerWave)
                    {
                        failures.Add($"{name} placed {spawner.Spawned.Count} with seed {seed}, " +
                                     $"declaring {attack.MaxHazardsPerWave}");
                        break;
                    }
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoPreset_PlacesMoreThanTheFreeCapacity()
        {
            var failures = new List<string>();

            foreach (var (name, attack) in Presets())
            foreach (var capacity in new[] { 1, 2, 3 })
            {
                var spawner = new RecordingSpawner();
                attack.Emit(spawner, Context(freeCapacity: capacity));

                if (spawner.Spawned.Count > capacity)
                    failures.Add($"{name} placed {spawner.Spawned.Count} into a free capacity of {capacity}");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // Zero room means zero hazards - the one case where "place something" is the wrong answer,
        // and the guard every preset opens with.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoPreset_PlacesAnythingWithNoRoomAtAll()
        {
            var failures = new List<string>();

            foreach (var (name, attack) in Presets())
            {
                var spawner = new RecordingSpawner();
                attack.Emit(spawner, Context(freeCapacity: 0));

                if (spawner.Spawned.Count != 0)
                    failures.Add($"{name} placed {spawner.Spawned.Count} with no free capacity");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // A refusal is the spawner saying the arena is full. A preset that keeps calling past one
        // has decided the cap is advisory, and the field closes on a dodger that cannot time a gap.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoPreset_KeepsSpawningAfterARefusal()
        {
            var failures = new List<string>();

            foreach (var (name, attack) in Presets())
            {
                // A capacity of one lets exactly one through, so anything past it is a refusal - and
                // a preset that stops on the first one produces at most a single refusal.
                var spawner = new RecordingSpawner { Capacity = 1 };
                attack.Emit(spawner, Context());

                if (spawner.Refusals > 1)
                    failures.Add($"{name} was refused {spawner.Refusals} times - it kept going past the first");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // The arena is not authored content and nothing replays it, but a wave that differs between
        // two calls with one seed cannot be reasoned about at all - and the seed is the only handle
        // anybody has on what the background is doing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryPreset_IsReproducibleFromItsSeed()
        {
            var failures = new List<string>();

            foreach (var (name, attack) in Presets())
            {
                var first = new RecordingSpawner();
                var second = new RecordingSpawner();

                attack.Emit(first, Context(seed: 4242u));
                attack.Emit(second, Context(seed: 4242u));

                if (first.Spawned.Count != second.Spawned.Count)
                {
                    failures.Add($"{name} placed {first.Spawned.Count} then {second.Spawned.Count}");
                    continue;
                }

                for (var i = 0; i < first.Spawned.Count; i++)
                {
                    var a = first.Spawned[i].Transform.position;
                    var b = second.Spawned[i].Transform.position;

                    if (math.any(math.abs(a - b) > Tolerance))
                    {
                        failures.Add($"{name} hazard {i} landed at {a} then {b} for one seed");
                        break;
                    }
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // Two different seeds must not produce the same wave, or the seed is decorative and the
        // background repeats itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryPreset_VariesWithTheSeed()
        {
            var failures = new List<string>();

            foreach (var (name, attack) in Presets())
            {
                var positions = new HashSet<float2>();

                for (var seed = 1u; seed <= 32u; seed++)
                {
                    var spawner = new RecordingSpawner();
                    attack.Emit(spawner, Context(seed: seed));

                    if (spawner.Spawned.Count > 0) positions.Add(spawner.Spawned[0].Transform.position);
                }

                if (positions.Count < 2)
                    failures.Add($"{name} placed its first hazard identically across 32 seeds");
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        // Every hazard is a live one carrying a real collider, which is what makes the arena an
        // inframe LEVEL rather than a decoration - a dead entry or a Null collider would be a hazard
        // the bot dodges and the player walks through, or the reverse.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryHazard_IsAliveAndCarriesACollider()
        {
            var failures = new List<string>();

            foreach (var (name, attack) in Presets())
            {
                var spawner = new RecordingSpawner();
                attack.Emit(spawner, Context());

                foreach (var (shape, collider, _, color, hazard) in spawner.Spawned)
                {
                    if (!hazard.Alive) failures.Add($"{name} placed a hazard that is not Alive");
                    if (hazard.Life <= 0f) failures.Add($"{name} placed a hazard with a life of {hazard.Life}");
                    if (hazard.Age != 0f) failures.Add($"{name} placed a hazard already {hazard.Age}s old");
                    if (collider == ShapeId.Null) failures.Add($"{name} placed a hazard with no collider");
                    if (shape == ShapeId.Null) failures.Add($"{name} placed an invisible hazard");
                    if (math.any(color != Tuning().Color))
                        failures.Add($"{name} placed a hazard in a colour the tuning did not give it");
                }
            }

            Assert.IsEmpty(failures, Report(failures));
        }

        #endregion

        #region Per-preset placement

        // Born a whole hazard outside the frame, so it ENTERS rather than appearing - a hazard that
        // materialised inside the arena is one the dodger had no chance to read.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Volley_StartsOutsideTheFrameAndTravelsAcrossIt()
        {
            var attack = new VolleyAttack(Tuning(), 7, 6f);
            var half = Camera().HalfFullSize;

            for (var seed = 1u; seed <= 16u; seed++)
            {
                var spawner = new RecordingSpawner();
                attack.Emit(spawner, Context(seed: seed));

                Assert.Greater(spawner.Spawned.Count, 0);

                foreach (var (_, _, transform, _, hazard) in spawner.Spawned)
                {
                    var position = transform.position;
                    var outside = math.abs(position.x) > half.x || math.abs(position.y) > half.y;

                    Assert.IsTrue(outside,
                        $"seed {seed}: a volley hazard started at {position}, inside {half * 2f}");
                    Assert.Greater(math.lengthsq(hazard.Velocity), 0f, "a volley hazard is not moving");
                }
            }
        }

        // A volley is thinned until it fits rather than packed tighter, which is what leaves a gap
        // wide enough to step through. The tuning's own FitAcross is the rule; this asserts the
        // preset honours it rather than laying out its full count regardless.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Volley_ThinsItselfRatherThanClosingTheField()
        {
            // A hazard wider than the arena's short axis can only ever fit one across it.
            var tuning = new MenuAttackTuning(6f, 3f, new float4(1f, 1f, 1f, 1f));
            var attack = new VolleyAttack(tuning, 12, 6f);

            var spawner = new RecordingSpawner();
            attack.Emit(spawner, Context());

            Assert.LessOrEqual(spawner.Spawned.Count, 2,
                "a wave of 6-unit hazards was packed across a 10-unit axis instead of being thinned");
            Assert.Greater(spawner.Spawned.Count, 0);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FitAcross_KeepsTheGapAndNeverAnswersZero()
        {
            var tuning = new MenuAttackTuning(1f, 1f, float4.zero);

            // Two units per hazard, so ten units hold five and one unit holds none - but the floor
            // is one, because a wave of nothing is not a wave.
            Assert.AreEqual(5, tuning.FitAcross(10f, 12));
            Assert.AreEqual(3, tuning.FitAcross(10f, 3), "the wanted count is a ceiling, not a target");
            Assert.AreEqual(1, tuning.FitAcross(1f, 12));
            Assert.AreEqual(1, tuning.FitAcross(0f, 12));
        }

        // Aimed at where the avatar IS - that is the whole preset, and the direction is the one
        // thing about it a reactive dodger has to read.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Aimed_SendsItsHazardsTowardTheAvatar()
        {
            var attack = new AimedAttack(Tuning(), 3, 4f);
            var avatar = new float2(3f, -2f);

            var spawner = new RecordingSpawner();
            attack.Emit(spawner, Context(seed: 99u, avatar: avatar));

            Assert.Greater(spawner.Spawned.Count, 0);

            foreach (var (_, _, transform, _, hazard) in spawner.Spawned)
            {
                var toAvatar = avatar - transform.position;
                var travel = hazard.Velocity;

                Assert.Greater(math.lengthsq(travel), 0f, "an aimed hazard is not moving");
                Assert.Greater(math.dot(math.normalize(toAvatar), math.normalize(travel)), 0f,
                    $"a hazard at {transform.position} travels {travel}, away from the avatar at {avatar}");
            }
        }

        // A bloom is a ring that grows, so the one thing it must not do is start ON the player.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Bloom_LeavesItsClearanceAroundTheAvatar()
        {
            const float clearance = 3f;
            var attack = new BloomAttack(Tuning(), 0.5f, clearance, 3f);
            var avatar = new float2(1f, 1f);

            for (var seed = 1u; seed <= 32u; seed++)
            {
                var spawner = new RecordingSpawner();
                attack.Emit(spawner, Context(seed: seed, avatar: avatar));

                foreach (var (_, _, transform, _, _) in spawner.Spawned)
                {
                    Assert.GreaterOrEqual(math.distance(transform.position, avatar), clearance - Tolerance,
                        $"seed {seed}: a bloom opened {math.distance(transform.position, avatar)} " +
                        $"from the avatar, inside its {clearance} clearance");
                }
            }
        }

        // The two growing presets are the ones the bot escapes by walking out of, so their size has
        // to actually change over the hazard's life - a ring that never grows is a static wall.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheRingPresets_ChangeSizeOverTheirLife()
        {
            foreach (var (name, attack) in new (string, IMenuAttack)[]
                     {
                         ("Bloom", new BloomAttack(Tuning(), 0.5f, 2.5f, 3f)),
                         ("ClosingRing", new ClosingRingAttack(Tuning(), 2.5f, 1.2f)),
                     })
            {
                var spawner = new RecordingSpawner();
                attack.Emit(spawner, Context(seed: 7u));

                Assert.Greater(spawner.Spawned.Count, 0, name);

                var hazard = spawner.Spawned[0].Hazard;
                Assert.IsTrue(math.any(math.abs(hazard.SizeEnd - hazard.SizeStart) > Tolerance),
                    $"{name} placed a hazard whose size never changes - it is a wall, not a ring");
            }
        }

        // A sweep turns rather than travels, so its own promise is the angular velocity - a beam
        // with none of it is a bar sitting still across the arena.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sweep_Turns()
        {
            var attack = new SweepAttack(Tuning(), 1.5f, 0.4f, 4f, 0.9f);

            var spawner = new RecordingSpawner();
            attack.Emit(spawner, Context(seed: 5u));

            Assert.AreEqual(1, spawner.Spawned.Count);
            Assert.AreNotEqual(0f, spawner.Spawned[0].Hazard.AngularVelocity,
                "a sweep that does not turn is a static bar");
        }

        // Rain falls, and the jitter is what keeps a column from arriving as one wall - so no two
        // drops of one wave may share a speed exactly.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Rain_GivesItsDropsDifferentSpeeds()
        {
            var attack = new RainAttack(Tuning(), 7, 5f, 0.35f);

            var spawner = new RecordingSpawner();
            attack.Emit(spawner, Context(seed: 3u));

            Assert.Greater(spawner.Spawned.Count, 1, "one drop proves nothing about jitter");

            var speeds = spawner.Spawned
                .Select(entry => math.length(entry.Hazard.Velocity))
                .ToList();

            Assert.Greater(speeds.Distinct().Count(), 1,
                "every drop of the wave falls at exactly one speed - the jitter reached nothing");
        }

        #endregion
    }
}