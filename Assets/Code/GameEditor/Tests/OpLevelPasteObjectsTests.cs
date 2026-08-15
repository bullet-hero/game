using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Operations;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // Driven against a Prefab template as TargetScope on purpose: every operation here skips its
    // LevelState writes when the pinned scope is not level.Game (see GameEditor's CLAUDE.md on
    // Prefab Mode), which is what lets the model half be exercised without building a LevelState
    // and its native collections. The paste's own model logic is identical either way.
    public class OpLevelPasteObjectsTests
    {
        private static Dictionary<ObjectId, RectObject> CreateSource()
        {
            var parent = new RectObject
            {
                ObjectId = new ObjectId(1),
                ParentObjectId = ObjectId.Null,
                Span = new FrameSpan(10, 20),
            };
            var child = new RectObject
            {
                ObjectId = new ObjectId(2),
                ParentObjectId = new ObjectId(1),
                Span = new FrameSpan(12, 5),
            };
            return new Dictionary<ObjectId, RectObject>
            {
                { parent.ObjectId, parent },
                { child.ObjectId, child },
            };
        }

        private static OpLevelPasteObjects CreatePinned(Prefab scope, int targetFrame)
        {
            var operation = new OpLevelPasteObjects();
            operation.Init(CreateSource(), targetFrame, ObjectId.Null);
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            return operation;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_InsertsWholeSubtreeWithFreshIds()
        {
            var level = new Level();
            // Wound forward so the minted ids cannot coincide with the source's own by accident -
            // a fresh Prefab counter starts at ObjectId.MinLevelValue, which IS the source's first id.
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = CreatePinned(scope, 100);
            operation.Redo(level, null, ref levelState);

            Assert.AreEqual(2, scope.Objects.Count);
            Assert.IsFalse(scope.Objects.ContainsKey(new ObjectId(1)));
            Assert.IsFalse(scope.Objects.ContainsKey(new ObjectId(2)));
            Assert.AreEqual(2, operation.Created.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_RemapsParentsInsideTheCopy()
        {
            var level = new Level();
            var scope = new Prefab();
            var levelState = default(LevelState);

            var operation = CreatePinned(scope, 0);
            operation.Redo(level, null, ref levelState);

            RectObject root = null;
            RectObject child = null;
            foreach (var obj in scope.Objects.Values)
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
        public void Redo_AlignsEarliestRootOnTheTargetFrame()
        {
            var level = new Level();
            var scope = new Prefab();
            var levelState = default(LevelState);

            var operation = CreatePinned(scope, 100);
            operation.Redo(level, null, ref levelState);

            foreach (var obj in scope.Objects.Values)
            {
                if (obj.ParentObjectId.IsValid()) continue;
                Assert.AreEqual(100, obj.Span.StartFrame);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_RemovesExactlyWhatWasAdded()
        {
            var level = new Level();
            var scope = new Prefab();
            var levelState = default(LevelState);

            scope.Objects.Add(new ObjectId(50), new RectObject { ObjectId = new ObjectId(50) });

            var operation = CreatePinned(scope, 0);
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);

            Assert.AreEqual(1, scope.Objects.Count);
            Assert.IsTrue(scope.Objects.ContainsKey(new ObjectId(50)));
        }

        // The reason the operation caches what it created: an id handed out on the first Redo is
        // that object's identity from then on. Minting fresh ones on a replay would leave anything
        // that referenced the pasted objects - a selection snapshot, a later edit in the same undo
        // buffer - pointing at nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RedoAfterUndo_ReusesTheSameIds()
        {
            var level = new Level();
            var scope = new Prefab();
            var levelState = default(LevelState);

            var operation = CreatePinned(scope, 0);
            operation.Redo(level, null, ref levelState);

            var firstIds = new List<ObjectId>();
            foreach (var obj in scope.Objects.Values) firstIds.Add(obj.ObjectId);

            operation.Undo(level, null, ref levelState);
            operation.Redo(level, null, ref levelState);

            var secondIds = new List<ObjectId>();
            foreach (var obj in scope.Objects.Values) secondIds.Add(obj.ObjectId);

            CollectionAssert.AreEquivalent(firstIds, secondIds);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Reset_ClearsEverythingForThePool()
        {
            var level = new Level();
            var scope = new Prefab();
            var levelState = default(LevelState);

            var operation = CreatePinned(scope, 0);
            operation.Redo(level, null, ref levelState);
            operation.Reset();

            Assert.IsNull(operation.Created);

            // A pooled instance that kept its cache would re-insert the PREVIOUS rental's objects.
            var reused = new Prefab();
            operation.Init(CreateSource(), 0, ObjectId.Null);
            operation.TargetScope = reused;
            operation.TargetCounter = reused;
            operation.Redo(level, null, ref levelState);

            Assert.AreEqual(2, reused.Objects.Count);
        }
    }
}
