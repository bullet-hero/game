using BH.Services.Menu.Services.Attacks;
using NUnit.Framework;

namespace BH.Services.Menu.Tests
{
    // The director is the one piece of the arena that is testable without a level, a scope or a
    // clock: deltaTime arrives as an argument and nothing inside it touches UnityEngine. What is
    // pinned here is the pacing contract the whole "not too fast, not too hard" story rests on -
    // the arena's bot is REACTIVE (see ReflexProfile.MenuArena), so a closed field is not a hard
    // moment for it, it is an unfair one, and both of these guards are what keep the field open.

    public class MenuAttackDirectorTests
    {
        private const float Frame = 1f / 60f;
        private const float Gap = 1.5f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Director_NeverFiresPastTheConcurrencyCap()
        {
            const int cap = 3;
            var director = new MenuAttackDirector(1234u, cap, Gap, 5);
            var live = 0;

            for (var i = 0; i < 10_000; i++)
            {
                if (director.Advance(Frame, live, out _)) live++;

                // Something leaves the arena every so often, so the cap is approached from both
                // sides rather than simply saturating once and staying there.
                if (i % 40 == 0 && live > 0) live--;

                Assert.LessOrEqual(live, cap, "the director fired into a full arena");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Director_HoldsTheMinimumGapBetweenWaves()
        {
            var director = new MenuAttackDirector(7u, 64, Gap, 5);
            var sinceLast = 0f;
            var fired = 0;

            for (var i = 0; i < 10_000; i++)
            {
                sinceLast += Frame;
                if (!director.Advance(Frame, 0, out _)) continue;

                fired++;

                // The FIRST wave is exempt, and deliberately: the director is born ready so the arena
                // has something on screen the moment it opens rather than one gap later. What this
                // pins is the spacing between CONSECUTIVE waves.
                if (fired > 1)
                    Assert.GreaterOrEqual(sinceLast, Gap - Frame, "two waves fired too close together");

                sinceLast = 0f;
            }

            Assert.Greater(fired, 1, "fewer than two waves fired, so the gap assertion proved nothing");
        }

        // A crowded arena must DELAY a wave, never cancel the clock: once room appears the next wave
        // is due immediately, which is what stops a busy stretch from being followed by a lull the
        // player reads as the background having stopped.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Director_FiresAsSoonAsRoomAppears()
        {
            var director = new MenuAttackDirector(11u, 1, Gap, 5);

            for (var i = 0; i < 600; i++)
                Assert.IsFalse(director.Advance(Frame, 1, out _), "it fired into a full arena");

            Assert.IsTrue(director.Advance(Frame, 0, out _),
                "the wait should already be over by the time room appears");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Director_OnlyEverPicksAnAttackThatExists()
        {
            const int attacks = 5;
            var director = new MenuAttackDirector(99u, 64, Gap, attacks);

            for (var i = 0; i < 10_000; i++)
            {
                if (!director.Advance(Frame, 0, out var index)) continue;

                Assert.GreaterOrEqual(index, 0);
                Assert.Less(index, attacks);
            }
        }

        // Zero is the one seed Unity.Mathematics.Random rejects outright, and the arena seeds itself
        // off the clock - so it is reachable in production and nowhere else would catch it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Director_SurvivesAZeroSeed()
        {
            var director = new MenuAttackDirector(0u, 4, Gap, 5);

            Assert.IsTrue(director.Advance(Frame, 0, out var index));
            Assert.GreaterOrEqual(index, 0);
            Assert.AreNotEqual(0u, director.NextSeed(), "a wave seed of zero would throw downstream");
        }
    }
}