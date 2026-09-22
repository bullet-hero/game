using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // The layout is a git graph, and what makes one readable is that a branch's whole vertical run
    // belongs to the branch: the line leaves its parent, runs down its own column, and only bends
    // back at the row where the fork actually is. These tests pin that shape - which lanes cross a
    // row, and which row emits the bend.
    //
    // Everything is driven against a real OperationGraph rather than a stand-in, for the reason the
    // Raw tests give about the real Level: the claim being made is about the tree, and a hand-written
    // fixture would let the claim stay true about the fixture alone.
    public class HistoryGraphLayoutTests
    {
        // Parameterless by necessity - OperationPool's static constructor Activator.CreateInstances
        // every non-abstract LevelEditorOperation in the AppDomain, this one included.
        private class LayoutTestOp : LevelEditorOperation
        {
            public override string OperationNameKey => "test_op_HistoryGraphLayoutTests";

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
            {
            }

            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
            {
            }
        }

        private sealed class Fixture
        {
            public readonly OperationPool Pool;
            public readonly OperationGraph Graph;
            public readonly List<HistoryRow> Rows = new();

            public Fixture(int capacity = 64)
            {
                var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
                var builder = new LevelStateBuilder(null, null, null, null);
                var materializer = new PrefabMaterializer(builder, null);

                Pool = new OperationPool(settings, builder, materializer, new GameEditorSettings());
                Graph = new OperationGraph(Pool, capacity, 0);
            }

            public OperationNode Add() => Graph.Add(Pool.Get<LayoutTestOp>());

            public int Build() => HistoryGraphLayout.Build(Graph, Rows);

            public HistoryRow Of(OperationNode node)
            {
                foreach (var row in Rows)
                    if (row.Node == node)
                        return row;
                return null;
            }

            public int IndexOf(OperationNode node) => Rows.FindIndex(row => row.Node == node);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rows_AreNewestFirst_AndEndOnTheRoot()
        {
            var fixture = new Fixture();
            var first = fixture.Add();
            var second = fixture.Add();

            fixture.Build();

            Assert.AreEqual(3, fixture.Rows.Count, "two operations plus the root");
            Assert.AreSame(second, fixture.Rows[0].Node);
            Assert.AreSame(first, fixture.Rows[1].Node);
            Assert.IsTrue(fixture.Rows[2].IsRoot);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AStraightLine_HasNoCurvesAndNoCrossings()
        {
            var fixture = new Fixture();
            fixture.Add();
            var middle = fixture.Add();
            fixture.Add();

            Assert.AreEqual(0, fixture.Build(), "one lane only");

            var row = fixture.Of(middle);
            Assert.IsTrue(row.HasLineUp, "something was applied on top of it");
            Assert.IsTrue(row.HasLineDown, "and it has a state below it");
            Assert.IsEmpty(row.StraightLanes, "nothing else crosses this row");
            Assert.IsEmpty(row.Curves);

            Assert.IsFalse(fixture.Rows[0].HasLineUp, "the newest row is the top of its line");
            Assert.IsFalse(fixture.Rows[fixture.Rows.Count - 1].HasLineDown, "the root has nothing below it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ABranch_CrossesTheRowsAboveItsForkAndBendsOnIt()
        {
            var fixture = new Fixture();
            var fork = fixture.Add();
            var mainMiddle = fixture.Add();
            var mainTip = fixture.Add();

            fixture.Graph.TryUndo(out _);
            fixture.Graph.TryUndo(out _);
            var branch = fixture.Add();

            Assert.AreEqual(1, fixture.Build(), "the branch took lane 1");

            // Newest first, so the branch tip is on top and the main line runs underneath it.
            Assert.AreSame(branch, fixture.Rows[0].Node);
            Assert.AreEqual(1, fixture.Rows[0].Lane);
            Assert.IsFalse(fixture.Rows[0].HasLineUp);
            Assert.IsTrue(fixture.Rows[0].HasLineDown, "its line runs down toward the fork");

            // The two main-line rows between the branch tip and the fork are crossed by lane 1.
            Assert.Contains(1, fixture.Of(mainTip).StraightLanes, "the branch crosses the main tip's row");
            Assert.Contains(1, fixture.Of(mainMiddle).StraightLanes);

            var forkRow = fixture.Of(fork);
            Assert.IsEmpty(forkRow.StraightLanes, "the branch has arrived, so it crosses nothing here");
            Assert.AreEqual(1, forkRow.Curves.Count, "and bends into the fork on this row");
            Assert.AreEqual(1, forkRow.Curves[0].FromLane);
            Assert.AreEqual(0, forkRow.Curves[0].ToLane);
            Assert.IsTrue(forkRow.HasLineUp, "the main line still continues above the fork too");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TwoBranchesOffOneNode_TakeTwoColumnsAndBothBendOnIt()
        {
            var fixture = new Fixture();
            var fork = fixture.Add();
            fixture.Add();

            fixture.Graph.TryUndo(out _);
            var second = fixture.Add();

            fixture.Graph.TryUndo(out _);
            var third = fixture.Add();

            Assert.AreEqual(2, fixture.Build());
            Assert.AreEqual(1, second.Lane);
            Assert.AreEqual(2, third.Lane);

            var forkRow = fixture.Of(fork);
            Assert.AreEqual(2, forkRow.Curves.Count, "both branches bend in on the row they left");
            Assert.IsTrue(forkRow.HasLineUp, "as does the original line, straight");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Lanes_AreNotCompacted()
        {
            var fixture = new Fixture();
            fixture.Add();

            // Three forks off the root's first node, so lanes 1, 2 and 3 are handed out.
            fixture.Graph.TryUndo(out _);
            var lane1 = fixture.Add();
            fixture.Graph.TryUndo(out _);
            fixture.Add();
            fixture.Graph.TryUndo(out _);
            var lane3 = fixture.Add();

            Assert.AreEqual(1, lane1.Lane);
            Assert.AreEqual(3, lane3.Lane);

            Assert.AreEqual(3, fixture.Build());
            Assert.AreEqual(3, fixture.Of(lane3).Lane,
                "the third branch draws in column 3 whether or not the ones before it are still there");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CurrentAndSaved_AreMarkedOnExactlyOneRowEach()
        {
            var fixture = new Fixture();
            var first = fixture.Add();
            fixture.Graph.ResetDirty();
            var second = fixture.Add();

            fixture.Build();

            Assert.IsTrue(fixture.Of(second).IsCurrent);
            Assert.IsFalse(fixture.Of(first).IsCurrent);
            Assert.IsTrue(fixture.Of(first).IsSaved);
            Assert.IsFalse(fixture.Of(second).IsSaved);

            fixture.Graph.TryUndo(out _);
            fixture.Build();

            Assert.IsTrue(fixture.Of(first).IsCurrent, "walking back moves the marker with it");
            Assert.IsTrue(fixture.Of(first).IsSaved, "and lands on the save point");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rebuilding_ReusesRowsAndShrinksWithTheGraph()
        {
            var fixture = new Fixture();
            for (var i = 0; i < 5; i++) fixture.Add();

            fixture.Build();
            var borrowed = fixture.Rows[0];
            Assert.AreEqual(6, fixture.Rows.Count);

            fixture.Graph.Clear();
            fixture.Build();

            Assert.AreEqual(1, fixture.Rows.Count, "only the fresh root is left");
            Assert.AreSame(borrowed, fixture.Rows[0], "the row object itself was reused");
            Assert.IsTrue(fixture.Rows[0].IsRoot);
            Assert.IsEmpty(fixture.Rows[0].StraightLanes, "and it was refilled rather than left stale");
        }
    }
}