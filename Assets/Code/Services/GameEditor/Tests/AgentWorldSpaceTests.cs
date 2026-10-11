using BH.Core;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Transforms;
using BH.Services.GameEditor.Agent;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    // The frame-free half of a world-space position key; the probe's own half is checked live.
    public class AgentWorldSpaceTests
    {
        private sealed class FakeSpace : IAgentWorldSpace
        {
            public bool Succeeds = true;
            public int Calls;
            public float2 Offset = new(10f, 20f);

            public bool TryWorldToLocal(ref LevelState state, ObjectId id, int globalFrame, float2 world,
                out float2 local, out string error)
            {
                Calls++;
                local = Succeeds ? world - Offset : default;
                error = Succeeds ? null : "the parent of #5 has a zero scale at frame 30.";
                return Succeeds;
            }
        }

        private static ShapeObject Child() => new() { ObjectId = new ObjectId(5), ParentObjectId = new ObjectId(2) };

        private static ShapeObject Root() => new() { ObjectId = new ObjectId(5), ParentObjectId = ObjectId.Null };

        private static PosKey Key(float x, float y) => new(new Vector2Value(x, y), 1);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Root_KeepsItsValue_AndNeverAsksTheFrame()
        {
            var space = new FakeSpace();
            var key = Key(3f, 4f);
            var state = default(LevelState);

            Assert.IsTrue(AgentWorldSpace.TryApply(space, false, Root(), 30, key, ref state, out var error), error);

            var literal = (Vector2Value)key.Pos;
            Assert.AreEqual(3f, literal.X);
            Assert.AreEqual(4f, literal.Y);
            Assert.AreEqual(0, space.Calls);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Child_TakesTheLocalValueTheFrameAnswers()
        {
            var key = Key(13f, 24f);
            var state = default(LevelState);

            Assert.IsTrue(AgentWorldSpace.TryApply(new FakeSpace(), false, Child(), 30, key, ref state, out _));

            var literal = (Vector2Value)key.Pos;
            Assert.AreEqual(3f, literal.X);
            Assert.AreEqual(4f, literal.Y);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARandomPosition_IsRefused_NamingItsKind()
        {
            var key = new PosKey(new Vector2Rect(), 1);
            var state = default(LevelState);

            Assert.IsFalse(AgentWorldSpace.TryApply(new FakeSpace(), false, Child(), 30, key, ref state, out var error));
            StringAssert.Contains("Vector2Rect", error);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InsideATemplate_IsRefused()
        {
            var state = default(LevelState);

            Assert.IsFalse(AgentWorldSpace.TryApply(new FakeSpace(), true, Root(), 30, Key(1f, 1f), ref state,
                out var error));
            StringAssert.Contains("template", error);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFrameThatCannotConvert_IsRefused_AndTheValueStays()
        {
            var key = Key(13f, 24f);
            var state = default(LevelState);

            Assert.IsFalse(AgentWorldSpace.TryApply(new FakeSpace { Succeeds = false }, false, Child(), 30, key,
                ref state, out var error));
            StringAssert.Contains("zero scale", error);
            Assert.AreEqual(13f, ((Vector2Value)key.Pos).X);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Convert_ThenApply_PutsTheChildsPivotOnTheWorldPoint()
        {
            var parent = new RectTransform2D(new float2(1f, 2f), 0f, 0.3f, new float2(4f, 2f), new float2(2f, 1f),
                new float2(0.5f), new float2(0.5f), new float2(0.25f, 0.75f));
            var child = new RectTransform2D(float2.zero, 0f, 0f, new float2(1f, 1f), new float2(1f, 1f),
                new float2(0f, 1f), new float2(0f, 1f), new float2(0.2f, 0.7f));
            var world = new float2(-3f, 5f);

            Assert.IsTrue(AgentWorldSpace.TryConvert(parent, child, world, out var local));

            child.position = local;
            child.Apply(parent);
            Assert.AreEqual(world.x, child.position.x, 1e-4f);
            Assert.AreEqual(world.y, child.position.y, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Convert_UnderAZeroScaleParent_Fails()
        {
            var parent = new RectTransform2D(float2.zero, 0f, 0f, new float2(1f, 1f), new float2(0f, 1f));

            Assert.IsFalse(AgentWorldSpace.TryConvert(parent, RectTransform2D.Default, new float2(1f, 1f), out _));
        }
    }
}
