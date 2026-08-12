using BH.GamePlayer.Models;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    /// <summary>
    /// Covers the reallocation bookkeeping of LevelFrameState - that a grown buffer really is bigger,
    /// that untouched families are left alone (reallocating them would needlessly destroy/recreate
    /// thousands of VFX and text GameObjects), and that FrameIds always follows any change at all,
    /// since its index maps span every family at once.
    /// </summary>
    public class LevelFrameStateCapacityTests
    {
        private static LevelFrameState Create(int instances = 16, int shapes = 8,
            int effects = 4, int texts = 2, int tracks = 2) =>
            new(new FrameCapacities(instances, shapes, shapes, effects, texts, tracks));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_SizesEveryGroupFromCapacities()
        {
            var state = Create();
            try
            {
                Assert.AreEqual(16, state.FrameIds.InstancesCapacity);
                // Both pools share one dense index space, so the shape buffers are sized by their
                // SUM - Create passes `shapes` as opaque AND transparent.
                Assert.AreEqual(16, state.FrameIds.ShapesCapacity);
                Assert.AreEqual(4, state.FrameIds.EffectsCapacity);
                Assert.AreEqual(2, state.FrameIds.TextsCapacity);
                Assert.AreEqual(2, state.FrameIds.TracksCapacity);

                Assert.AreEqual(16, state.FrameInstances.LocalTransforms.Length);
                Assert.AreEqual(16, state.FrameShapeInstances.ShapeMatrices.Length);
                Assert.AreEqual(4, state.FrameEffectInstances.EffectData.Length);
                Assert.AreEqual(2, state.FrameTextInstances.TextObjectIds.Length);
                Assert.AreEqual(2, state.FrameAudio.Volumes.Length);
            }
            finally
            {
                state.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnsureCapacity_SmallerRequest_ChangesNothing()
        {
            var state = Create();
            try
            {
                var change = state.EnsureCapacity(new FrameCapacities(8, 4, 4, 2, 1, 1));

                Assert.IsFalse(change.Any);
                Assert.AreEqual(16, state.Capacities.Instances);
            }
            finally
            {
                state.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnsureCapacity_GrowsOnlyTheRequestedFamily()
        {
            var state = Create();
            try
            {
                var change = state.EnsureCapacity(new FrameCapacities(16, 8, 8, 64, 2, 2));

                Assert.IsTrue(change.Effects);
                Assert.IsFalse(change.Instances);
                Assert.IsFalse(change.Shapes);
                Assert.IsFalse(change.Texts);
                Assert.IsFalse(change.Tracks);

                Assert.AreEqual(64, state.Capacities.Effects);
                Assert.AreEqual(64, state.FrameEffectInstances.EffectData.Length);
                Assert.AreEqual(16, state.FrameInstances.LocalTransforms.Length);
            }
            finally
            {
                state.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnsureCapacity_AlwaysReallocatesFrameIds_ItSpansEveryFamily()
        {
            var state = Create();
            try
            {
                state.EnsureCapacity(new FrameCapacities(16, 8, 8, 64, 2, 2));

                // the dense effect map lives in the effect index space, so it must have followed
                Assert.AreEqual(64, state.FrameIds.EffectsCapacity);
                Assert.AreEqual(16, state.FrameIds.InstancesCapacity);
            }
            finally
            {
                state.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnsureCapacity_NeverLowersAnyFamily()
        {
            var state = Create();
            try
            {
                state.EnsureCapacity(new FrameCapacities(32, 1, 1, 1, 1, 1));

                Assert.AreEqual(32, state.Capacities.Instances);
                Assert.AreEqual(8, state.Capacities.ShapesOpaque);
                Assert.AreEqual(4, state.Capacities.Effects);
            }
            finally
            {
                state.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_LowersCapacity()
        {
            var state = Create();
            try
            {
                var change = state.Resize(new FrameCapacities(4, 4, 4, 4, 2, 2));

                Assert.IsTrue(change.Instances);
                Assert.IsTrue(change.Shapes);
                Assert.IsFalse(change.Effects);

                Assert.AreEqual(4, state.Capacities.Instances);
                Assert.AreEqual(4, state.FrameInstances.LocalTransforms.Length);
            }
            finally
            {
                state.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_ClampsToMinimum()
        {
            var state = Create();
            try
            {
                state.Resize(default);

                Assert.AreEqual(FrameCapacities.Min, state.Capacities);
                Assert.AreEqual(FrameCapacities.Min.Instances, state.FrameIds.InstancesCapacity);
            }
            finally
            {
                state.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HasOverflow_ComparesRequiredAgainstCapacity()
        {
            var state = Create();
            try
            {
                Assert.IsFalse(state.FrameIds.HasOverflow);

                state.FrameIds.RequiredInstanceCount = state.FrameIds.InstancesCapacity + 1;
                Assert.IsTrue(state.FrameIds.HasOverflow);

                state.FrameIds.RequiredInstanceCount = 0;
                state.FrameIds.RequiredEffectInstanceCount = state.FrameIds.EffectsCapacity + 1;
                Assert.IsTrue(state.FrameIds.HasOverflow);
            }
            finally
            {
                state.Dispose();
            }
        }

        #region Teardown order

        // Play-mode exit destroys LifetimeScopes in an order Unity does not define, so
        // EditorService.Dispose -> PlayerService.DisposeLevel -> LevelPlayer.ResetCapacity can reach
        // Resize after RootScope already disposed LevelPlayer. These pin the resulting contract:
        // once disposed, every mutating entry point is inert instead of double-disposing the groups.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Dispose_IsIdempotent()
        {
            var state = Create();

            Assert.IsTrue(state.Initialized);
            state.Dispose();
            Assert.IsFalse(state.Initialized);

            Assert.DoesNotThrow(() => state.Dispose());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_AfterDispose_IsANoOp()
        {
            // The exact reported crash: only a capacity that actually differs gets as far as
            // disposing a group, which is why this only ever threw after a level had grown them.
            var state = Create();
            state.Dispose();

            FrameCapacityChange change = default;
            Assert.DoesNotThrow(() => change = state.Resize(new FrameCapacities(999, 999, 999, 999, 999, 999)));
            Assert.IsFalse(change.Any);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnsureCapacity_AfterDispose_IsANoOp()
        {
            var state = Create();
            state.Dispose();

            FrameCapacityChange change = default;
            Assert.DoesNotThrow(() => change = state.EnsureCapacity(new FrameCapacities(999, 999, 999, 999, 999, 999)));
            Assert.IsFalse(change.Any);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_WhileAlive_StillReallocates()
        {
            // The guard must not swallow the ordinary path it sits in front of.
            var state = Create();
            try
            {
                var change = state.Resize(new FrameCapacities(64, 8, 8, 4, 2, 2));

                Assert.IsTrue(change.Any);
                Assert.IsTrue(state.Initialized);
                Assert.AreEqual(64, state.FrameIds.InstancesCapacity);
            }
            finally
            {
                state.Dispose();
            }
        }

        #endregion
    }
}
