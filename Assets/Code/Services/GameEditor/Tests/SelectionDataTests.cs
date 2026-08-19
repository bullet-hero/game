using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SelectionData - the picker's click-again-to-go-deeper walk. What is worth pinning is every
    /// way the walk must NOT continue: a click somewhere else, a stack that changed under a still
    /// cursor, and an index that would run past the results the collision pass actually produced.
    /// Each of those, left unchecked, hands the author an object other than the one under the
    /// cursor - which reads as the picker being broken rather than as a stale index.
    /// </summary>
    [TestFixture]
    public class SelectionDataTests
    {
        private const int Capacity = 16;

        // A FIELD rather than a `using var` local, and that is not style: a using declaration is
        // read-only, so every TryResolve on it would run against a defensive copy of the struct and
        // the walk would silently never advance - the tests below would all pass on the first entry.
        private SelectionData _data;

        [SetUp]
        public void SetUp() => _data = new SelectionData(Capacity);

        [TearDown]
        public void TearDown() => _data.Dispose();

        private static NativeArray<PickResult> Stack(params int[] ids)
        {
            var results = new NativeArray<PickResult>(Capacity, Allocator.Temp);
            for (var i = 0; i < ids.Length; i++)
                results[i] = new PickResult(new ObjectId(ids[i]), ids.Length - i);
            return results;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_FirstClick_TakesTheFrontOfTheStack()
        {
            using var stack = Stack(10, 11, 12);

            Assert.IsTrue(_data.TryResolve(float2.zero, stack, 3, out var result));
            Assert.AreEqual(10, result.ObjectId.value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_ClickingTheSamePointAgain_GoesOneDeeperAndThenWrapsAround()
        {
            using var stack = Stack(10, 11, 12);
            var point = new float2(3f, -2f);

            _data.TryResolve(point, stack, 3, out var first);
            _data.TryResolve(point, stack, 3, out var second);
            _data.TryResolve(point, stack, 3, out var third);
            _data.TryResolve(point, stack, 3, out var fourth);

            Assert.AreEqual(10, first.ObjectId.value);
            Assert.AreEqual(11, second.ObjectId.value);
            Assert.AreEqual(12, third.ObjectId.value);
            Assert.AreEqual(10, fourth.ObjectId.value, "the walk wraps rather than running off the end");
        }

        // A different point is a different question, even when the same objects lie under both -
        // without this the depth reached over there follows the cursor here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_AClickElsewhere_StartsFromTheFrontAgain()
        {
            using var stack = Stack(10, 11, 12);

            _data.TryResolve(new float2(1f, 1f), stack, 3, out _);
            _data.TryResolve(new float2(1f, 1f), stack, 3, out var deeper);
            _data.TryResolve(new float2(5f, 1f), stack, 3, out var elsewhere);

            Assert.AreEqual(11, deeper.ObjectId.value);
            Assert.AreEqual(10, elsewhere.ObjectId.value);
        }

        // The level goes on playing under a still cursor, so "the same point" is not "the same
        // objects" - an index into a list that has been replaced means nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_TheStackChangingUnderAStillCursor_StartsFromTheFrontAgain()
        {
            using var before = Stack(10, 11, 12);
            using var after = Stack(20, 21, 22);
            var point = new float2(0.5f, 0.5f);

            _data.TryResolve(point, before, 3, out _);
            _data.TryResolve(point, after, 3, out var fresh);

            Assert.AreEqual(20, fresh.ObjectId.value);
        }

        // The one that reads past the results if the index is bounded by the OLD count: three
        // objects, walk to the last of them, then one leaves the frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_AShrunkenStack_NeverReadsPastTheResults()
        {
            using var three = Stack(10, 11, 12);
            using var two = Stack(10, 11);
            var point = float2.zero;

            _data.TryResolve(point, three, 3, out _);
            _data.TryResolve(point, three, 3, out _);
            _data.TryResolve(point, three, 3, out var last);
            Assert.AreEqual(12, last.ObjectId.value);

            // Two guards have to hold here, and only one of them is the stack check: the walk had
            // reached index 2, which no longer exists. Restarting is what the changed stack asks
            // for; the bound is what makes even a matching stack safe.
            Assert.IsTrue(_data.TryResolve(point, two, 2, out var shrunk));
            Assert.AreEqual(10, shrunk.ObjectId.value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resolve_NothingUnderTheCursor_ResolvesNothingAndForgetsTheWalk()
        {
            using var stack = Stack(10, 11, 12);
            using var empty = Stack();
            var point = float2.zero;

            _data.TryResolve(point, stack, 3, out _);
            Assert.IsFalse(_data.TryResolve(point, empty, 0, out _));

            _data.TryResolve(point, stack, 3, out var afterMiss);
            Assert.AreEqual(10, afterMiss.ObjectId.value, "a miss restarts the walk");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Forget_DropsTheWalkWithoutAClick()
        {
            using var stack = Stack(10, 11, 12);
            var point = float2.zero;

            _data.TryResolve(point, stack, 3, out _);
            _data.Forget();
            _data.TryResolve(point, stack, 3, out var result);

            Assert.AreEqual(10, result.ObjectId.value);
        }
    }
}
