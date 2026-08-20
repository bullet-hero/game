using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// FrameHierarchyOrder - the frame hierarchy's row order. The property that matters is not which
    /// row wins a comparison but that the ANSWER DOES NOT DEPEND ON THE INPUT ORDER: the ids arrive
    /// in whatever order the interval tree's membership query emitted, and that order flips whole
    /// blocks of rows as the playhead crosses a tree node's center. So the sweeps below sort the same
    /// set several times from different starting permutations and demand one result.
    /// </summary>
    [TestFixture]
    public class FrameHierarchyOrderTests
    {
        private NativeHashMap<ObjectId, float> _layers;

        [SetUp]
        public void SetUp() => _layers = new NativeHashMap<ObjectId, float>(16, Allocator.Temp);

        [TearDown]
        public void TearDown()
        {
            if (_layers.IsCreated) _layers.Dispose();
        }

        private void SetLayer(int objectId, float layer) => _layers[new ObjectId(objectId)] = layer;

        private List<int> Sorted(params int[] ids)
        {
            var list = new List<int>(ids);
            list.Sort((left, right) => FrameHierarchyOrder.Compare(_layers, left, right));
            return list;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Compare_OrdersByLayerAscending()
        {
            SetLayer(1, 5f);
            SetLayer(2, 0f);
            SetLayer(3, 2f);

            CollectionAssert.AreEqual(new[] { 2, 3, 1 }, Sorted(1, 2, 3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Compare_BreaksALayerTieByObjectId()
        {
            SetLayer(7, 3f);
            SetLayer(4, 3f);
            SetLayer(9, 3f);

            CollectionAssert.AreEqual(new[] { 4, 7, 9 }, Sorted(9, 4, 7));
        }

        // The regression this file exists for: every object of one prefab placement shares that
        // placement's span AND its layer, so they are exactly the set the tree used to hand back
        // reversed from one frame to the next.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Compare_IsIndependentOfTheOrderTheIdsArriveIn()
        {
            var ids = new[] { 11, 12, 13, 14, 15, 16 };
            foreach (var id in ids) SetLayer(id, 4f); // one placement's worth: one layer, one span

            var expected = Sorted(ids);

            var permutation = new List<int>(ids);
            for (var shift = 0; shift < ids.Length; shift++)
            {
                permutation.Add(permutation[0]);
                permutation.RemoveAt(0);
                CollectionAssert.AreEqual(expected, Sorted(permutation.ToArray()));
            }

            var reversed = new List<int>(ids);
            reversed.Reverse();
            CollectionAssert.AreEqual(expected, Sorted(reversed.ToArray()));
        }

        // Rows with no model behind them still have to land somewhere deterministic - the camera row
        // is the one every frame carries.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Compare_TreatsAnUnknownIdAsLayerZero()
        {
            SetLayer(1, -2f);
            SetLayer(2, 3f);

            CollectionAssert.AreEqual(new[] { 1, 8, 2 }, Sorted(2, 8, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compare_SurvivesAMapThatWasNeverCreated()
        {
            var missing = new NativeHashMap<ObjectId, float>();

            Assert.AreEqual(0, FrameHierarchyOrder.Compare(missing, 5, 5));
            Assert.Less(FrameHierarchyOrder.Compare(missing, 4, 5), 0);
        }

        // A comparison that is not a total order makes List.Sort throw on some inputs and silently
        // reorder on others, which is the failure this whole file is meant to rule out.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Compare_IsAntisymmetricAndTransitive()
        {
            SetLayer(1, 0f);
            SetLayer(2, 0f);
            SetLayer(3, 1f);
            SetLayer(4, -1f);

            var ids = new[] { 1, 2, 3, 4, 5 }; // 5 is deliberately absent from the map
            foreach (var left in ids)
            foreach (var right in ids)
            {
                var forward = FrameHierarchyOrder.Compare(_layers, left, right);
                var backward = FrameHierarchyOrder.Compare(_layers, right, left);
                Assert.AreEqual(Math.Sign(forward), -Math.Sign(backward),
                    $"comparing {left} and {right} is not antisymmetric");

                if (left == right) Assert.AreEqual(0, forward);
            }

            foreach (var a in ids)
            foreach (var b in ids)
            foreach (var c in ids)
            {
                if (FrameHierarchyOrder.Compare(_layers, a, b) >= 0) continue;
                if (FrameHierarchyOrder.Compare(_layers, b, c) >= 0) continue;
                Assert.Less(FrameHierarchyOrder.Compare(_layers, a, c), 0,
                    $"{a} < {b} < {c} did not imply {a} < {c}");
            }
        }
    }
}
