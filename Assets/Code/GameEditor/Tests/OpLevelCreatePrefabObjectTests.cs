using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // The seeded half of OpLevelCreatePrefabObject - "place THIS prefab here", one operation rather
    // than a create plus an OpLevelObjectPrefabId, because the placement's ObjectId is minted inside
    // this operation's own Redo and nothing can address it before that.
    //
    // Driven against a Prefab as TargetScope for OpLevelPasteObjectsTests' reason: the operation
    // skips its LevelState writes when the pinned scope is not level.Game, so the model half is
    // exercised with no LevelState and no native collections. The template being materialized still
    // lives in level.Resources.Prefabs, which is where PrefabMaterializer looks for it either way.
    public class OpLevelCreatePrefabObjectTests
    {
        private const int TemplateObjects = 2;

        private static readonly PrefabId Template = PrefabId.NewGuid();

        // Neither collaborator is dereferenced on any path here - MaterializePlacement touches the
        // LevelStateBuilder only when syncing LevelState, and ResourceSettings only while resyncing
        // nested templates. Same nulls OperationPoolCompositeTests already relies on.
        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        private static Level MakeLevel()
        {
            var level = new Level();

            var template = new Prefab { PrefabId = Template, ObjectIdCounter = 1 };
            var root = new RectObject
            {
                ObjectId = new ObjectId(1),
                ParentObjectId = ObjectId.Null,
                Span = new FrameSpan(0, 10),
            };
            var child = new RectObject
            {
                ObjectId = new ObjectId(2),
                ParentObjectId = new ObjectId(1),
                Span = new FrameSpan(0, 10),
            };
            template.Objects.Add(root.ObjectId, root);
            template.Objects.Add(child.ObjectId, child);

            level.Resources.Prefabs.Add(Template, template);
            return level;
        }

        private static OpLevelCreatePrefabObject Rent(OperationPool pool, Prefab scope)
        {
            var operation = pool.Get<OpLevelCreatePrefabObject>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            return operation;
        }

        private static PrefabObject Placement(Prefab scope, OpLevelCreatePrefabObject operation)
            => (PrefabObject)scope.Objects[operation.CreatedObjectId];

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Seeded_Redo_CreatesThePlacementAlreadyPointingAtTheTemplate()
        {
            using var pool = MakePool();
            var level = MakeLevel();
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = Rent(pool, scope);
            operation.Init(0, ObjectId.Null, Template);
            operation.Redo(level, null, ref levelState);

            var placement = Placement(scope, operation);
            Assert.AreEqual(Template, placement.PrefabId);
            Assert.IsTrue(operation.SeedsPlacement);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Seeded_Redo_MaterializesTheTemplateInTheSameStep()
        {
            using var pool = MakePool();
            var level = MakeLevel();
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = Rent(pool, scope);
            operation.Init(0, ObjectId.Null, Template);
            operation.Redo(level, null, ref levelState);

            var placement = Placement(scope, operation);
            Assert.AreEqual(TemplateObjects, placement.ObjectIds.Count);
            Assert.AreEqual(1 + TemplateObjects, scope.Objects.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Seeded_Undo_TakesTheMaterializedChildrenWithThePlacement()
        {
            using var pool = MakePool();
            var level = MakeLevel();
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = Rent(pool, scope);
            operation.Init(0, ObjectId.Null, Template);
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);

            // Nothing at all is left - a placement whose children survived its own undo is exactly
            // the orphaned subtree this operation exists to avoid.
            Assert.AreEqual(0, scope.Objects.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Seeded_UndoThenRedo_MaterializesAgain()
        {
            using var pool = MakePool();
            var level = MakeLevel();
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = Rent(pool, scope);
            operation.Init(0, ObjectId.Null, Template);
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);
            operation.Redo(level, null, ref levelState);

            var placement = Placement(scope, operation);
            Assert.AreEqual(Template, placement.PrefabId);
            Assert.AreEqual(TemplateObjects, placement.ObjectIds.Count);
            Assert.AreEqual(1 + TemplateObjects, scope.Objects.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Unseeded_IsExactlyWhatItAlwaysWas()
        {
            using var pool = MakePool();
            var level = MakeLevel();
            var scope = new Prefab { ObjectIdCounter = 100 };
            var levelState = default(LevelState);

            var operation = Rent(pool, scope);
            operation.Init(0, ObjectId.Null);
            operation.Redo(level, null, ref levelState);

            var placement = Placement(scope, operation);
            Assert.IsFalse(operation.SeedsPlacement);
            Assert.IsFalse(placement.PrefabId.IsEnabled());
            Assert.AreEqual(0, placement.ObjectIds.Count);
            Assert.AreEqual(1, scope.Objects.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Release_ClearsTheSeed()
        {
            using var pool = MakePool();

            var operation = pool.Get<OpLevelCreatePrefabObject>();
            operation.Init(0, ObjectId.Null, Template);
            Assert.IsTrue(operation.SeedsPlacement);

            // A pooled operation rented again must not still be pointing at the last template it
            // placed - Reset is what OperationPool runs on release.
            pool.Release(operation);
            Assert.IsFalse(pool.Get<OpLevelCreatePrefabObject>().SeedsPlacement);
        }
    }
}
