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

        // THE FOLD REACHES THE OPERATION, end to end: ClipboardService collects the hidden set off
        // TimelineCollapseRules and hands it here, and the lanes it names count as free. Without
        // it the copy climbs over a block of rows that are not on screen.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_FoldedLanes_DoNotPushTheCopy()
        {
            var level = new Level();
            var levelState = default(LevelState);

            var climbed = PasteInto(MakeFoldedScope(), level, ref levelState, null);
            var offered = PasteInto(MakeFoldedScope(), level, ref levelState,
                new[] { new ObjectId(11), new ObjectId(12) });

            Assert.Greater(climbed, offered, "the folded block is what the copy used to climb over");
            Assert.AreEqual(1, offered, "folded away, the copy keeps the lane it was authored on");
        }

        // A template's root sits on lane 0 and is still drawn, so it occupies; its two children are
        // the folded ones, on lanes 1 and 2.
        private static Prefab MakeFoldedScope()
        {
            var scope = new Prefab { ObjectIdCounter = 100 };
            scope.Root.Span = new FrameSpan(1, 200);

            for (var i = 0; i < 2; i++)
            {
                var hidden = new RectObject
                {
                    ObjectId = new ObjectId(11 + i),
                    ParentObjectId = ObjectId.PrefabRoot,
                    Span = new FrameSpan(1, 200),
                    Layer = 1 + i,
                };
                scope.Objects.Add(hidden.ObjectId, hidden);
            }

            return scope;
        }

        /// <summary> The layer the pasted ROOT landed on. </summary>
        private static int PasteInto(Prefab scope, Level level, ref LevelState levelState,
            ICollection<ObjectId> ignoredLayerOwners)
        {
            var source = CreateSource();
            source[new ObjectId(1)].Layer = 1;

            var operation = new OpLevelPasteObjects();
            operation.Init(source, 10, ObjectId.Null, ignoredLayerOwners);
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Redo(level, null, ref levelState);

            // The copy's root is the one whose parent reference a paste dropped - a child keeps
            // its own, remapped onto the copy beside it.
            foreach (var created in operation.Created)
            {
                if (!created.ParentObjectId.IsNotNull()) return created.Layer;
            }

            return int.MinValue;
        }
    }
}
