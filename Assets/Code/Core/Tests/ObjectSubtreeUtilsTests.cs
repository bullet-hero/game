using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Collect/Materialize are the whole copy half of the editor's clipboard, and both are pure
    // dictionary arithmetic on purpose (no LevelState, no Unity types) precisely so they can be
    // driven from here rather than only through a running editor.
    public class ObjectSubtreeUtilsTests
    {
        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private class TestCounter : IObjectIdCounter
        {
            private int _next = 100;
            public ObjectId GetNextObjectId() => new(_next++);
        }

        private static RectObject AddObject(TestScope scope, int id, int parentId = 0,
            int startFrame = 0, int frameDuration = 10, int layer = 0)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Span = new FrameSpan(startFrame, frameDuration),
                Layer = layer,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_TakesWholeSubtree()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);
            AddObject(scope, 3, parentId: 2);
            AddObject(scope, 4); // unrelated, must not come along

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });

            Assert.AreEqual(3, collected.Count);
            CollectionAssert.AreEquivalent(
                new[] { new ObjectId(1), new ObjectId(2), new ObjectId(3) }, collected.Keys);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_ParentAndChildBothSelected_TakesEachOnce()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1), new ObjectId(2) });

            Assert.AreEqual(2, collected.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_ParentLeftBehind_BecomesRoot()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);

            // The child alone: its parent stayed in the level, so the copy cannot keep pointing at
            // an id that means nothing where it will be pasted.
            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(2) });

            Assert.AreEqual(1, collected.Count);
            Assert.AreEqual(ObjectId.Null, collected[new ObjectId(2)].ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_CopiesRatherThanAliases()
        {
            var scope = new TestScope();
            var original = AddObject(scope, 1);

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });
            collected[new ObjectId(1)].Layer = 42;

            Assert.AreNotSame(original, collected[new ObjectId(1)]);
            Assert.AreEqual(0, original.Layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_SkipsMaterializedPrefabChildren()
        {
            var scope = new TestScope();
            var placement = new PrefabObject
            {
                ObjectId = new ObjectId(1),
                ParentObjectId = ObjectId.Null,
                Span = new FrameSpan(0, 10),
            };
            scope.Objects.Add(placement.ObjectId, placement);

            AddObject(scope, 2, parentId: 1); // materialized child of that placement
            placement.ObjectIds[new ObjectId(7)] = new ObjectId(2);

            // The child is rebuilt from the template when the copied placement re-materializes -
            // carrying it along as an ordinary object would double it.
            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });

            Assert.AreEqual(1, collected.Count);
            Assert.IsTrue(collected.ContainsKey(new ObjectId(1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_CyclicParenting_Terminates()
        {
            var scope = new TestScope();
            AddObject(scope, 1, parentId: 2);
            AddObject(scope, 2, parentId: 1);

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });

            Assert.AreEqual(2, collected.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_MintsFreshIdsAndRemapsInternalParents()
        {
            var source = new TestScope();
            AddObject(source, 1);
            AddObject(source, 2, parentId: 1);
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 0, ObjectId.Null, created);

            Assert.AreEqual(2, created.Count);
            Assert.AreEqual(2, host.Objects.Count);
            foreach (var obj in created) Assert.GreaterOrEqual(obj.ObjectId.value, 100);

            // Exactly one root, and the other one points at it - not at the id it had in the source.
            RectObject root = null;
            RectObject child = null;
            foreach (var obj in created)
            {
                if (obj.ParentObjectId.IsValid()) child = obj;
                else root = obj;
            }
            Assert.NotNull(root);
            Assert.NotNull(child);
            Assert.AreEqual(root.ObjectId, child.ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_ShiftsRootSpansOnly()
        {
            var source = new TestScope();
            AddObject(source, 1, startFrame: 30, frameDuration: 10);
            AddObject(source, 2, parentId: 1, startFrame: 35, frameDuration: 5);
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 100, ObjectId.Null, created);

            foreach (var obj in created)
            {
                if (obj.ParentObjectId.IsValid()) Assert.AreEqual(35, obj.Span.StartFrame);
                else Assert.AreEqual(100, obj.Span.StartFrame);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_KeepsRelativeSpacingBetweenRoots()
        {
            var source = new TestScope();
            AddObject(source, 1, startFrame: 10);
            AddObject(source, 2, startFrame: 25);
            var collected = ObjectSubtreeUtils.Collect(source,
                new[] { new ObjectId(1), new ObjectId(2) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 200, ObjectId.Null, created);

            var starts = new List<int>();
            foreach (var obj in created) starts.Add(obj.Span.StartFrame);
            starts.Sort();

            Assert.AreEqual(200, starts[0]);
            Assert.AreEqual(215, starts[1]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_MovesRootsOffOccupiedLayersTogether()
        {
            var source = new TestScope();
            AddObject(source, 1, layer: 0);
            AddObject(source, 2, layer: 3);
            var collected = ObjectSubtreeUtils.Collect(source,
                new[] { new ObjectId(1), new ObjectId(2) });

            var host = new TestScope();
            AddObject(host, 50, layer: 0); // the layer the first copy would otherwise land on

            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 0, ObjectId.Null, created);

            var layers = new List<int>();
            foreach (var obj in created) layers.Add(obj.Layer);
            layers.Sort();

            // One shared offset, so the gap the author authored (0 and 3) survives the move.
            Assert.AreEqual(3, layers[1] - layers[0]);
            Assert.AreNotEqual(0, layers[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_ClearsCopiedPlacementObjectIds()
        {
            var source = new TestScope();
            var placement = new PrefabObject
            {
                ObjectId = new ObjectId(1),
                Span = new FrameSpan(0, 10),
            };
            placement.ObjectIds[new ObjectId(7)] = new ObjectId(2);
            source.Objects.Add(placement.ObjectId, placement);

            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 0, ObjectId.Null, created);

            var copy = (PrefabObject)created[0];
            Assert.AreEqual(0, copy.ObjectIds.Count);
            // The original's own table is untouched - the copy is a different instance entirely.
            Assert.AreEqual(1, placement.ObjectIds.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetMinStartFrame_IgnoresChildren()
        {
            var source = new TestScope();
            AddObject(source, 1, startFrame: 50);
            AddObject(source, 2, parentId: 1, startFrame: 5); // authored against its parent's span
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            Assert.AreEqual(50, ObjectSubtreeUtils.GetMinStartFrame(collected));
        }
    }
}
