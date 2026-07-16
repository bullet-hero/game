using BH.Core.Models.KeyStates;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enum;
using NUnit.Framework;
using Unity.Collections;

namespace BH.GamePlayer.Tests
{
    public class LevelPlayerMathTests
    {
        private static FloatKeyState At(int frame) => new(0f, frame, 0f, EaseType.Linear);

        // ==================== single element ====================

        [Test]
        public void FindMatchIndexes_SingleElement_ReturnsZeroForBoth()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(15) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 100, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);
        }

        // ==================== exact match ====================

        [Test]
        public void FindMatchIndexes_ExactMatchOnFirst_ReturnsSameIndexForBoth()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(10), At(20), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 10, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);
        }

        [Test]
        public void FindMatchIndexes_ExactMatchOnLast_ReturnsSameIndexForBoth()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(10), At(20), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 30, out var lowest, out var highest);

            Assert.AreEqual(2, lowest);
            Assert.AreEqual(2, highest);
        }

        [Test]
        public void FindMatchIndexes_ExactMatchInMiddle_ReturnsSameIndexForBoth()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(10), At(20), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 20, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(1, highest);
        }

        // ==================== no lower bound (frame before every keyframe) ====================

        [Test]
        public void FindMatchIndexes_FrameBeforeAllKeyframes_TwoElements_ClampsToClosestUpper()
        {
            // Regression: frame=10 with keyframes at 15 (index 0) and 30 (index 1) used to return
            // (1, 1) instead of (0, 0) - the "absolute match" fallback branch fired on index 1
            // (30 > 10, but highestIndex was already set from index 0), overwriting both indexes.
            using var array = new NativeArray<FloatKeyState>(new[] { At(15), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 10, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);
        }

        [Test]
        public void FindMatchIndexes_FrameBeforeAllKeyframes_ManyElements_ClampsToFirst()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(15), At(30), At(45), At(60) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 1, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);
        }

        // ==================== no upper bound (frame after every keyframe) ====================

        [Test]
        public void FindMatchIndexes_FrameAfterAllKeyframes_ClampsToLast()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(15), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 100, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(1, highest);
        }

        // ==================== between two keyframes ====================

        [Test]
        public void FindMatchIndexes_FrameBetweenTwoKeyframes_ReturnsSurroundingIndexes()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(15), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 20, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(1, highest);
        }

        [Test]
        public void FindMatchIndexes_FrameBetweenMiddleKeyframes_ReturnsClosestSurroundingIndexes()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(0), At(10), At(20), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindMatchIndexes(ref slice, 15, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(2, highest);
        }
    }
}
