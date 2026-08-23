using BH.GamePlayer.Jobs;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // Three properties, and the offset is worthless without any of them: it must not move between
    // frames (an ordinal derived from anything reassigned per frame is the flicker this exists to
    // prevent), it must stay inside one layer (LayerCoefficient = -1 puts layers 1.0 apart), and it
    // must leave inframe objects alone (they place themselves by MinLayerDelta, fifty times finer
    // than this offset's spread).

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

        // An inframe object is an editor overlay or the avatar, and those are stacked by hand at
        // MinLayerDelta (0.01) - fifty times finer than this offset's own spread, so applying it
        // would throw a gizmo across dozens of its own bands. They also never need it: nothing
        // stacks two of them at one depth by accident.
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

        // The regression this exists for: weathergirl's two Circles under PUmdle, both resolving to
        // global layer -31 and both Auto -> Transparent (alpha 0.83 and 0.89). The offset used to be
        // gated on the opaque verdict, so neither got one, their depths stayed identical and the
        // transparent depth sort broke the tie differently from frame to frame.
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