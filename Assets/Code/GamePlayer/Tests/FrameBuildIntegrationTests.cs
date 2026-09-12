using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Primitives;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.GamePlayer.Tests
{
    // THE WHOLE PER-FRAME BUILD, END TO END - the first test in the project that actually plays a
    // level. Every other fixture here drives one job over hand-filled arrays, which pins arithmetic
    // and says nothing about the pipeline: whether the interval tree answers the frame the playhead
    // is on, whether an id reaches an index, whether the parenting pass composes what the instance
    // pass wrote. Those are the failures that read as "the object is not on screen", and no unit
    // test of a single job can see one.
    //
    // It builds a real LevelState out of the real groups and drives the real LevelStateBuilder and
    // LevelFrameStateBuilder. Everything it does NOT do is deliberate: no providers (they own
    // AudioSources, VFX graphs and ECS entities and need PlayMode), no registries, no resources -
    // Build itself needs none of them, which is exactly why this is testable at all.
    //
    // Two conventions of the pipeline are what most of these assert:
    //   - FRAME INDEX 0 IS THE CAMERA, always, whether or not anything else is alive. Content
    //     starts at FrameIndex.Reserved, and anything walking [0, InstanceCount) that forgets it
    //     reads the camera as an object.
    //   - A PARENT COMPOSES ITS CHILD, both ways: the transform is applied down the chain, and
    //     Active is ANDed down it. An inactive parent takes its whole subtree off the screen AND
    //     out of collision, which is the difference between the flag it replaced and this one.

    public class FrameBuildIntegrationTests
    {
        private const int Framerate = 60;
        private const float Tolerance = 1e-3f;

        private sealed class Scope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        // A level small enough to reason about and large enough to overflow on purpose. The
        // capacities are the ones LevelState would take from ResourceSettings, shrunk - the groups
        // grow into what is added, exactly as a real level makes them.
        private sealed class Fixture : IDisposable
        {
            private const int Capacity = 32;
            private const int Keys = 4;

            public LevelState State;
            public LevelFrameState Frame;
            public readonly Scope Scope = new();

            private readonly LevelStateBuilder _builder;
            private readonly LevelFrameStateBuilder _frameBuilder;
            private readonly LevelPlayerSettings _playerSettings;

            public Fixture(FrameCapacities? capacities = null)
            {
                // Null dependencies are safe for everything this fixture drives: AddObject reads
                // nothing off the builder for a RectObject, and constructing the real graph would
                // drag registries and Addressables into an EditMode test for no assertion's sake.
                _builder = new LevelStateBuilder(null, null, null, null);

                _playerSettings = ScriptableObject.CreateInstance<LevelPlayerSettings>();
                _frameBuilder = new LevelFrameStateBuilder(_playerSettings);

                State = default;
                State.Settings = SettingsGroup.CreateDefault();
                State.Settings.Framerate = Framerate;
                State.Settings.Seed = 1u;

                State.Ids = new IdsGroup(Capacity, Capacity, Capacity);
                State.Themes = new ThemesGroup(Keys, Keys);
                State.Camera = new CameraGroup(Keys);
                State.Player = new PlayerGroup(Keys);

                State.Instances = new RectInstancesGroup(Capacity, Keys);
                State.ShapeInstances = new ShapeInstancesGroup(Capacity, Keys, Keys, Keys);
                State.EffectInstances = new EffectInstancesGroup(Capacity);
                State.TextInstances = new TextInstancesGroup(Capacity, Keys);
                State.Curves = new CurvesGroup(Capacity);

                State.Audio = new AudioGroup(Capacity, Keys);
                State.PostProcessing = new PostProcessingGroup(Keys);
                State.CompositeShapes = new CompositeShapeGroup(Keys, Keys);

                Frame = new LevelFrameState(capacities
                                            ?? new FrameCapacities(Capacity, 8, 8, 4, 4, 4));
            }

            public RectObject Add(RectObject obj)
            {
                Scope.Objects[obj.ObjectId] = obj;
                _builder.AddObject(obj, Scope, ref State, Framerate);
                return obj;
            }

            /// <summary> Adds one INFRAME object - what every editor overlay is made of: no span,
            /// so it is in every frame, and parented to a level object that is not. </summary>
            public ObjectId AddInframe(int id, ObjectId parent)
            {
                var objectId = new ObjectId(id);
                _builder.AddInframe(objectId, parent, true, RectTransform2D.Default, ref State);
                return objectId;
            }

            /// <summary> Builds one frame, given as an OFFSET from the timeline's first frame. </summary>
            public void Build(int frame)
            {
                State.Ids.RebuildObjects();
                State.Ids.RebuildAudios();

                var data = new FrameData(frame / (float)Framerate, F(frame), true, 1f, default);
                _frameBuilder.Build(ref Frame, ref State, data);
            }

            /// <summary> The frame index this object landed on, or FrameIndex.Invalid if it is not
            /// alive this frame. </summary>
            public int IndexOf(ObjectId id) =>
                Frame.FrameIds.Id2Index.TryGetValue(id, out var index) ? index : FrameIndex.Invalid;

            public bool IsAlive(ObjectId id) => IndexOf(id) != FrameIndex.Invalid;

            public void Dispose()
            {
                Frame.Dispose();

                State.Ids.Dispose();
                State.Themes.Dispose();
                State.Camera.Dispose();
                State.Player.Dispose();
                State.Instances.Dispose();
                State.ShapeInstances.Dispose();
                State.EffectInstances.Dispose();
                State.TextInstances.Dispose();
                State.Curves.Dispose();
                State.Audio.Dispose();
                State.PostProcessing.Dispose();
                State.CompositeShapes.Dispose();

                if (_playerSettings != null) UnityEngine.Object.DestroyImmediate(_playerSettings);
            }
        }

        private static RectObject Object(int id, FrameSpan span, ObjectId parent = default,
            int layer = 0, bool active = true)
            => new()
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = parent,
                Span = span,
                Layer = layer,
                Active = active,
            };

        // Frames are given as OFFSETS from the timeline's (or the span's) first frame - F puts
        // one on the timeline - so these tests pin what the math DOES rather than where the
        // timeline starts. See BH.SDK.Tests.FrameOriginTests for the origin itself.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static PosKey Pos(float x, float y, int localFrame)
            => new(new Vector2Value(x, y), F(localFrame));

        private static ScaKey Sca(float x, float y, int localFrame)
            => new(new Vector2Value(x, y), F(localFrame));

        // ------------------------------------------------------------------------------------
        // Which objects are alive
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_OnAnEmptyLevel_StillReservesTheCameraSlot()
        {
            using var fixture = new Fixture();

            fixture.Build(0);

            Assert.AreEqual(FrameIndex.Reserved, fixture.Frame.FrameIds.InstanceCount);
            Assert.IsFalse(fixture.Frame.FrameIds.HasIds, "one reserved slot is not content");
            Assert.IsTrue(fixture.Frame.FrameInstances.CameraActive);
        }

        /// <summary> A span is half-open: the object plays on its last frame and not on its end. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_PutsAnObjectOnEveryFrameOfItsSpanAndNoOther()
        {
            using var fixture = new Fixture();
            var obj = fixture.Add(Object(1, new FrameSpan(F(30), 30)));

            fixture.Build(29);
            Assert.IsFalse(fixture.IsAlive(obj.ObjectId), "one frame before the start");

            fixture.Build(30);
            Assert.IsTrue(fixture.IsAlive(obj.ObjectId), "the first frame");

            fixture.Build(59);
            Assert.IsTrue(fixture.IsAlive(obj.ObjectId), "the last frame");

            fixture.Build(60);
            Assert.IsFalse(fixture.IsAlive(obj.ObjectId), "the end boundary is not a frame");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_GivesContentIndexesAboveTheReservedCameraSlot()
        {
            using var fixture = new Fixture();
            var first = fixture.Add(Object(1, new FrameSpan(F(0), 60)));
            var second = fixture.Add(Object(2, new FrameSpan(F(0), 60)));

            fixture.Build(0);

            Assert.AreEqual(FrameIndex.Reserved + 2, fixture.Frame.FrameIds.InstanceCount);
            Assert.GreaterOrEqual(fixture.IndexOf(first.ObjectId), FrameIndex.Reserved);
            Assert.GreaterOrEqual(fixture.IndexOf(second.ObjectId), FrameIndex.Reserved);
            Assert.AreNotEqual(fixture.IndexOf(first.ObjectId), fixture.IndexOf(second.ObjectId));
        }

        // ------------------------------------------------------------------------------------
        // Transforms
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ResolvesAnObjectsOwnKeyframesIntoItsLocalTransform()
        {
            using var fixture = new Fixture();
            var obj = Object(1, new FrameSpan(F(0), 120));
            obj.Positions.Add(Pos(0f, 0f, 0));
            obj.Positions.Add(Pos(10f, 20f, 60));
            fixture.Add(obj);

            fixture.Build(30);

            var index = fixture.IndexOf(obj.ObjectId);
            var transform = fixture.Frame.FrameInstances.LocalTransforms[index];

            Assert.AreEqual(5f, transform.position.x, Tolerance);
            Assert.AreEqual(10f, transform.position.y, Tolerance);
        }

        // An object's keyframes are local to its own span, so the SAME animation authored on an
        // object starting at frame 600 plays the same as one starting at 0. This is the pipeline
        // half of what FrameMathTests pins on the resolver.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ResolvesKeyframesRelativeToTheObjectsOwnStart()
        {
            using var fixture = new Fixture();
            var obj = Object(1, new FrameSpan(F(600), 120));
            obj.Positions.Add(Pos(0f, 0f, 0));
            obj.Positions.Add(Pos(10f, 20f, 60));
            fixture.Add(obj);

            fixture.Build(630);

            var index = fixture.IndexOf(obj.ObjectId);
            var transform = fixture.Frame.FrameInstances.LocalTransforms[index];

            Assert.AreEqual(5f, transform.position.x, Tolerance);
            Assert.AreEqual(10f, transform.position.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_AnObjectWithNoKeyframesAtAll_TakesTheEngineDefaults()
        {
            using var fixture = new Fixture();
            var obj = fixture.Add(Object(1, new FrameSpan(F(0), 60)));

            fixture.Build(10);

            var transform = fixture.Frame.FrameInstances.LocalTransforms[fixture.IndexOf(obj.ObjectId)];

            Assert.AreEqual(BH.Shared.defaults.position, transform.position);
            Assert.AreEqual(BH.Shared.defaults.scale, transform.scale);
            Assert.AreEqual(BH.Shared.defaults.rotation, transform.rotation, Tolerance);

            // Spelled out rather than compared against the constant it comes from, which is what the
            // line above it used to do for every field: that assert passes whatever the constant
            // says, so it pins the plumbing and not the rule. The rule is the one thing here worth
            // pinning - an object with no size keyframes has no extent, and only the types that want
            // one are given it at creation (GameEditor's SizeSeed).
            Assert.AreEqual(float2.zero, transform.size, "an empty size track is no extent at all");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_AnObjectWithOneSizeKeyframe_TakesItRatherThanTheFallback()
        {
            using var fixture = new Fixture();
            var obj = Object(1, new FrameSpan(F(0), 60));
            obj.Sizes.Add(Sca(1f, 1f, 0));
            fixture.Add(obj);

            fixture.Build(10);

            var transform = fixture.Frame.FrameInstances.LocalTransforms[fixture.IndexOf(obj.ObjectId)];

            Assert.AreEqual(new float2(1f, 1f), transform.size);
        }

        /// <summary> A root object's global transform is its local one - nothing is composed onto it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ARootObjectsGlobalTransformIsItsLocalOne()
        {
            using var fixture = new Fixture();
            var obj = Object(1, new FrameSpan(F(0), 60));
            obj.Positions.Add(Pos(3f, 4f, 0));
            fixture.Add(obj);

            fixture.Build(0);

            var index = fixture.IndexOf(obj.ObjectId);
            var local = fixture.Frame.FrameInstances.LocalTransforms[index];
            var global = fixture.Frame.FrameInstances.GlobalTransforms[index];

            Assert.AreEqual(local.position, global.position);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ComposesAChildsPositionOntoItsParents()
        {
            using var fixture = new Fixture();

            var parent = Object(1, new FrameSpan(F(0), 60));
            parent.Positions.Add(Pos(10f, 0f, 0));
            fixture.Add(parent);

            var child = Object(2, new FrameSpan(F(0), 60), parent.ObjectId);
            child.Positions.Add(Pos(0f, 5f, 0));
            fixture.Add(child);

            fixture.Build(0);

            var global = fixture.Frame.FrameInstances.GlobalTransforms[fixture.IndexOf(child.ObjectId)];

            Assert.AreEqual(10f, global.position.x, Tolerance);
            Assert.AreEqual(5f, global.position.y, Tolerance);
        }

        // Two levels deep, because a one-level test passes on a chain walk that never loops.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ComposesThroughAWholeChainOfParents()
        {
            using var fixture = new Fixture();

            var root = Object(1, new FrameSpan(F(0), 60));
            root.Positions.Add(Pos(10f, 0f, 0));
            fixture.Add(root);

            var middle = Object(2, new FrameSpan(F(0), 60), root.ObjectId);
            middle.Positions.Add(Pos(0f, 10f, 0));
            fixture.Add(middle);

            var leaf = Object(3, new FrameSpan(F(0), 60), middle.ObjectId);
            leaf.Positions.Add(Pos(1f, 1f, 0));
            fixture.Add(leaf);

            fixture.Build(0);

            var global = fixture.Frame.FrameInstances.GlobalTransforms[fixture.IndexOf(leaf.ObjectId)];

            Assert.AreEqual(11f, global.position.x, Tolerance);
            Assert.AreEqual(11f, global.position.y, Tolerance);
        }

        // A CHILD IS CLIPPED INTO ITS PARENT, and the clip is resolved on READ rather than
        // written back: the child keeps its authored span - which is what makes shrinking a parent
        // reversible - while the frame it plays on is the intersection. The two halves of
        // LevelState take opposite sides of that split, and swapping them is silent: Frame2Id takes
        // the resolved span, RectInstance.startFrame stays authored, because keyframes are stored
        // local to it and a clipped base would slide the whole animation instead of hiding its tail.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ClipsAChildsSpanIntoItsParentsWithoutMovingItsAnimation()
        {
            using var fixture = new Fixture();

            var parent = fixture.Add(Object(1, new FrameSpan(F(0), 30)));

            var child = Object(2, new FrameSpan(F(0), 120), parent.ObjectId);
            child.Positions.Add(Pos(0f, 0f, 0));
            child.Positions.Add(Pos(60f, 0f, 60));
            fixture.Add(child);

            // A sibling with the same authored span and no parent, to show the clip is the
            // parent's doing rather than the level's.
            var sibling = fixture.Add(Object(3, new FrameSpan(F(0), 120)));

            fixture.Build(20);
            Assert.IsTrue(fixture.IsAlive(child.ObjectId), "inside the parent's span");
            // The animation is still measured from the child's own authored start, so frame 20 of
            // a 60-frame ramp is a third of the way along it.
            var transform = fixture.Frame.FrameInstances.LocalTransforms[fixture.IndexOf(child.ObjectId)];
            Assert.AreEqual(20f, transform.position.x, Tolerance);

            fixture.Build(40);
            Assert.IsFalse(fixture.IsAlive(child.ObjectId), "past the parent's last frame");
            Assert.IsTrue(fixture.IsAlive(sibling.ObjectId), "an unparented object is not clipped");
        }

        // ------------------------------------------------------------------------------------
        // Layer
        // ------------------------------------------------------------------------------------

        // Layer is parent-relative everywhere: the drawn depth is the sum down the chain, scaled by
        // LayerCoefficient. Reading obj.Layer and calling it the answer is the mistake this catches.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_SumsLayerDownTheParentChain()
        {
            using var fixture = new Fixture();

            var parent = fixture.Add(Object(1, new FrameSpan(F(0), 60), layer: 3));
            var child = fixture.Add(Object(2, new FrameSpan(F(0), 60), parent.ObjectId, layer: 4));

            fixture.Build(0);

            var global = fixture.Frame.FrameInstances.GlobalTransforms[fixture.IndexOf(child.ObjectId)];

            Assert.AreEqual(7f * ValueRules.LayerCoefficient, global.layer, Tolerance);
        }

        // ------------------------------------------------------------------------------------
        // Active
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_AnInactiveObject_IsStillInTheFrameButNotActive()
        {
            using var fixture = new Fixture();
            var obj = fixture.Add(Object(1, new FrameSpan(F(0), 60), active: false));

            fixture.Build(0);

            var index = fixture.IndexOf(obj.ObjectId);

            // It keeps its slot - it is still a parent, and collision walks the same space.
            Assert.AreNotEqual(FrameIndex.Invalid, index);
            Assert.IsFalse(fixture.Frame.FrameInstances.LocalActiveMasks[index]);
            Assert.IsFalse(fixture.Frame.FrameInstances.GlobalActiveMasks[index]);
        }

        /// <summary> An inactive parent takes its whole subtree with it - drawn AND collided. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_AnInactiveParent_DeactivatesItsChildren()
        {
            using var fixture = new Fixture();

            var parent = fixture.Add(Object(1, new FrameSpan(F(0), 60), active: false));
            var child = fixture.Add(Object(2, new FrameSpan(F(0), 60), parent.ObjectId));

            fixture.Build(0);

            var index = fixture.IndexOf(child.ObjectId);

            Assert.IsTrue(fixture.Frame.FrameInstances.LocalActiveMasks[index],
                "the child's own flag is untouched");
            Assert.IsFalse(fixture.Frame.FrameInstances.GlobalActiveMasks[index],
                "the composed answer is what the screen and collision read");
        }

        // AN ORPHAN IS NOT A ROOT, and telling the two apart is the whole fix: a child whose parent
        // is absent from this frame carries FrameIndex.Invalid for its parent, exactly as a real
        // root does, so the parenting pass used to compose it against the scope root - which drew it
        // at its own LOCAL transform, i.e. wherever it sits relative to a parent that is not there.
        //
        // IT IS SHOWN WITH AN INFRAME OBJECT BECAUSE CONTENT CANNOT REACH IT: AddObject resolves a
        // child's span against its parent's (FrameSpanFitMath), so an authored child never outlives
        // the object it hangs from. An overlay does - a gizmo handle and a selection border are
        // inframe objects parented to the selected object, and an inframe object has no span at all.
        // That is exactly what the editor showed: one frame of handles at the origin after the
        // object left its span, before the service that owns them noticed and destroyed them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_AnInframeChildOutlivingItsParent_IsNotDrawn()
        {
            using var fixture = new Fixture();

            var parent = fixture.Add(Object(1, new FrameSpan(F(0), 30)));
            var overlay = fixture.AddInframe(2, parent.ObjectId);

            fixture.Build(10);
            var index = fixture.IndexOf(overlay);
            Assert.IsTrue(fixture.Frame.FrameInstances.GlobalActiveMasks[index],
                "while the parent is alive the overlay is drawn as usual");

            fixture.Build(40);
            Assert.IsFalse(fixture.IsAlive(parent.ObjectId), "the parent's span ended");

            index = fixture.IndexOf(overlay);
            Assert.AreNotEqual(FrameIndex.Invalid, index,
                "an inframe object carries no span, so it is in this frame whatever its parent does");
            Assert.IsFalse(fixture.Frame.FrameInstances.GlobalActiveMasks[index],
                "and it is not drawn at the origin instead");
        }

        // A real root is the case the check above must not catch: it has no parent to be orphaned
        // from, and it carries the same Invalid parent index the orphan does.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ARootObject_IsStillDrawn()
        {
            using var fixture = new Fixture();
            var obj = fixture.Add(Object(1, new FrameSpan(F(0), 60)));

            fixture.Build(0);

            Assert.IsTrue(fixture.Frame.FrameInstances.GlobalActiveMasks[fixture.IndexOf(obj.ObjectId)]);
        }

        // ------------------------------------------------------------------------------------
        // Overflow
        // ------------------------------------------------------------------------------------

        // A frame that does not fit must drop objects, report the exact demand and keep playing -
        // this is the path LevelPlayer.Simulate grows the buffers on, and its failure mode without
        // the clamp was writing past the end of a NativeArray from inside a job.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_MoreObjectsThanTheCapacity_ClampsAndReportsTheRealDemand()
        {
            // Two slots: the reserved camera plus exactly one object.
            using var fixture = new Fixture(new FrameCapacities(2, 1, 1, 1, 1, 1));

            for (var id = 1; id <= 5; id++)
                fixture.Add(Object(id, new FrameSpan(F(0), 60)));

            fixture.Build(0);

            Assert.AreEqual(2, fixture.Frame.FrameIds.InstanceCount);
            Assert.AreEqual(FrameIndex.Reserved + 5, fixture.Frame.FrameIds.RequiredInstanceCount);
            Assert.IsTrue(fixture.Frame.FrameIds.HasOverflow);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_WithinTheCapacity_ReportsNoOverflow()
        {
            using var fixture = new Fixture();
            fixture.Add(Object(1, new FrameSpan(F(0), 60)));

            fixture.Build(0);

            Assert.IsFalse(fixture.Frame.FrameIds.HasOverflow);
        }

        // ------------------------------------------------------------------------------------
        // Repeatability
        // ------------------------------------------------------------------------------------

        // The frame buffers are reused, never reallocated, so building frame N after frame M must
        // leave nothing of M behind. A stale index map is how an object inherits another's slot.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_TwiceOnTheSameFrame_ProducesTheSameFrame()
        {
            using var fixture = new Fixture();
            var obj = Object(1, new FrameSpan(F(0), 120));
            obj.Positions.Add(Pos(0f, 0f, 0));
            obj.Positions.Add(Pos(10f, 20f, 60));
            fixture.Add(obj);

            fixture.Build(30);
            var first = fixture.Frame.FrameInstances.GlobalTransforms[fixture.IndexOf(obj.ObjectId)];

            fixture.Build(30);
            var second = fixture.Frame.FrameInstances.GlobalTransforms[fixture.IndexOf(obj.ObjectId)];

            Assert.AreEqual(first.position, second.position);
            Assert.AreEqual(FrameIndex.Reserved + 1, fixture.Frame.FrameIds.InstanceCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_AfterAnObjectLeavesTheFrame_ForgetsIt()
        {
            using var fixture = new Fixture();
            var early = fixture.Add(Object(1, new FrameSpan(F(0), 30)));
            var late = fixture.Add(Object(2, new FrameSpan(F(30), 30)));

            fixture.Build(0);
            Assert.IsTrue(fixture.IsAlive(early.ObjectId));
            Assert.IsFalse(fixture.IsAlive(late.ObjectId));

            fixture.Build(40);
            Assert.IsFalse(fixture.IsAlive(early.ObjectId), "the id map still held the old object");
            Assert.IsTrue(fixture.IsAlive(late.ObjectId));
            Assert.AreEqual(FrameIndex.Reserved + 1, fixture.Frame.FrameIds.InstanceCount);
        }
    }
}
