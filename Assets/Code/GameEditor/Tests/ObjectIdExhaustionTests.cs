using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.GameEditor.Tests
{
    // WHAT HAPPENS AT THE END OF THE ID SPACE, and the answer is: nothing is written. Ids are never
    // reused, so a scope's counter only climbs and one day there is no next id - at which point the
    // three wrong answers are wrapping (the next value is not an id), going negative (that range is
    // game-space objects and the reserved Camera/LocalPlayer/PrefabRoot parents, so it is a silent
    // collision rather than an error) and reusing a freed id (precisely what never-reuse buys).
    //
    // So a creation REFUSES, as a no-op Redo that stays consistent under Undo because nothing was
    // written - the same shape OpLevelObjectPrefabId's cycle refusal and OpLevelObjectParent's depth
    // refusal already take. A BULK create reserves its whole run first, since a paste that minted
    // half a subtree and then refused is the one failure worse than refusing outright.
    //
    // Driven against a scope that is not level.Game, like CreationSpanTests: every creation skips
    // its LevelState writes unless the pinned scope IS the level's own, so the model half runs with
    // no native collections behind it.
    //
    // Docs/Issues/LEVEL_MODEL_ANALYSIS.md section D2 is the record.
    public class ObjectIdExhaustionTests
    {
        private sealed class TestScope : IObjectScope, IObjectIdCounter
        {
            public int Counter = ObjectId.MinLevelValue;

            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
            public ObjectId GetNextObjectId() => new(Counter++);
            public long GetRemainingObjectIds() => LevelRules.RemainingObjectIds(Counter);
            public bool CanMintObjectIds(int count) => LevelRules.CanMintObjectIds(Counter, count);
        }

        private static OperationPool MakePool()
        {
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(ScriptableObject.CreateInstance<LevelEditorSettings>(),
                builder, materializer, new GameEditorSettings());
        }

        // One past the last mintable id - GetNextObjectId hands out the counter's value and then
        // increments, so a counter AT MaxObjectIds still has exactly one id in it.
        private static TestScope ExhaustedScope()
        {
            var scope = new TestScope { Counter = LevelRules.MaxObjectIds };
            scope.GetNextObjectId();
            Assert.IsFalse(scope.CanMintObjectIds(1), "The fixture did not actually exhaust the counter");
            return scope;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestCreationRefusesAndWritesNothing()
        {
            var pool = MakePool();
            var scope = ExhaustedScope();
            var level = new Level();
            var levelState = default(LevelState);

            var operation = pool.Get<OpLevelCreateRectObject>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(FrameRules.MinFrame, ObjectId.Null);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("object id"));
            operation.Redo(level, null, ref levelState);

            Assert.IsEmpty(scope.Objects, "A refused creation must add nothing to the scope");
            Assert.AreEqual(ObjectId.Null, operation.CreatedObjectId);
        }

        // The half that is easy to leave out: a refusal has to be a no-op on BOTH sides, or the undo
        // of a creation that never happened goes looking for an object that was never cached.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestUndoOfARefusedCreationIsAlsoANoOp()
        {
            var pool = MakePool();
            var scope = ExhaustedScope();
            var level = new Level();
            var levelState = default(LevelState);

            var operation = pool.Get<OpLevelCreateRectObject>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(FrameRules.MinFrame, ObjectId.Null);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("object id"));
            operation.Redo(level, null, ref levelState);

            Assert.DoesNotThrow(() => operation.Undo(level, null, ref levelState));
            Assert.IsEmpty(scope.Objects);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestCreationSucceedsOnTheVeryLastId()
        {
            var pool = MakePool();
            var scope = new TestScope { Counter = LevelRules.MaxObjectIds };
            var level = new Level();
            var levelState = default(LevelState);

            var operation = pool.Get<OpLevelCreateRectObject>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(FrameRules.MinFrame, ObjectId.Null);
            operation.Redo(level, null, ref levelState);

            Assert.AreEqual(1, scope.Objects.Count);
            Assert.AreEqual(LevelRules.MaxObjectIds, operation.CreatedObjectId.value);
        }

        // A BULK create asks for the whole run at once. Three ids left and four objects to paste is a
        // refusal, not three objects and a complaint.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TestBulkReservationRefusesAPartialRun()
        {
            var scope = new TestScope { Counter = LevelRules.MaxObjectIds - 2 };

            Assert.IsTrue(ObjectIdBudget.TryReserve(scope, 3, "test"));

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("object id"));
            Assert.IsFalse(ObjectIdBudget.TryReserve(scope, 4, "test"));

            Assert.AreEqual(LevelRules.MaxObjectIds - 2, scope.Counter,
                "Asking must not consume anything");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestAGeneratorRunReservesAWholeObjectBudget()
        {
            var scope = new TestScope { Counter = LevelRules.MaxObjectIds - ObjectIdBudget.BulkRunReserve + 1 };

            Assert.IsTrue(ObjectIdBudget.TryReserve(scope, ObjectIdBudget.BulkRunReserve, "test"));

            scope.GetNextObjectId();
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("object id"));
            Assert.IsFalse(ObjectIdBudget.TryReserve(scope, ObjectIdBudget.BulkRunReserve, "test"));
        }

        // An ordinary level is nowhere near any of this, and the guard must cost it nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TestAnOrdinaryCounterReservesEverythingItIsAsked()
        {
            var scope = new TestScope { Counter = 5_000 };

            Assert.IsTrue(ObjectIdBudget.TryReserve(scope, 1, "test"));
            Assert.IsTrue(ObjectIdBudget.TryReserve(scope, ObjectIdBudget.BulkRunReserve, "test"));
        }
    }
}
