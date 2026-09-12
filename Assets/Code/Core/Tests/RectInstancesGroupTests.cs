using BH.Core.Models.Groups;
using BH.SDK;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Models.Keyframes;
using BH.Shared;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using NUnit.Framework;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    // THE FOURTEEN MAPS ONE OBJECT OCCUPIES, and the reason they are asserted together: every one
    // of them is keyed by ObjectId, and BuildInstancesJob indexes ALL of them for the same id in
    // the same Execute. A map that missed an Add throws NativeHashMap's missing-key exception from
    // inside a parallel job, where nothing can be caught, logged or attributed to an object.
    //
    // The other half is the convention this group is the main producer of: an EMPTY keyframe list
    // is valid, sanctioned data meaning "use BH.Shared.defaults for this field" - not missing data.
    // Most objects in a real level carry two or three of the seven tracks and nothing else.

    public class RectInstancesGroupTests
    {
        private const int Framerate = 60;
        private const int InstancesCapacity = 32;
        private const int KeysCapacity = 4;
        private const float Tolerance = 1e-5f;

        private static RectObject Object(int id, int layer = 0, bool active = true)
        {
            return new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = ObjectId.Null,
                Span = new FrameSpan(FrameRules.MinFrame + 30, 60),
                Layer = layer,
                Active = active,
            };
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddDefault_WritesTheObjectIntoEveryMapItOccupies()
        {
            var obj = Object(1, layer: 5, active: false);
            obj.Positions.Add(new PosKey(new Vector2Value(1f, 2f), FrameRules.MinFrame));
            obj.Positions.Add(new PosKey(new Vector2Value(3f, 4f), FrameRules.MinFrame + 30));
            obj.Rotations.Add(new AngleKey(new FloatValue(0.5f), FrameRules.MinFrame));

            var group = new RectInstancesGroup(InstancesCapacity, KeysCapacity);
            try
            {
                group.AddDefault(obj, ObjectType.RectObject, Framerate);
                var id = obj.ObjectId;

                Assert.AreEqual(ObjectType.RectObject, group.ObjectTypes[id]);
                Assert.IsFalse(group.Actives[id]);
                Assert.AreEqual(5f, group.Layers[id], Tolerance);

                // The span cache FrameMath reads instead of the model - see SetFrameRange's header.
                var instance = group.Instances[id];
                Assert.AreEqual(FrameRules.MinFrame + 30, instance.startFrame);
                Assert.AreEqual(FrameRules.MinFrame + 90, instance.endFrame);
                Assert.AreEqual(0.5f, instance.startTime, Tolerance);

                Assert.AreEqual(2, group.Positions.GetSlice(id).Length);
                Assert.AreEqual(1, group.Rotations.GetSlice(id).Length);
            }
            finally
            {
                group.Dispose();
            }
        }

        /// <summary> An unauthored track is an empty slice, and every reader falls back to defaults. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddDefault_LeavesUnauthoredTracksEmptyRatherThanFillingThem()
        {
            var obj = Object(1);

            var group = new RectInstancesGroup(InstancesCapacity, KeysCapacity);
            try
            {
                group.AddDefault(obj, ObjectType.RectObject, Framerate);
                var id = obj.ObjectId;

                Assert.AreEqual(0, group.Positions.GetSlice(id).Length);
                Assert.AreEqual(0, group.Rotations.GetSlice(id).Length);
                Assert.AreEqual(0, group.Scales.GetSlice(id).Length);
                Assert.AreEqual(0, group.Sizes.GetSlice(id).Length);
                Assert.AreEqual(0, group.AnchorsMin.GetSlice(id).Length);
                Assert.AreEqual(0, group.AnchorsMax.GetSlice(id).Length);
                Assert.AreEqual(0, group.Pivots.GetSlice(id).Length);

                // It is still a fully registered object - the keyless tracks are the only thing missing.
                Assert.IsTrue(group.Instances.ContainsKey(id));
            }
            finally
            {
                group.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_LeavesNoTraceOfTheObjectInAnyMap()
        {
            var obj = Object(1);
            obj.Positions.Add(new PosKey(new Vector2Value(1f, 2f), FrameRules.MinFrame));

            var group = new RectInstancesGroup(InstancesCapacity, KeysCapacity);
            try
            {
                group.AddDefault(obj, ObjectType.RectObject, Framerate);
                group.Remove(obj.ObjectId);
                var id = obj.ObjectId;

                Assert.IsFalse(group.Instances.ContainsKey(id));
                Assert.IsFalse(group.ObjectTypes.ContainsKey(id));
                Assert.IsFalse(group.Actives.ContainsKey(id));
                Assert.IsFalse(group.Layers.ContainsKey(id));

                Assert.IsFalse(group.Positions.ContainsKey(id));
                Assert.IsFalse(group.Rotations.ContainsKey(id));
                Assert.IsFalse(group.Scales.ContainsKey(id));
                Assert.IsFalse(group.Sizes.ContainsKey(id));
                Assert.IsFalse(group.AnchorsMin.ContainsKey(id));
                Assert.IsFalse(group.AnchorsMax.ContainsKey(id));
                Assert.IsFalse(group.Pivots.ContainsKey(id));
            }
            finally
            {
                group.Dispose();
            }
        }

        // The cache is what makes an object's keyframes local to its own start, so a span edit that
        // does not reach it leaves the simulation evaluating against the OLD range - and dragging
        // the object earlier than its stale start computes a negative local frame, which
        // FrameUtils.ToLocalFrame asserts on rather than silently absorbs.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetFrameRange_RepointsTheCachedSpanAndItsTimes()
        {
            var obj = Object(1);

            var group = new RectInstancesGroup(InstancesCapacity, KeysCapacity);
            try
            {
                group.AddDefault(obj, ObjectType.RectObject, Framerate);
                group.SetFrameRange(obj.ObjectId, new FrameSpan(FrameRules.MinFrame + 120, 60), Framerate);

                var instance = group.Instances[obj.ObjectId];
                Assert.AreEqual(FrameRules.MinFrame + 120, instance.startFrame);
                Assert.AreEqual(FrameRules.MinFrame + 180, instance.endFrame);
                Assert.AreEqual(2f, instance.startTime, Tolerance);
                Assert.AreEqual(3f, instance.endTime, Tolerance);
            }
            finally
            {
                group.Dispose();
            }
        }

        // An inframe object is the editor's own overlay - it carries no timeline at all, so every
        // track gets exactly one key taken straight off the transform it was placed with.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddInframe_GivesEveryTrackExactlyOneKeyFromTheTransform()
        {
            var id = new ObjectId(-10);
            var transform = new RectTransform2D(new float2(4f, 5f), 7f, 0.25f,
                new float2(2f, 3f), new float2(1f, 1f),
                defaults.anchor_min, defaults.anchor_max, defaults.pivot);

            var group = new RectInstancesGroup(InstancesCapacity, KeysCapacity);
            try
            {
                group.AddInframe(id, ObjectType.ShapeObject, true, transform);

                Assert.AreEqual(ObjectType.ShapeObject, group.ObjectTypes[id]);
                Assert.IsTrue(group.Actives[id]);
                Assert.AreEqual(7f, group.Layers[id], Tolerance);

                Assert.AreEqual(1, group.Positions.GetSlice(id).Length);
                Assert.AreEqual(1, group.Rotations.GetSlice(id).Length);
                Assert.AreEqual(1, group.Sizes.GetSlice(id).Length);

                var position = group.Positions.GetSlice(id)[0];
                Assert.AreEqual(4f, position.value1.x, Tolerance);
                Assert.AreEqual(5f, position.value1.y, Tolerance);
                Assert.AreEqual(0.25f, group.Rotations.GetSlice(id)[0].value1, Tolerance);
            }
            finally
            {
                group.Dispose();
            }
        }

        // AN INFRAME OBJECT IS OFF THE TIMELINE AND STILL EVALUATED ON IT. It has no span, so it
        // stands in with RectInstance.DefaultInframe - which was the all-zero struct, legal only
        // while the timeline started at zero. FrameMath runs every inframe object through the same
        // FrameUtils.ToLocalFrame an authored one goes through, and that rejects a start frame
        // below FrameRules.MinFrame: the avatar and every editor gizmo threw out of a parallel job
        // on the first frame, which reads on screen as nothing rendering at all rather than as an
        // error about frames.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddInframe_CachesASpanTheFrameMathWillAccept()
        {
            var id = new ObjectId(-10);

            var group = new RectInstancesGroup(InstancesCapacity, KeysCapacity);
            try
            {
                group.AddInframe(id, ObjectType.ShapeObject, true, new RectTransform2D(new float2(1f, 1f)));

                var instance = group.Instances[id];
                Assert.AreEqual(FrameRules.MinFrame, instance.startFrame);
                Assert.IsTrue(FrameRules.IsValidFrame(instance.startFrame));

                // What BuildInstancesJob does with it, at both ends of the level.
                var key = group.Positions.GetSlice(id)[0];
                Assert.AreEqual(FrameRules.MinFrame,
                    FrameUtils.ToLocalFrame(FrameRules.MinFrame, instance.startFrame));
                Assert.AreEqual(FrameRules.MinFrame + 5000,
                    FrameUtils.ToLocalFrame(FrameRules.MinFrame + 5000, instance.startFrame));
                Assert.AreEqual(FrameRules.MinFrame,
                    FrameUtils.ToGlobalFrame(key.frame, instance.startFrame));
            }
            finally
            {
                group.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetInframe_RewritesTheSingleKeyInPlace()
        {
            var id = new ObjectId(-10);
            var first = new RectTransform2D(new float2(1f, 1f));
            var second = new RectTransform2D(new float2(9f, 9f));

            var group = new RectInstancesGroup(InstancesCapacity, KeysCapacity);
            try
            {
                group.AddInframe(id, ObjectType.RectObject, true, first);
                group.SetInframe(id, second);

                Assert.AreEqual(1, group.Positions.GetSlice(id).Length, "SetInframe must not append");
                Assert.AreEqual(9f, group.Positions.GetSlice(id)[0].value1.x, Tolerance);
            }
            finally
            {
                group.Dispose();
            }
        }

        // Two objects sharing every map must not read each other's keyframes - the slices are
        // handed out by id, and a wrong offset here is what makes one object animate on another's
        // track.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddDefault_KeepsEachObjectsTracksSeparate()
        {
            var first = Object(1);
            first.Positions.Add(new PosKey(new Vector2Value(1f, 1f), FrameRules.MinFrame));

            var second = Object(2);
            second.Positions.Add(new PosKey(new Vector2Value(2f, 2f), FrameRules.MinFrame));
            second.Positions.Add(new PosKey(new Vector2Value(3f, 3f), 10));

            var group = new RectInstancesGroup(InstancesCapacity, KeysCapacity);
            try
            {
                group.AddDefault(first, ObjectType.RectObject, Framerate);
                group.AddDefault(second, ObjectType.RectObject, Framerate);

                Assert.AreEqual(1, group.Positions.GetSlice(first.ObjectId).Length);
                Assert.AreEqual(2, group.Positions.GetSlice(second.ObjectId).Length);
                Assert.AreEqual(1f, group.Positions.GetSlice(first.ObjectId)[0].value1.x, Tolerance);
                Assert.AreEqual(2f, group.Positions.GetSlice(second.ObjectId)[0].value1.x, Tolerance);
            }
            finally
            {
                group.Dispose();
            }
        }
    }
}
