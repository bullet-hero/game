using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Shared.Collections;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    public class KeyframeOperationTests
    {
        // Exposes KeyframeOperation<,,>'s protected static sorted-list helpers directly - they
        // only operate on List<TKeyframe>, no LevelState/native collections needed to test them.
        // The 4 abstract members are never exercised by these tests (only Insert/RemoveState -
        // which DO touch LevelState - would need them), so minimal/unused stand-ins suffice.
        private class TestOp : KeyframeOperation<RectObject, PosKey, Float2KeyState>
        {
            public static int TestFindIndexByFrame(List<PosKey> list, int frame) => FindIndexByFrame(list, frame);
            public static int TestFindInsertIndex(List<PosKey> list, int frame) => FindInsertIndex(list, frame);
            public static PosKey TestFindNearest(List<PosKey> list, int frame) => FindNearest(list, frame);

            protected override List<PosKey> GetKeyframes(RectObject obj) => obj.Positions;
            protected override NativeListedHashMap<ObjectId, Float2KeyState> GetGroup(ref LevelState levelState) => default;
            protected override Float2KeyState ToState(PosKey keyframe, int framerate) => new(keyframe, framerate);
            protected override PosKey BuildNewKeyframe(RectObject obj, int frame) => new(new Vector2Value(), frame, EaseType.Linear);
        }

        private static List<PosKey> BuildKeys(params int[] frames)
        {
            var list = new List<PosKey>();
            foreach (var frame in frames)
                list.Add(new PosKey(new Vector2Value(frame, 0f), frame, EaseType.Linear));
            return list;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindIndexByFrame_ReturnsExactMatch()
        {
            var list = BuildKeys(0, 5, 10, 20);
            Assert.AreEqual(2, TestOp.TestFindIndexByFrame(list, 10));
        }
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindIndexByFrame_ReturnsMinusOne_WhenMissing()
        {
            var list = BuildKeys(0, 5, 10, 20);
            Assert.AreEqual(-1, TestOp.TestFindIndexByFrame(list, 7));
        }
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindIndexByFrame_ReturnsMinusOne_WhenEmpty()
        {
            Assert.AreEqual(-1, TestOp.TestFindIndexByFrame(new List<PosKey>(), 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindInsertIndex_ReturnsSortedPosition()
        {
            var list = BuildKeys(0, 5, 10, 20);
            Assert.AreEqual(0, TestOp.TestFindInsertIndex(list, -1));
            Assert.AreEqual(2, TestOp.TestFindInsertIndex(list, 7));
            Assert.AreEqual(4, TestOp.TestFindInsertIndex(list, 25));
        }
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindInsertIndex_ExistingFrame_InsertsBeforeIt()
        {
            var list = BuildKeys(0, 5, 10, 20);
            Assert.AreEqual(1, TestOp.TestFindInsertIndex(list, 5));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindNearest_ReturnsNull_WhenEmpty()
        {
            Assert.IsNull(TestOp.TestFindNearest(new List<PosKey>(), 5));
        }
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindNearest_PicksCloserNeighbor()
        {
            var list = BuildKeys(0, 10);
            Assert.AreEqual(0, TestOp.TestFindNearest(list, 3).Frame);
            Assert.AreEqual(10, TestOp.TestFindNearest(list, 8).Frame);
        }
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindNearest_TiesBreakTowardsEarlierFrame()
        {
            var list = BuildKeys(0, 10);
            Assert.AreEqual(0, TestOp.TestFindNearest(list, 5).Frame);
        }
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindNearest_ClampsToEnds_WhenTargetOutsideRange()
        {
            var list = BuildKeys(5, 10, 15);
            Assert.AreEqual(5, TestOp.TestFindNearest(list, -100).Frame);
            Assert.AreEqual(15, TestOp.TestFindNearest(list, 100).Frame);
        }
    }
}
