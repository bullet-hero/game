using System.Collections.Generic;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    [TestFixture]
    public class HashRandomTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Hash_SameInputs_SameResult()
        {
            var first = HashRandom.Hash(12345u, 10, 20, 30, 40, 1);
            var second = HashRandom.Hash(12345u, 10, 20, 30, 40, 1);

            Assert.AreEqual(first, second);
        }

        // One test per input rather than one loop over them: a hash that ignores exactly one of its
        // arguments is the failure this whole system has to rule out, and a loop would report it as
        // "something differs" instead of naming which coordinate went dead.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Hash_EveryInputChangesResult()
        {
            var baseline = HashRandom.Hash(12345u, 10, 20, 30, 40, 1);

            Assert.AreNotEqual(baseline, HashRandom.Hash(12346u, 10, 20, 30, 40, 1), "seed is ignored");
            Assert.AreNotEqual(baseline, HashRandom.Hash(12345u, 11, 20, 30, 40, 1), "a is ignored");
            Assert.AreNotEqual(baseline, HashRandom.Hash(12345u, 10, 21, 30, 40, 1), "b is ignored");
            Assert.AreNotEqual(baseline, HashRandom.Hash(12345u, 10, 20, 31, 40, 1), "c is ignored");
            Assert.AreNotEqual(baseline, HashRandom.Hash(12345u, 10, 20, 30, 41, 1), "d is ignored");
            Assert.AreNotEqual(baseline, HashRandom.Hash(12345u, 10, 20, 30, 40, 2), "channel is ignored");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Hash_ZeroInputs_DoesNotCollapse()
        {
            var allZero = HashRandom.Hash(0u, 0, 0, 0, 0, 0);
            var oneChannelOver = HashRandom.Hash(0u, 0, 0, 0, 0, 1);

            Assert.AreNotEqual(0u, allZero);
            Assert.AreNotEqual(allZero, oneChannelOver);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFloat01_StaysInsideUnitRange()
        {
            for (var i = 0; i < 512; i++)
            {
                var value = HashRandom.ToFloat01(HashRandom.Hash(7u, i, 0, 0, 0, 0));
                Assert.GreaterOrEqual(value, 0f);
                Assert.Less(value, 1f);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToFloatM11_StaysInsideSignedRange()
        {
            for (var i = 0; i < 512; i++)
            {
                var value = HashRandom.ToFloatM11(HashRandom.Hash(7u, i, 0, 0, 0, 0));
                Assert.GreaterOrEqual(value, -1f);
                Assert.Less(value, 1f);
            }
        }

        // Not a statistical quality bar - just enough to catch a mixing step that folds a whole
        // input band onto a handful of outputs, which is what a broken rotate/multiply looks like.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Hash_SequentialInputs_SpreadAcrossBuckets()
        {
            const int samples = 4096;
            const int buckets = 16;

            var counts = new int[buckets];
            for (var i = 0; i < samples; i++)
            {
                var value = HashRandom.ToFloat01(HashRandom.Hash(99u, i, 0, 0, 0, 0));
                counts[(int)(value * buckets)]++;
            }

            var expected = samples / buckets;
            foreach (var count in counts)
            {
                Assert.Greater(count, expected / 2, "a bucket is starved - mixing folds inputs together");
                Assert.Less(count, expected * 2, "a bucket is crowded - mixing folds inputs together");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Hash_NeighbouringCoordinates_DoNotRepeat()
        {
            var seen = new HashSet<uint>();

            for (var layer = 0; layer < 64; layer++)
            for (var frame = 0; frame < 64; frame++)
                seen.Add(HashRandom.Hash(5u, frame, layer, 0, 0, 0));

            Assert.AreEqual(64 * 64, seen.Count);
        }
    }
}
