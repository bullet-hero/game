using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.KeyStates;
using BH.GameEditor.Base;
using BH.SDK.Models;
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
        // Exposes KeyframeOperation<,,>'s protected sorted-list helpers (List only, no LevelState); the
        // abstract members are unused stand-ins.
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

        private class TestValueOp : KeyframeValueOperation<RectObject, PosKey, Float2KeyState>
        {
            protected override List<PosKey> GetKeyframes(RectObject obj) => obj.Positions;
            protected override NativeListedHashMap<ObjectId, Float2KeyState> GetGroup(ref LevelState levelState) => default;
            protected override Float2KeyState ToState(PosKey keyframe, int framerate) => new(keyframe, framerate);
        }

        // A Prefab as TargetScope: no LevelState write is attempted, so the guards run on the model alone.
        private static Level BuildLevel(out Prefab scope, out RectObject obj, params int[] frames)
        {
            var level = new Level();
            level.Settings.Fps = 60;
            scope = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            level.Resources.Prefabs.Add(scope.PrefabId, scope);

            obj = new RectObject { ObjectId = scope.GetNextObjectId(), Span = new FrameSpan(1, 100) };
            obj.Positions.AddRange(BuildKeys(frames));
            scope.Objects.Add(obj.ObjectId, obj);
            return level;
        }

        private static int[] FramesOf(RectObject obj) => obj.Positions.ConvertAll(key => key.Frame).ToArray();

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

        // Frames are unique per track (RuleCollectionUnique): a second add on a taken frame refuses rather
        // than inserting a duplicate the binary search can no longer tell apart.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_TwiceOnOneFrame_KeepsOneKey_AndTheSecondIsRefused()
        {
            var level = BuildLevel(out var scope, out var obj);
            var state = default(LevelState);

            var first = new TestOp { TargetScope = scope, TargetCounter = scope };
            first.InitAdd(obj.ObjectId, 10);
            first.Redo(level, null, ref state);

            var second = new TestOp { TargetScope = scope, TargetCounter = scope };
            second.InitAdd(obj.ObjectId, 10);
            second.Redo(level, null, ref state);

            Assert.IsFalse(first.WasRefused);
            Assert.IsTrue(second.WasRefused);
            Assert.AreEqual(new[] { 10 }, FramesOf(obj));

            second.Undo(level, null, ref state);
            Assert.AreEqual(new[] { 10 }, FramesOf(obj), "undoing the refusal must not take the first key");
            first.Undo(level, null, ref state);
            Assert.IsEmpty(obj.Positions);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_AMissingFrame_IsRefused_AndThrowsNothing()
        {
            var level = BuildLevel(out var scope, out var obj, 5, 20);
            var state = default(LevelState);

            var operation = new TestOp { TargetScope = scope, TargetCounter = scope };
            operation.InitRemove(obj.ObjectId, 10);

            Assert.DoesNotThrow(() => operation.Redo(level, null, ref state));
            Assert.IsTrue(operation.WasRefused);
            Assert.AreEqual(new[] { 5, 20 }, FramesOf(obj));

            operation.Undo(level, null, ref state);
            Assert.AreEqual(new[] { 5, 20 }, FramesOf(obj));

            operation.Reset();
            Assert.IsFalse(operation.WasRefused);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ValueEdit_AtAMissingFrame_IsRefused_AndThrowsNothing()
        {
            var level = BuildLevel(out var scope, out var obj, 5, 20);
            var original = obj.Positions.ToArray();
            var state = default(LevelState);

            var operation = new TestValueOp { TargetScope = scope, TargetCounter = scope };
            operation.Init(obj.ObjectId, 10, new PosKey(new Vector2Value(1f, 1f), 10, EaseType.Linear));

            Assert.DoesNotThrow(() => operation.Redo(level, null, ref state));
            Assert.IsTrue(operation.WasRefused);
            Assert.AreEqual(original, obj.Positions.ToArray(), "no key may be overwritten");

            operation.Undo(level, null, ref state);
            Assert.AreEqual(original, obj.Positions.ToArray());

            operation.Reset();
            Assert.IsFalse(operation.WasRefused);
        }
    }
}
