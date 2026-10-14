using BH.Services.Shared.Avatars;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    /// <summary> <see cref="AvatarWander"/>: the walk stays in its box, moves far between waypoints and
    /// dashes once every few of them. </summary>
    public class AvatarWanderTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheWalk_StaysInsideItsBox_AndMovesFarBetweenWaypoints()
        {
            var half = new float2(3f, 2f);
            for (var waypoint = 0; waypoint < 200; waypoint++)
            {
                var time = (waypoint + 0.5) * AvatarWander.WaypointTime;
                var target = AvatarWander.Target(time, half);
                Assert.LessOrEqual(math.abs(target.x), half.x + 1e-4f);
                Assert.LessOrEqual(math.abs(target.y), half.y + 1e-4f);

                var next = AvatarWander.Target(time + AvatarWander.WaypointTime, half);
                Assert.Greater(math.distance(target / half, next / half), 0.4f, $"waypoint {waypoint}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ADash_FallsOnceEveryFewWaypoints_WhateverTheFrameRate()
        {
            const int cycles = 10;
            foreach (var step in new[] { 1.0 / 30, 1.0 / 60, 1.0 / 144 })
            {
                var dashes = 0;
                var steps = (int)((cycles * AvatarWander.DashEvery + 0.5) * AvatarWander.WaypointTime / step);
                for (var i = 1; i <= steps; i++)
                    if (AvatarWander.DashesBetween((i - 1) * step, i * step))
                        dashes++;

                Assert.AreEqual(cycles, dashes, $"step {step}");
            }

            Assert.IsFalse(AvatarWander.DashesBetween(5.0, 5.0));
        }
    }
}