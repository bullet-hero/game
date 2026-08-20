using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using NUnit.Framework;
using Unity.Collections;

namespace BH.GamePlayer.Tests
{
    // The pool an object joins is decided ONLY by BuildIdsJob, and getting it wrong is silent:
    // collision walks the shape index space through ShapeIndexSpace.IsLive, so an object handed an
    // index outside its own pool's live range simply stops being hittable - with nothing on screen
    // to explain it, since a collider-only object (ShapeId Null + a real ColliderId) draws nothing
    // anyway. These tests pin the mapping both ways for a frame holding BOTH kinds at once.

    public class ShapeIndexAssignmentTests
    {
        private const int Frame = 10;
        private const int OpaqueCapacity = 4;
        private const int TransparentCapacity = 4;

        private sealed class Fixture
        {
            public IdsFrameGroup FrameIds;
            public ShapeInstancesGroup ShapeInstances;
            public NativeHashMap<ObjectId, ObjectType> ObjectTypes;
            public NativeHashSet<ObjectId> InframeIds;
            public vertoker.UnityIntervalTree.Native.NativeQuickIntervalTree<int, ObjectId> Frame2Id;
            public vertoker.UnityIntervalTree.Native.NativeQuickIntervalTree<int, AudioId> Audio2Id;

            public void Dispose()
            {
                FrameIds.Dispose();
                ShapeInstances.Dispose();
                ObjectTypes.Dispose();
                InframeIds.Dispose();
                Frame2Id.Dispose();
                Audio2Id.Dispose();
            }
        }

        // opaque = "every alpha it can resolve to is 1" (ShapeShaderResolver); stated directly here,
        // since this job only ever reads the resolved verdict.
        private static Fixture MakeFixture(params bool[] opaqueFlags)
        {
            var capacities = new FrameCapacities(FrameIndex.Reserved + opaqueFlags.Length,
                OpaqueCapacity, TransparentCapacity, 1, 1, 1);

            var fixture = new Fixture
            {
                FrameIds = new IdsFrameGroup(capacities),
                ShapeInstances = new ShapeInstancesGroup(16, 4, 4, 8),
                ObjectTypes = new NativeHashMap<ObjectId, ObjectType>(16, Allocator.Persistent),
                InframeIds = new NativeHashSet<ObjectId>(4, Allocator.Persistent),
                Frame2Id = new vertoker.UnityIntervalTree.Native
                    .NativeQuickIntervalTree<int, ObjectId>(16, Allocator.Persistent),
                Audio2Id = new vertoker.UnityIntervalTree.Native
                    .NativeQuickIntervalTree<int, AudioId>(4, Allocator.Persistent),
            };

            for (var i = 0; i < opaqueFlags.Length; i++)
            {
                var objectId = new ObjectId(i + 1);
                fixture.ObjectTypes.Add(objectId, ObjectType.ShapeObject);
                fixture.ShapeInstances.Shapes.Add(objectId, ShapeId.Circle.Fill);
                fixture.ShapeInstances.Colliders.Add(objectId, ShapeId.Circle.Fill);
                fixture.ShapeInstances.Textures.Add(objectId, TextureResourceId.Null);
                fixture.ShapeInstances.Shaders.Add(objectId, opaqueFlags[i]);
                fixture.Frame2Id.Add(0, 100, objectId);
            }
            fixture.Frame2Id.Build();
            fixture.Audio2Id.Build();

            return fixture;
        }

        private static void Run(Fixture fixture)
        {
            var job = new BuildIdsJob
            {
                Data = new FrameData(Frame / 60f, Frame, false, 1f, default),
                Frame2Id = fixture.Frame2Id,
                Audio2Id = fixture.Audio2Id,
                InframeIds = fixture.InframeIds,
                ObjectTypes = fixture.ObjectTypes,
                ShapeInstances = fixture.ShapeInstances,
                FrameIds = fixture.FrameIds,
            };
            job.Execute();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MixedPools_EveryObjectGetsALiveShapeIndex()
        {
            var fixture = MakeFixture(true, false, true, false);
            try
            {
                Run(fixture);

                var space = fixture.FrameIds.ShapeSpace;
                var instanceCount = fixture.FrameIds.InstanceCount;

                Assert.AreEqual(FrameIndex.Reserved + 4, instanceCount, "every object should be in the frame");

                for (var index = FrameIndex.Reserved; index < instanceCount; index++)
                {
                    var shapeIndex = fixture.FrameIds.Index2ShapeIndex[index];
                    Assert.AreNotEqual(FrameIndex.Invalid, shapeIndex,
                        $"frame index {index} was dropped from the shape index space");
                    Assert.IsTrue(space.IsLive(shapeIndex),
                        $"frame index {index} got shape index {shapeIndex}, which the partition reports as dead");
                    Assert.AreEqual(index, fixture.FrameIds.ShapeIndex2Index[shapeIndex],
                        "the reverse map must point back at the same frame index");
                }
            }
            finally
            {
                fixture.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AllOpaque_EveryObjectGetsALiveShapeIndex()
        {
            // The collider-only objects an Afterbeat import produces carry no colour keyframes at
            // all, and an empty colour track resolves to opaque - so a frame can legitimately hold
            // nothing but opaque shapes.
            var fixture = MakeFixture(true, true, true);
            try
            {
                Run(fixture);

                var space = fixture.FrameIds.ShapeSpace;
                Assert.AreEqual(3, fixture.FrameIds.ShapeOpaqueCount);
                Assert.AreEqual(0, fixture.FrameIds.ShapeTransparentCount);

                for (var index = FrameIndex.Reserved; index < fixture.FrameIds.InstanceCount; index++)
                {
                    var shapeIndex = fixture.FrameIds.Index2ShapeIndex[index];
                    Assert.AreNotEqual(FrameIndex.Invalid, shapeIndex);
                    Assert.IsTrue(space.IsLive(shapeIndex));
                    Assert.AreEqual(index, fixture.FrameIds.ShapeIndex2Index[shapeIndex]);
                }
            }
            finally
            {
                fixture.Dispose();
            }
        }
    }
}
