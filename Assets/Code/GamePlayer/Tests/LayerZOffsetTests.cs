using BH.GamePlayer.Jobs;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // Two properties, both of which the offset is worthless without: it must not move between
    // frames (an ordinal derived from anything reassigned per frame is the flicker this exists to
    // prevent), and it must stay inside one layer (LayerCoefficient = -1 puts layers 1.0 apart).

    public class LayerZOffsetTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetOpaqueZOffset_SameObjectId_IsStable()
        {
            var objectId = new ObjectId(1234);

            Assert.AreEqual(BuildInstancesParentingJob.GetOpaqueZOffset(objectId),
                BuildInstancesParentingJob.GetOpaqueZOffset(objectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetOpaqueZOffset_DifferentObjectIds_Differ()
        {
            Assert.AreNotEqual(BuildInstancesParentingJob.GetOpaqueZOffset(new ObjectId(1)),
                BuildInstancesParentingJob.GetOpaqueZOffset(new ObjectId(2)));
        }

        // Two ids a whole period apart share an offset by construction. That is the documented
        // trade - they lose early-Z against each other and nothing else - so it is pinned as
        // intended behaviour rather than left to be rediscovered as a bug.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetOpaqueZOffset_IdsOnePeriodApart_Collide()
        {
            Assert.AreEqual(BuildInstancesParentingJob.GetOpaqueZOffset(new ObjectId(7)),
                BuildInstancesParentingJob.GetOpaqueZOffset(new ObjectId(7 + ValueRules.LayerZOffsetCount)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetOpaqueZOffset_NeverReachesOneLayer()
        {
            Assert.Less(ValueRules.LayerZOffsetStep * ValueRules.LayerZOffsetCount, 1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetOpaqueZOffset_EveryOrdinal_StaysInsideItsLayer()
        {
            for (var ordinal = 0; ordinal < ValueRules.LayerZOffsetCount; ordinal++)
            {
                var offset = BuildInstancesParentingJob.GetOpaqueZOffset(new ObjectId(ordinal));
                Assert.GreaterOrEqual(offset, 0f);
                Assert.Less(offset, 1f);
            }
        }
    }
}
