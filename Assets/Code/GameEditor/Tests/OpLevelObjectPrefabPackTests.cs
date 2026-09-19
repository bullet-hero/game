using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // Driven against a Prefab as TargetScope for OpLevelObjectPrefabFlattenTests' reason: the
    // operation skips its LevelState writes when the pinned scope is not level.Game, so the model
    // half runs with no LevelState and no native collections. The template it CREATES still lands in
    // level.Resources.Prefabs, which is what a nested pack does too.
    //
    // What the fixture is really for is the pair of properties that make a pack reversible: the
    // level must look identical afterwards (same start frame, same effective layers, same parent),
    // and a redo-after-undo must reuse the very same template and placement rather than mint a
    // second pair beside them.
    public class OpLevelObjectPrefabPackTests
    {
        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        private static RectObject AddObject(Prefab scope, string name, int startFrame = 0,
            int frameDuration = 10, int layer = 0, ObjectId parentId = default)
        {
            var obj = new RectObject
            {
                ObjectId = scope.GetNextObjectId(),
                ParentObjectId = parentId,
                Name = name,
                Span = new FrameSpan(startFrame, frameDuration),
                Layer = layer,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        // A SHAPE WHERE THE TEST IS NOT ABOUT PROMOTION. A selection whose one root is a plain
        // RectObject makes that node the template's root (PrefabPackUtils' own header), so it stops
        // being an entry in Objects and its layer moves to the placement - which is right, and
        // would quietly turn every test below into a test of that one path. A shape cannot be
        // promoted, so it is what an ordinary pack is exercised through.
        private static ShapeObject AddShape(Prefab scope, string name, int startFrame = 0,
            int frameDuration = 10, int layer = 0, ObjectId parentId = default)
        {
            var obj = new ShapeObject
            {
                ObjectId = scope.GetNextObjectId(),
                ParentObjectId = parentId,
                Name = name,
                Span = new FrameSpan(startFrame, frameDuration),
                Layer = layer,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        private static OpLevelObjectPrefabPack Rent(OperationPool pool, Prefab scope,
            IReadOnlyList<ObjectId> roots, string name = "Packed")
        {
            var operation = pool.Get<OpLevelObjectPrefabPack>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(roots, name);
            return operation;
        }

        private static PrefabObject FindPlacement(Prefab scope)
        {
            foreach (var obj in scope.Objects.Values)
                if (obj is PrefabObject placement)
                    return placement;
            return null;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_MovesTheSelectionIntoANewTemplate()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var first = AddShape(scope, "first");
            var second = AddObject(scope, "second", parentId: first.ObjectId);

            var operation = Rent(pool, scope, new[] { first.ObjectId });
            operation.Redo(level, null, ref levelState);

            Assert.AreEqual(1, level.Resources.Prefabs.Count);
            var template = level.Resources.Prefabs[operation.CreatedPrefabId];
            Assert.AreEqual(2, template.Objects.Count);

            Assert.IsFalse(scope.Objects.ContainsKey(first.ObjectId));
            Assert.IsFalse(scope.Objects.ContainsKey(second.ObjectId));

            // The placement plus the two copies it materialized from the template.
            Assert.AreEqual(3, scope.Objects.Count);
            Assert.AreEqual(operation.CreatedObjectId, FindPlacement(scope).ObjectId);
        }

        // A template's spans are local to its own timeline and the materializer adds the placement's
        // start back on, so this is what makes the level play exactly as it did.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_PlacementCoversTheSelectionsOwnSpan()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var early = AddObject(scope, "early", startFrame: 300, frameDuration: 60);
            var late = AddObject(scope, "late", startFrame: 380, frameDuration: 20);

            Rent(pool, scope, new[] { early.ObjectId, late.ObjectId })
                .Redo(level, null, ref levelState);

            var placement = FindPlacement(scope);
            Assert.AreEqual(300, placement.Span.StartFrame);
            Assert.AreEqual(400, placement.Span.EndFrame);

            foreach (var obj in scope.Objects.Values)
            {
                if (obj is PrefabObject) continue;
                Assert.GreaterOrEqual(obj.Span.StartFrame, 300,
                    "a materialized copy is offset by the placement's own start");
            }
        }

        // THE CASE THAT CRASHED PLAYBACK. A span is absolute, so packing has to move a child onto
        // the template's timeline exactly as it moves its root - a child left where it was came back
        // out (startFrame - MinFrame) frames late, outside the very parent LevelState fits it
        // against, and BuildInstancesJob threw "Frame must be at least 1" on the first frame it drew.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_AChildMaterializesBackOntoItsOwnFrames()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var root = AddObject(scope, "root", startFrame: 300, frameDuration: 60);
            AddObject(scope, "child", startFrame: 310, frameDuration: 10, parentId: root.ObjectId);

            Rent(pool, scope, new[] { root.ObjectId }).Redo(level, null, ref levelState);

            var rootCopy = FindByName(scope, "root");
            var childCopy = FindByName(scope, "child");

            Assert.AreEqual(300, rootCopy.Span.StartFrame);
            Assert.AreEqual(310, childCopy.Span.StartFrame);
            Assert.AreEqual(10, childCopy.Span.FrameDuration);
            Assert.AreEqual(rootCopy.ObjectId, childCopy.ParentObjectId,
                "the copy must stay parented to the copy, not to the placement");
        }

        private static RectObject FindByName(Prefab scope, string name)
        {
            foreach (var obj in scope.Objects.Values)
                if (obj.Name == name)
                    return obj;
            return null;
        }

        // An effective layer is the sum of the whole parent chain, so what has to hold is the SUM:
        // the packed object's layer is rebased onto the first layer ABOVE the template's own root
        // (which occupies zero) and the rest of the offset goes to the placement. Asserting a zero
        // placement instead was asserting half of that - true only while the template described its
        // content in the level's own layers rather than in its root's. See PrefabPackUtils' own note.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_PlacementTakesTheLayerAndTheContentIsRebasedOntoTheRoot()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var packed = AddShape(scope, "packed", layer: 4);
            AddObject(scope, "bystander", layer: 0);

            Rent(pool, scope, new[] { packed.ObjectId }).Redo(level, null, ref levelState);

            var placement = FindPlacement(scope);
            Assert.AreEqual(3, placement.Layer, "what the packed object's layer was, less the one the content takes");
            Assert.AreEqual(1, FindByName(scope, "packed").Layer, "one above the template's root, never on it");
            Assert.AreEqual(4, placement.Layer + FindByName(scope, "packed").Layer,
                "and the draw order is the sum, unchanged");
        }

        // THE DEGENERATE CASE THE ROOT EXISTS FOR: one plain group node packs into a template whose
        // ROOT it becomes, rather than into placement -> node -> children. Nothing disappears - the
        // node is the root row in Prefab Mode, under its own name - and nothing moves, because the
        // two halves the template does not own (its layer and its span) go to the placement.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_Promotion_TheGroupNodeBecomesTheTemplatesRoot()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var group = AddObject(scope, "group", layer: 4);
            AddObject(scope, "child", parentId: group.ObjectId);

            var operation = Rent(pool, scope, new[] { group.ObjectId });
            operation.Redo(level, null, ref levelState);

            var template = level.Resources.Prefabs[operation.CreatedPrefabId];
            Assert.AreEqual("group", template.Root.Name, "the node keeps its own name, as the root");
            Assert.AreEqual(1, template.Objects.Count, "and is not an entry beside its child");

            var placement = FindPlacement(scope);
            Assert.AreEqual(4, placement.Layer, "its layer is the placement's, so draw order survives");
            Assert.AreEqual("group", placement.Name, "and its name arrives with the materialized root");

            // The placement plus the one copy - where an ordinary pack of the same shape would leave
            // the placement plus two.
            Assert.AreEqual(2, scope.Objects.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_PlacementTakesTheSelectionsCommonParent()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var parent = AddObject(scope, "parent");
            var first = AddObject(scope, "first", parentId: parent.ObjectId);
            var second = AddObject(scope, "second", parentId: parent.ObjectId);

            Rent(pool, scope, new[] { first.ObjectId, second.ObjectId })
                .Redo(level, null, ref levelState);

            Assert.AreEqual(parent.ObjectId, FindPlacement(scope).ParentObjectId);
        }

        // Two roots under different parents have no one parent to inherit, and picking either would
        // silently move half the selection into a transform it never had.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_MixedParents_PlacementBecomesARoot()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var parent = AddObject(scope, "parent");
            var first = AddObject(scope, "first", parentId: parent.ObjectId);
            var second = AddObject(scope, "second");

            Rent(pool, scope, new[] { first.ObjectId, second.ObjectId })
                .Redo(level, null, ref levelState);

            Assert.AreEqual(ObjectId.Null, FindPlacement(scope).ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_RestoresTheObjectsAndDropsTheTemplate()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var packed = AddObject(scope, "packed", startFrame: 12, layer: 3);
            var child = AddObject(scope, "child", parentId: packed.ObjectId);

            var operation = Rent(pool, scope, new[] { packed.ObjectId });
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);

            Assert.AreEqual(0, level.Resources.Prefabs.Count);
            Assert.AreEqual(2, scope.Objects.Count);

            var restored = scope.Objects[packed.ObjectId];
            Assert.AreSame(packed, restored, "the very same instances come back, not fresh copies");
            Assert.AreEqual(12, restored.Span.StartFrame);
            Assert.AreEqual(3, restored.Layer);
            Assert.AreEqual(packed.ObjectId, scope.Objects[child.ObjectId].ParentObjectId);
        }

        // Same "mint once, replay forever" contract CreateObjectOperation documents: an id handed
        // out on the first Redo is that object's identity from then on.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RedoAfterUndo_ReusesTheSameTemplateAndPlacement()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var packed = AddObject(scope, "packed");

            var operation = Rent(pool, scope, new[] { packed.ObjectId });
            operation.Redo(level, null, ref levelState);
            var prefabId = operation.CreatedPrefabId;
            var placementId = operation.CreatedObjectId;

            operation.Undo(level, null, ref levelState);
            operation.Redo(level, null, ref levelState);

            Assert.AreEqual(prefabId, operation.CreatedPrefabId);
            Assert.AreEqual(placementId, operation.CreatedObjectId);
            Assert.AreEqual(1, level.Resources.Prefabs.Count);
            Assert.AreEqual(placementId, FindPlacement(scope).ObjectId);
        }

        // A copy some OTHER placement owns is not the author's to pack: its owner's next resync
        // writes it straight back, so packing it would silently duplicate it. The placement itself is
        // what has to be packed, and it takes its copies along.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_LeavesAMaterializedChildOfAnUnpackedPlacementAlone()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var owner = new PrefabObject
            {
                ObjectId = scope.GetNextObjectId(),
                Name = "owner",
                Span = new FrameSpan(0, 10),
                PrefabId = PrefabId.NewGuid(),
            };
            scope.Objects.Add(owner.ObjectId, owner);

            var copy = AddObject(scope, "copy", parentId: owner.ObjectId);
            owner.ObjectIds[new ObjectId(1)] = copy.ObjectId;

            Rent(pool, scope, new[] { copy.ObjectId }).Redo(level, null, ref levelState);

            Assert.AreEqual(0, level.Resources.Prefabs.Count, "nothing was packable");
            Assert.IsTrue(scope.Objects.ContainsKey(copy.ObjectId));
            Assert.AreEqual(copy.ObjectId, owner.ObjectIds[new ObjectId(1)]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_EmptySelection_DoesNothing()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            AddObject(scope, "bystander");

            Rent(pool, scope, new ObjectId[0]).Redo(level, null, ref levelState);

            Assert.AreEqual(0, level.Resources.Prefabs.Count);
            Assert.AreEqual(1, scope.Objects.Count);
        }
    }
}
