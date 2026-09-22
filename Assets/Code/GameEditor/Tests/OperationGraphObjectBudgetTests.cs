using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // THE BUDGET THE NODE COUNT COULD NOT EXPRESS. OperationGraphTests covers eviction driven by
    // Capacity; every case here keeps the node count far below it and drives eviction off
    // LevelEditorOperation.RetainedObjects alone, because the failure this guards against is a
    // history reporting 3/512 while holding three copies of a fifty-thousand object level.
    //
    // The lag is asserted rather than worked around: LevelEditor.Execute calls Add before Redo, so
    // an operation's cache does not exist when its own node enters the graph and the budget can only
    // be enforced on the NEXT Add. A test that expected the budget to bite immediately would be
    // pinning a behaviour the graph cannot have.
    public class OperationGraphObjectBudgetTests
    {
        private const int NoNodeLimit = 4096;

        /// Zero is the "no ceiling" value, i.e. what a desktop's HistoryObjects resolves to.
        private const int NoObjectBudget = 0;

        // Parameterless by necessity - OperationPool's static constructor Activator.CreateInstances
        // every non-abstract LevelEditorOperation in the AppDomain, this one included. Same reason
        // OperationGraphTests.GraphTestOp is shaped this way. Weight is set after renting.
        private class WeighedTestOp : LevelEditorOperation
        {
            public int Weight;

            public override string OperationNameKey => "test_op_ObjectBudget";
            public override int RetainedObjects => Weight;

            public override void Reset() => Weight = 0;

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
            {
            }

            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
            {
            }
        }

        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        private static OperationNode Add(OperationGraph graph, OperationPool pool, int weight)
        {
            var operation = pool.Get<WeighedTestOp>();
            var node = graph.Add(operation);
            operation.Weight = weight;
            return node;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RetainedObjects_SumsEveryOperationInTheGraph()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, NoNodeLimit, NoObjectBudget);

            Assert.AreEqual(0, graph.RetainedObjects, "the root carries no operation");

            Add(graph, pool, 10);
            Add(graph, pool, 25);

            Assert.AreEqual(35, graph.RetainedObjects);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AGraphUnderItsNodeLimit_StillEvicts_WhenTheObjectBudgetIsExceeded()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, NoNodeLimit, 100);

            var first = Add(graph, pool, 60);
            graph.TryUndo(out _);

            // Off the line now, so this forks and leaves `first` abandoned - the cheapest thing to
            // lose, and the only thing eviction is allowed to take here.
            Add(graph, pool, 60);

            // Nothing has exceeded the budget yet at the moment of that Add (see the header), so it
            // takes one more edit for the graph to notice 120 against a budget of 100.
            Add(graph, pool, 1);

            Assert.IsFalse(graph.Contains(first), "the abandoned branch went to the object budget");
            Assert.AreEqual(1, graph.DroppedBranches);
            Assert.Less(graph.Count, 4, "the node limit was never the thing that bit");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void OneOperationHeavierThanTheWholeBudget_IsKept()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, NoNodeLimit, 100);

            var only = Add(graph, pool, 5000);
            Add(graph, pool, 1);

            // The live path is protected, so Trim finds nothing it may drop and stops. Refusing to
            // hold one edit the author just made would be a data loss dressed up as a budget.
            Assert.IsTrue(graph.Contains(only));
            Assert.AreEqual(0, graph.DroppedBranches);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void WeightlessOperations_NeverTriggerTheObjectBudget()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, NoNodeLimit, 1);

            for (var i = 0; i < 50; i++)
                Add(graph, pool, 0);

            Assert.AreEqual(51, graph.Count, "root plus fifty, nothing evicted");
            Assert.AreEqual(0, graph.DroppedBranches);
        }
    }
}
