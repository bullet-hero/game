using BH.GamePlayer.Bots.Reflex.Models;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // What a cached ring is an answer TO. Everything here is a case where reusing the cache would be
    // silently wrong rather than merely stale - the bot would go on dodging a level that no longer
    // exists, and nothing on screen would say so.
    //
    // The frozen half (Stride 0) is the case worth reading twice: a paused level is NOT a degenerate
    // stride to be clamped away. It is a mode where the head slot is the only slot there is, the whole
    // horizon is known, and the bot is expected to play well - see the plan's "speed == 0" section.

    /// <summary>
    /// <see cref="ReflexRingKey"/>: when a cached lookahead ring still answers for the tick being asked
    /// about, and when it has to be thrown away.
    /// </summary>
    public class ReflexRingKeyTests
    {
        private static ReflexRingKey Key(int anchor = 100, int stride = 2, int framerate = 60,
            uint seed = 7u, int version = 1)
            => new(anchor, stride, framerate, seed, version);

        #region Identity

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SameInputs_AreTheSameKey()
            => Assert.AreEqual(Key(), Key());

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SeedChange_IsADifferentKey()
            => Assert.AreNotEqual(Key(), Key(seed: 8u));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FramerateChange_IsADifferentKey()
            => Assert.AreNotEqual(Key(), Key(framerate: 30));

        /// <summary> The playhead can sit still while the level changes under it - an edit, an undo, a
        /// history jump, a reseed. Nothing about the frame number can notice that, which is the only
        /// reason this field exists. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LevelVersionBump_IsADifferentKey()
            => Assert.AreNotEqual(Key(), Key(version: 2));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SignFlip_IsADifferentKey()
            => Assert.AreNotEqual(Key(stride: 2), Key(stride: -2));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Invalid_IsNeverEqualToARealKey()
            => Assert.AreNotEqual(ReflexRingKey.Invalid, Key());

        #endregion

        #region Forward playback

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotsAdvanced_TheAnchor_RollsByNothing()
            => Assert.AreEqual(0, Key(anchor: 100, stride: 2).SlotsAdvanced(100));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotsAdvanced_WalksForwardByTheStride()
        {
            var key = Key(anchor: 100, stride: 2);
            Assert.AreEqual(1, key.SlotsAdvanced(102));
            Assert.AreEqual(5, key.SlotsAdvanced(110));
        }

        // THE REGRESSION THIS FILE EXISTS FOR. The first version demanded that the playhead land
        // exactly on a slot boundary and threw the whole ring away otherwise. That is invisible at a
        // stride of one frame and catastrophic at any other: at a stride of three the playhead misses
        // the boundary on two ticks out of three, so the window was destroyed and rebuilt on two ticks
        // out of three, never grew past a slot or two and never went warm - and since a dash is gated
        // on being warm, the bot stopped dashing entirely as well. It read as "it only ever sees what
        // is already on screen", which is precisely what it had been reduced to.

        /// <summary> A frame between two boundaries rolls the ring by nothing and KEEPS it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotsAdvanced_BetweenBoundaries_RollsByNothing_AndKeepsTheRing()
        {
            var key = Key(anchor: 100, stride: 3);

            Assert.AreEqual(0, key.SlotsAdvanced(101));
            Assert.AreEqual(0, key.SlotsAdvanced(102));
            Assert.AreEqual(1, key.SlotsAdvanced(103));
            Assert.AreEqual(1, key.SlotsAdvanced(105));
            Assert.AreEqual(2, key.SlotsAdvanced(106));
        }

        /// <summary> And a frame of backward jitter is not a discontinuity either. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotsAdvanced_SubSlotJitter_IsNotADiscontinuity()
            => Assert.AreEqual(0, Key(anchor: 100, stride: 3).SlotsAdvanced(99));

        /// <summary> Jumping backwards past the anchor IS a discontinuity: the ring holds the future,
        /// and the past was never built. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotsAdvanced_BeforeTheAnchor_IsUnanswerable()
            => Assert.AreEqual(-1, Key(anchor: 100, stride: 3).SlotsAdvanced(94));

        #endregion

        #region Reverse playback

        /// <summary> A negative stride walks the ring backwards through the level, and slot indices
        /// stay non-negative - the window always follows the direction of time. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotsAdvanced_NegativeStride_WalksBackwards()
        {
            var key = Key(anchor: 100, stride: -2);
            Assert.AreEqual(0, key.SlotsAdvanced(100));
            Assert.AreEqual(1, key.SlotsAdvanced(98));
            Assert.AreEqual(5, key.SlotsAdvanced(90));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotsAdvanced_NegativeStride_ForwardFrameIsUnanswerable()
            => Assert.AreEqual(-1, Key(anchor: 100, stride: -3).SlotsAdvanced(106));

        #endregion

        #region Frozen

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Frozen_IsWhatStrideZeroMeans()
        {
            Assert.IsTrue(Key(stride: 0).IsFrozen);
            Assert.IsFalse(Key(stride: 1).IsFrozen);
            Assert.IsFalse(Key(stride: -1).IsFrozen);
        }

        /// <summary> While frozen the playhead does not move, so the anchor is the only frame the ring
        /// can answer for - and it answers with the head slot, never with nothing. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Frozen_TheAnchorIsTheOnlyAnswerableFrame()
        {
            var key = Key(anchor: 100, stride: 0);
            Assert.AreEqual(0, key.SlotsAdvanced(100));
            Assert.AreEqual(-1, key.SlotsAdvanced(101));
            Assert.AreEqual(-1, key.SlotsAdvanced(99));
        }

        /// <summary> Frozen and moving are different MODES, so the two can never compare equal however
        /// their other fields line up. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Frozen_IsNeverTheSameKeyAsMoving()
        {
            Assert.AreNotEqual(Key(stride: 0), Key(stride: 1));
            Assert.AreNotEqual(Key(stride: 0), Key(stride: -1));
        }

        #endregion
    }
}