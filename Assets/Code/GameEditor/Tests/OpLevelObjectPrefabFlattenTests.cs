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
using UnityEngine.TestTools;

namespace BH.GameEditor.Tests
{
    // Driven against a Prefab as TargetScope for OpLevelCreatePrefabObjectTests' reason: the
    // operation skips its LevelState writes when the pinned scope is not level.Game, so the model
    // half runs with no LevelState and no native collections.
    //
    // The property worth having a fixture for at all is the SECOND Redo. The chain is read off the
    // very ObjectIds tables the first Redo clears, so an operation that recollected instead of
    // caching would flatten the root and quietly leave every nested copy a placement on redo - which
    // looks like nothing at all until the next resync writes over unrelated objects.
    public class OpLevelObjectPrefabFlattenTests
    {
        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        private static PrefabObject AddPlacement(Prefab scope, string name)
        {
            var placement = new PrefabObject
            {
                ObjectId = scope.GetNextObjectId(),
                Name = name,
                Span = new FrameSpan(0, 10),
                PrefabId = PrefabId.NewGuid(),
            };
            scope.Objects.Add(placement.ObjectId, placement);
            return placement;
        }

        private static RectObject AddCopy(Prefab scope, PrefabObject owner, int innerId)
        {
            var copy = new RectObject
            {
                ObjectId = scope.GetNextObjectId(),
                ParentObjectId = owner.ObjectId,
                Span = new FrameSpan(0, 10),
            };
            scope.Objects.Add(copy.ObjectId, copy);
            owner.ObjectIds[new ObjectId(innerId)] = copy.ObjectId;
            return copy;
        }

        private static OpLevelObjectPrefabFlatten Rent(OperationPool pool, Prefab scope, ObjectId target)
        {
            var operation = pool.Get<OpLevelObjectPrefabFlatten>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(target);
            return operation;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_ReplacesThePlacementInPlace_KeepingItsChildren()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var placement = AddPlacement(scope, "placement");
            placement.Layer = 3;
            var copy = AddCopy(scope, placement, 1);

            Rent(pool, scope, placement.ObjectId).Redo(level, null, ref levelState);

            var flattened = scope.Objects[placement.ObjectId];
            Assert.IsFalse(flattened is PrefabObject);
            Assert.AreEqual("placement", flattened.Name);
            Assert.AreEqual(3, flattened.Layer);
            Assert.AreEqual(placement.ObjectId, scope.Objects[copy.ObjectId].ParentObjectId,
                "the copies are ordinary objects and stay exactly where they were");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_TakesEveryNestedPlacementItOwns()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var outer = AddPlacement(scope, "outer");
            var nested = AddPlacement(scope, "nested");
            outer.ObjectIds[new ObjectId(1)] = nested.ObjectId;
            var deepest = AddPlacement(scope, "deepest");
            nested.ObjectIds[new ObjectId(1)] = deepest.ObjectId;

            Rent(pool, scope, outer.ObjectId).Redo(level, null, ref levelState);

            foreach (var obj in scope.Objects.Values)
                Assert.IsFalse(obj is PrefabObject, obj.Name + " is still a placement");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_RestoresTheWholeChain()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var outer = AddPlacement(scope, "outer");
            var nested = AddPlacement(scope, "nested");
            outer.ObjectIds[new ObjectId(1)] = nested.ObjectId;
            var outerPrefabId = outer.PrefabId;
            var nestedPrefabId = nested.PrefabId;

            var operation = Rent(pool, scope, outer.ObjectId);
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);

            var restoredOuter = (PrefabObject)scope.Objects[outer.ObjectId];
            var restoredNested = (PrefabObject)scope.Objects[nested.ObjectId];
            Assert.AreEqual(outerPrefabId, restoredOuter.PrefabId);
            Assert.AreEqual(nestedPrefabId, restoredNested.PrefabId);
            Assert.AreEqual(nested.ObjectId, restoredOuter.ObjectIds[new ObjectId(1)],
                "the remap table is what makes the link a link");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RedoUndoRedo_LandsWhereOneRedoDid()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var outer = AddPlacement(scope, "outer");
            var nested = AddPlacement(scope, "nested");
            outer.ObjectIds[new ObjectId(1)] = nested.ObjectId;

            var operation = Rent(pool, scope, outer.ObjectId);
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);
            operation.Redo(level, null, ref levelState);

            foreach (var obj in scope.Objects.Values)
                Assert.IsFalse(obj is PrefabObject, obj.Name + " came back as a placement on the second redo");
        }

        // Flattening a copy while its owner still stands would be undone by the owner's next resync,
        // silently. The owner is what has to be flattened, and it takes this one along.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_RefusesAPlacementThatIsAnotherPlacementsCopy()
        {
            using var pool = MakePool();
            var level = new Level();
            var scope = new Prefab { ObjectIdCounter = 1 };
            var levelState = default(LevelState);

            var owner = AddPlacement(scope, "owner");
            var nested = AddPlacement(scope, "nested");
            owner.ObjectIds[new ObjectId(1)] = nested.ObjectId;

            LogAssert.ignoreFailingMessages = true;
            Rent(pool, scope, nested.ObjectId).Redo(level, null, ref levelState);
            LogAssert.ignoreFailingMessages = false;

            Assert.IsInstanceOf<PrefabObject>(scope.Objects[nested.ObjectId]);
            Assert.IsInstanceOf<PrefabObject>(scope.Objects[owner.ObjectId]);
        }
    }
}
