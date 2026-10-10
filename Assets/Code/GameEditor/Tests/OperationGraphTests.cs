using System.Collections.Generic;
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
    // Pinned: an abandoned branch SURVIVES, and the pointer and redo-follows-the-branch-you-left rules did
    // NOT change. The capacity tests are the ones to read twice.
    public class OperationGraphTests
    {
        // Every case is about the NODE budget, so the object budget is off (0 = no ceiling, what a desktop
        // resolves to).
        private const int NoObjectBudget = 0;

        // Parameterless by necessity - OperationPool's static constructor Activator.CreateInstances
        // every non-abstract LevelEditorOperation in the AppDomain, this one included. Same reason
        // OpGroupTests.TestOp and OperationPoolCompositeTests.PoolTestOp are shaped this way.
        private class GraphTestOp : LevelEditorOperation
        {
            public override string OperationNameKey => "test_op_OperationGraphTests";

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

        private static List<OperationNode> AddMany(OperationGraph graph, OperationPool pool, int count)
        {
            var added = new List<OperationNode>(count);
            for (var i = 0; i < count; i++) added.Add(graph.Add(pool.Get<GraphTestOp>()));
            return added;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_And_Redo_WalkTheSameLine()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var added = AddMany(graph, pool, 3);

            Assert.IsTrue(graph.CanUndo);
            Assert.IsFalse(graph.CanRedo, "nothing was undone yet");
            Assert.AreEqual(3, graph.UndoCount);

            Assert.IsTrue(graph.TryUndo(out var undone));
            Assert.AreSame(added[2].Operation, undone);
            Assert.AreSame(added[1], graph.Current);

            Assert.IsTrue(graph.TryRedo(out var redone));
            Assert.AreSame(added[2].Operation, redone);
            Assert.AreSame(added[2], graph.Current);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_AtTheRoot_Refuses()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            Assert.IsFalse(graph.CanUndo);
            Assert.IsFalse(graph.TryUndo(out var operation));
            Assert.IsNull(operation);
            Assert.AreSame(graph.Root, graph.Current);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddAfterUndo_KeepsTheAbandonedBranch()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var added = AddMany(graph, pool, 2);
            graph.TryUndo(out _);

            var abandonedTip = added[1];
            var fork = graph.Add(pool.Get<GraphTestOp>());

            // The whole point: the old tip is still a live node, still holds its operation, and is
            // still reachable - the redo stack would have released it into the pool by now.
            Assert.IsTrue(graph.Contains(abandonedTip), "the abandoned branch is still in the graph");
            Assert.IsNotNull(abandonedTip.Operation, "its operation was not released");
            Assert.AreEqual(2, added[0].Children.Count, "the fork has both branches under it");
            Assert.AreSame(fork, graph.Current);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_TakesTheBranchMostRecentlyLeft()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var first = AddMany(graph, pool, 1)[0];
            graph.TryUndo(out _);
            var second = graph.Add(pool.Get<GraphTestOp>());

            // Created last, so Redo takes it - the redo stack's own answer.
            graph.TryUndo(out _);
            graph.TryRedo(out _);
            Assert.AreSame(second, graph.Current);

            // Left last by a jump, so now Redo takes the other one instead.
            while (graph.TryStepToward(first, out _, out _))
            {
            }

            graph.TryUndo(out _);
            graph.TryRedo(out _);
            Assert.AreSame(first, graph.Current);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Lanes_AreAssignedOnceAndNeverReused()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var main = AddMany(graph, pool, 3);
            Assert.AreEqual(0, main[0].Lane, "the first chain is the main line");
            Assert.AreEqual(0, main[2].Lane);

            graph.TryUndo(out _);
            graph.TryUndo(out _);
            var branch = graph.Add(pool.Get<GraphTestOp>());
            var branchNext = graph.Add(pool.Get<GraphTestOp>());

            Assert.AreEqual(1, branch.Lane, "a fork takes the next lane");
            Assert.AreEqual(1, branchNext.Lane, "and its continuation stays in it");

            graph.TryUndo(out _);
            var second = graph.Add(pool.Get<GraphTestOp>());
            Assert.AreEqual(2, second.Lane, "lane 1 is not handed out twice");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void StepToward_WalksUpToTheForkAndBackDown()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var main = AddMany(graph, pool, 3);
            graph.TryUndo(out _);
            graph.TryUndo(out _);
            var branch = graph.Add(pool.Get<GraphTestOp>());

            // From the branch tip back to the main tip: up to the fork, then down the other side.
            var expected = graph.CountStepsTo(main[2]);
            Assert.AreEqual(3, expected, "one undo out of the branch, two redos back up the main line");

            var undos = 0;
            var redos = 0;
            while (graph.TryStepToward(main[2], out _, out var isUndo))
            {
                if (isUndo) undos++;
                else redos++;
            }

            Assert.AreSame(main[2], graph.Current);
            Assert.AreEqual(1, undos);
            Assert.AreEqual(2, redos);
            Assert.IsTrue(graph.Contains(branch), "the branch we came from is still there");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void StepToward_TheCurrentNode_DoesNothing()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var added = AddMany(graph, pool, 2);

            Assert.AreEqual(0, graph.CountStepsTo(added[1]));
            Assert.IsFalse(graph.TryStepToward(added[1], out _, out _));
            Assert.IsFalse(graph.TryStepToward(null, out _, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Trim_DropsAnAbandonedBranchBeforeAnythingReachable()
        {
            using var pool = MakePool();
            // Root + three nodes is the whole budget, so the fourth Add must evict exactly one.
            var graph = new OperationGraph(pool, 4, NoObjectBudget);

            var main = AddMany(graph, pool, 2);
            graph.TryUndo(out _);
            var abandoned = graph.Add(pool.Get<GraphTestOp>());

            // main[0] -> { main[1], abandoned }, current is `abandoned`. Root + 3 = at capacity.
            Assert.AreEqual(4, graph.Count);

            while (graph.TryStepToward(main[1], out _, out _))
            {
            }

            var extra = graph.Add(pool.Get<GraphTestOp>());

            Assert.IsFalse(graph.Contains(abandoned), "the abandoned branch went first");
            Assert.IsTrue(graph.Contains(main[1]), "the line we stand on survived");
            Assert.IsTrue(graph.Contains(extra));
            Assert.AreEqual(4, graph.Count);
            Assert.AreEqual(1, graph.DroppedBranches, "and the loss was counted rather than silent");
            Assert.IsFalse(graph.IsTruncated, "the root never had to move");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Trim_SlidesTheRootWhenNothingIsLoose()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 3, NoObjectBudget);

            var added = AddMany(graph, pool, 4);

            Assert.AreEqual(3, graph.Count, "the budget is respected");
            Assert.IsTrue(graph.IsTruncated, "the history no longer starts where the level was opened");
            Assert.IsFalse(graph.Contains(added[0]), "the oldest edit was forgotten");
            Assert.IsTrue(graph.Contains(added[3]));
            Assert.AreSame(added[3], graph.Current);
            Assert.IsNull(graph.Root.Operation, "a root carries no operation, whichever node it is");
            Assert.AreEqual(0, graph.Root.Lane, "sliding the root does not renumber lanes");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Trim_NeverBreaksTheLineTheAuthorStandsOn()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 6, NoObjectBudget);

            // Churn: a line, a fork off it, another line, another fork - well past the budget, so
            // every eviction path runs several times over.
            for (var round = 0; round < 8; round++)
            {
                AddMany(graph, pool, 3);
                graph.TryUndo(out _);
                graph.Add(pool.Get<GraphTestOp>());

                Assert.LessOrEqual(graph.Count, 6, "the budget holds through every round");

                // The one invariant nothing may break: whatever is left of the path is CONTIGUOUS
                // from where the author stands back to the root. A hole in it would make Ctrl+Z walk
                // into a node the graph no longer owns.
                var walked = 0;
                for (var node = graph.Current; node != graph.Root; node = node.Parent)
                {
                    Assert.IsNotNull(node.Parent, "the walk reached a detached node instead of the root");
                    Assert.IsNotNull(node.Operation, "a node on the live path lost its operation");
                    walked++;
                }

                Assert.AreEqual(graph.UndoCount, walked, "UndoCount agrees with the walk");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsDirty_FollowsThePositionRatherThanTheDepth()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            Assert.IsFalse(graph.IsDirty, "a fresh graph is at its save point");

            var added = AddMany(graph, pool, 2);
            Assert.IsTrue(graph.IsDirty);

            graph.ResetDirty();
            Assert.IsFalse(graph.IsDirty);

            // Undo then a DIFFERENT edit lands at the same depth as the save point and must still
            // read as dirty - the exact case a stack-depth comparison got wrong.
            graph.TryUndo(out _);
            Assert.IsTrue(graph.IsDirty);
            graph.Add(pool.Get<GraphTestOp>());
            Assert.IsTrue(graph.IsDirty, "same depth, different state");

            while (graph.TryStepToward(added[1], out _, out _))
            {
            }

            Assert.IsFalse(graph.IsDirty, "walking back to the save point is clean again");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsDirty_StaysTrueOnceTheSavePointIsEvicted()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 3, NoObjectBudget);

            AddMany(graph, pool, 1);
            graph.ResetDirty();

            AddMany(graph, pool, 4);

            Assert.IsNull(graph.SavedNode, "the save point is gone");
            Assert.IsTrue(graph.IsDirty, "and a state that can no longer be reached is never clean");
        }


        // THE CASE THE POLICY EXISTS FOR. Evicting the oldest loose LEAF - which this replaced - would
        // take only the branch's tip, leaving a stump that is still replayable and still drawn but no
        // longer reaches the state the author left it in. A branch is kept whole or dropped whole.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Trim_TakesAnAbandonedBranchWhole_NeverFromItsTip()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 5, NoObjectBudget);

            var main = AddMany(graph, pool, 2);
            graph.TryUndo(out _);
            var branchFirst = graph.Add(pool.Get<GraphTestOp>());
            var branchSecond = graph.Add(pool.Get<GraphTestOp>());

            Assert.AreEqual(5, graph.Count, "at capacity: root, two on the line, two on the branch");

            while (graph.TryStepToward(main[1], out _, out _))
            {
            }

            graph.Add(pool.Get<GraphTestOp>());

            Assert.IsFalse(graph.Contains(branchSecond), "the tip went");
            Assert.IsFalse(graph.Contains(branchFirst), "and so did the rest of the same branch");
            Assert.AreEqual(1, graph.DroppedBranches, "counted once - it was one branch, not two nodes");
        }

        // A SECOND ABANDONED BRANCH OFF THE SAME FORK must still be recognised as one after its
        // sibling has gone - which is why an abandoned branch is "off the live path with a parent ON
        // it" rather than "one of several children". A sibling count would stop matching here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Trim_StillRecognisesTheLastAbandonedBranchOffAFork()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 5, NoObjectBudget);

            var main = AddMany(graph, pool, 2);

            graph.TryUndo(out _);
            var first = graph.Add(pool.Get<GraphTestOp>());

            while (graph.TryStepToward(main[0], out _, out _))
            {
            }

            var second = graph.Add(pool.Get<GraphTestOp>());

            while (graph.TryStepToward(main[1], out _, out _))
            {
            }

            graph.Add(pool.Get<GraphTestOp>());
            graph.Add(pool.Get<GraphTestOp>());

            Assert.IsFalse(graph.Contains(first));
            Assert.IsFalse(graph.Contains(second), "the survivor was still recognised as a branch");
            Assert.AreEqual(2, graph.DroppedBranches, "both were counted");
        }

        // EVERY NODE LEFT IS REPLAYABLE FROM THE ROOT, whichever eviction path ran. This is the
        // invariant the whole feature rests on: a node the tab offers must be reachable by walking
        // operations, and a partially-deleted branch would be an offer the graph cannot honour.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Trim_NeverLeavesANodeThatCannotBeReplayed()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 7, NoObjectBudget);

            for (var round = 0; round < 12; round++)
            {
                AddMany(graph, pool, 2);
                graph.TryUndo(out _);
                graph.Add(pool.Get<GraphTestOp>());

                foreach (var node in graph.Nodes)
                {
                    Assert.IsTrue(graph.Contains(node),
                        "every surviving node still hangs off the live root");

                    if (node == graph.Root) continue;

                    Assert.IsNotNull(node.Operation,
                        "and carries the operation a jump would have to replay");
                    Assert.IsTrue(node.Parent.Children.Contains(node),
                        "its parent still owns it - a one-way link is a node nothing can find");
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_ReleasesEveryBranchIntoThePool()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);

            var main = AddMany(graph, pool, 1)[0];
            graph.TryUndo(out _);
            var branch = graph.Add(pool.Get<GraphTestOp>());

            var mainOperation = main.Operation;
            var branchOperation = branch.Operation;

            graph.Clear();

            Assert.AreEqual(1, graph.Count, "only the fresh root is left");
            Assert.AreSame(graph.Root, graph.Current);
            Assert.That(new[] { pool.Get<GraphTestOp>(), pool.Get<GraphTestOp>() },
                Is.EquivalentTo(new[] { mainOperation, branchOperation }),
                "both the line and the branch came back from the pool");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RetractLast_AfterAPlainAdd_RestoresTheParent()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);
            var added = AddMany(graph, pool, 2);

            graph.Add(pool.Get<GraphTestOp>());
            Assert.IsTrue(graph.TryRetractLast());

            Assert.AreSame(added[1], graph.Current);
            Assert.IsEmpty(added[1].Children);
            Assert.IsNull(added[1].PreferredChild);
            Assert.AreEqual(3, graph.Count, "root plus the two that stayed");
            Assert.IsFalse(graph.CanRedo);
        }

        // A FORKING Add took a new lane and stole PreferredChild from the branch the author had left; a
        // retraction gives both back, so the next fork gets the very lane the retracted one had.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RetractLast_AfterAForkingAdd_RestoresPreferredChildAndTheLane()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);
            var added = AddMany(graph, pool, 2);
            graph.TryUndo(out _);

            var retracted = graph.Add(pool.Get<GraphTestOp>());
            var retractedLane = retracted.Lane;
            Assert.IsTrue(graph.TryRetractLast());

            Assert.AreSame(added[0], graph.Current);
            Assert.AreSame(added[1], added[0].PreferredChild, "redo follows the branch it followed before");
            CollectionAssert.AreEqual(new[] { added[1] }, added[0].Children);

            var next = graph.Add(pool.Get<GraphTestOp>());
            Assert.AreEqual(retractedLane, next.Lane);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RetractLast_RefusesAnythingButTheChildlessLastAdd()
        {
            using var pool = MakePool();
            var graph = new OperationGraph(pool, 64, NoObjectBudget);
            Assert.IsFalse(graph.TryRetractLast(), "nothing was added yet");

            var added = AddMany(graph, pool, 2);
            graph.TryUndo(out _);
            Assert.IsFalse(graph.TryRetractLast(), "Current is no longer the last added node");
            Assert.AreSame(added[0], graph.Current);

            graph.TryRedo(out _);
            Assert.IsFalse(graph.TryRetractLast(), "a step back onto it is not the Add itself");

            Assert.IsTrue(graph.Add(pool.Get<GraphTestOp>()) != null);
            Assert.IsTrue(graph.TryRetractLast());
            Assert.IsFalse(graph.TryRetractLast(), "one Add retracts once");
            Assert.AreSame(added[1], graph.Current);
        }
    }
}