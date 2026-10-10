using BH.GamePlayer.Jobs;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // The offset must not move between frames, must stay inside one layer (layers are 1.0 apart) and must
    // leave inframe objects alone.

    public class LayerZOffsetTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLayerZOffset_SameObjectId_IsStable()
        {
            var objectId = new ObjectId(1234);

            Assert.AreEqual(BuildInstancesParentingJob.GetLayerZOffset(objectId),
                BuildInstancesParentingJob.GetLayerZOffset(objectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLayerZOffset_DifferentObjectIds_Differ()
        {
            Assert.AreNotEqual(BuildInstancesParentingJob.GetLayerZOffset(new ObjectId(1)),
                BuildInstancesParentingJob.GetLayerZOffset(new ObjectId(2)));
        }

        // Two ids a whole period apart share an offset by construction. That is the documented
        // trade - they lose the tie-break against each other and nothing else - so it is pinned as
        // intended behaviour rather than left to be rediscovered as a bug.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLayerZOffset_IdsOnePeriodApart_Collide()
        {
            Assert.AreEqual(BuildInstancesParentingJob.GetLayerZOffset(new ObjectId(7)),
                BuildInstancesParentingJob.GetLayerZOffset(new ObjectId(7 + ValueRules.LayerZOffsetCount)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLayerZOffset_NeverReachesOneLayer()
        {
            Assert.Less(ValueRules.LayerZOffsetStep * ValueRules.LayerZOffsetCount, 1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetLayerZOffset_EveryOrdinal_StaysInsideItsLayer()
        {
            for (var ordinal = 0; ordinal < ValueRules.LayerZOffsetCount; ordinal++)
            {
                var offset = BuildInstancesParentingJob.GetLayerZOffset(new ObjectId(ordinal));
                Assert.GreaterOrEqual(offset, 0f);
                Assert.Less(offset, 1f);
            }
        }

        // Inframe objects (overlays, the avatar) stack by hand at MinLayerDelta, fifty times finer than the
        // offset's spread.
        [TestCase(ObjectId.MaxInframeValue)]
        [TestCase(ObjectId.MaxInframeValue - 1)]
        [TestCase(ObjectId.MaxInframeValue - 511)]
        [TestCase(ObjectId.MaxInframeValue - 512)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLayerZOffset_InframeObject_IsZero(int value)
        {
            Assert.AreEqual(0f, BuildInstancesParentingJob.GetLayerZOffset(new ObjectId(value)));
        }

        // weathergirl's two Circles under PUmdle (global layer -31, both Auto -> Transparent) got no offset
        // when it was gated on the opaque verdict.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetLayerZOffset_TwoAuthoredObjectsOnOneLayer_Separate()
        {
            var first = BuildInstancesParentingJob.GetLayerZOffset(new ObjectId(683));
            var second = BuildInstancesParentingJob.GetLayerZOffset(new ObjectId(713));

            Assert.AreNotEqual(first, second);
        }
    }
}