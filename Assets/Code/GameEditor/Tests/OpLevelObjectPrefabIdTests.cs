using System.Text.RegularExpressions;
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
    // THE ONE PLACE A PREFAB EDGE IS ADDED, which is what lets its cycle check be one edge rather
    // than a whole-graph revalidation - and what makes this fixture the place the refusal is pinned.
    // A template that transitively places itself materializes nothing anywhere (Resync and the
    // load-time expander both stop on their depth backstop), so the assignment has to be refused at
    // the edit rather than reported by the validator on a level already saved with it.
    //
    // Driven against a Prefab as TargetScope for OpLevelObjectPrefabFlattenTests' reason: the
    // LevelState half is skipped when the pinned scope is not level.Game, so the model half runs with
    // no native collections. That is also the only scope a cycle is reachable from - a level-hosted
    // placement can never close one.
    public class OpLevelObjectPrefabIdTests
    {
        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            // A REAL ResourceSettings, unlike the neighbouring fixtures' null: the cycle walk reads
            // PrefabsMaxInheritanceLevel off it.
            var materializer = new PrefabMaterializer(builder,
                ScriptableObject.CreateInstance<ResourceSettings>());
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        // OUTER already places INNER, so assigning OUTER to anything inside INNER closes the loop.
        private static Level BuildLevel(out Prefab outer, out Prefab inner)
        {
            var level = new Level();

            inner = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            level.Resources.Prefabs.Add(inner.PrefabId, inner);

            outer = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            level.Resources.Prefabs.Add(outer.PrefabId, outer);

            var nested = new PrefabObject
            {
                ObjectId = outer.GetNextObjectId(),
                Name = "nested",
                Span = new FrameSpan(0, 10),
                PrefabId = inner.PrefabId,
            };
            outer.Objects.Add(nested.ObjectId, nested);

            return level;
        }

        private static PrefabObject AddEmptyPlacement(Prefab scope)
        {
            var placement = new PrefabObject
            {
                ObjectId = scope.GetNextObjectId(),
                Name = "placement",
                Span = new FrameSpan(0, 10),
            };
            scope.Objects.Add(placement.ObjectId, placement);
            return placement;
        }

        private static OpLevelObjectPrefabId Rent(OperationPool pool, Prefab scope, ObjectId target,
            PrefabId value)
        {
            var operation = pool.Get<OpLevelObjectPrefabId>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(target, value);
            return operation;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_RefusesAnAssignmentThatWouldCloseACycle()
        {
            using var pool = MakePool();
            var level = BuildLevel(out var outer, out var inner);
            var levelState = default(LevelState);

            var placement = AddEmptyPlacement(inner);

            LogAssert.Expect(LogType.Error, new Regex("would make a template place itself"));
            Rent(pool, inner, placement.ObjectId, outer.PrefabId).Redo(level, null, ref levelState);

            Assert.IsFalse(placement.PrefabId.IsEnabled(), "the edge must not be written");
            Assert.AreEqual(0, placement.ObjectIds.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_RefusesATemplatePlacedInsideItself()
        {
            using var pool = MakePool();
            var level = BuildLevel(out var outer, out _);
            var levelState = default(LevelState);

            var placement = AddEmptyPlacement(outer);

            LogAssert.Expect(LogType.Error, new Regex("would make a template place itself"));
            Rent(pool, outer, placement.ObjectId, outer.PrefabId).Redo(level, null, ref levelState);

            Assert.IsFalse(placement.PrefabId.IsEnabled());
        }

        // A REFUSAL IS A NO-OP REDO, not a half-applied one, which is the whole reason _value is
        // reset rather than left pointing at what was refused: the next Undo replays the same
        // assignment backwards and would otherwise destroy a subtree that was never built.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_AfterARefusal_LeavesThePlacementAloneToo()
        {
            using var pool = MakePool();
            var level = BuildLevel(out var outer, out var inner);
            var levelState = default(LevelState);

            var placement = AddEmptyPlacement(inner);

            LogAssert.Expect(LogType.Error, new Regex("would make a template place itself"));
            var operation = Rent(pool, inner, placement.ObjectId, outer.PrefabId);
            operation.Redo(level, null, ref levelState);
            operation.Undo(level, null, ref levelState);

            Assert.IsFalse(placement.PrefabId.IsEnabled());
            Assert.AreEqual(0, placement.ObjectIds.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_StillAssignsATemplateThatClosesNothing()
        {
            using var pool = MakePool();
            var level = BuildLevel(out _, out var inner);
            var levelState = default(LevelState);

            var third = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            level.Resources.Prefabs.Add(third.PrefabId, third);

            var placement = AddEmptyPlacement(inner);

            Rent(pool, inner, placement.ObjectId, third.PrefabId).Redo(level, null, ref levelState);

            Assert.AreEqual(third.PrefabId, placement.PrefabId);
        }
    }
}
