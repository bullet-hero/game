using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor.Agent;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.GameEditor.Tests
{
    // The composite's own contract, over fake steps: all-or-nothing on the first Redo, then an exact replay.
    public class OpAgentBatchTests
    {
        // Parameterless by necessity: OperationPool instantiates every LevelEditorOperation subclass.
        private class BatchTestOp : LevelEditorOperation
        {
            public List<string> Journal;
            public string Name;
            public bool Throws;
            public bool Refuses;
            public IObjectScope ScopeSeenAtRedo;

            public override string OperationNameKey => "test_op_OpAgentBatchTests";
            public override bool WasRefused => Refuses;

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
            {
                ScopeSeenAtRedo = TargetScope;
                if (Throws) throw new InvalidOperationException($"redo:{Name} threw");
                if (!Refuses) Journal.Add($"redo:{Name}");
            }

            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
                => Journal.Add($"undo:{Name}");

            public override void Reset()
            {
                Journal?.Add($"reset:{Name}");
                Journal = null;
                Name = null;
                Throws = false;
                Refuses = false;
                ScopeSeenAtRedo = null;
            }
        }

        private sealed class FakeStep : IAgentStep
        {
            private readonly OperationPool _pool;
            private readonly List<string> _journal;
            private readonly string[] _names;

            public bool Invalid;
            public bool ThrowInRedo;
            public bool RefuseInRedo;
            public bool ThrowInPrepare;
            public int AppliedCalls;
            public int AppliedChildCount;
            public string DefinesRef;

            public FakeStep(OperationPool pool, List<string> journal, params string[] names)
            {
                _pool = pool;
                _journal = journal;
                _names = names;
            }

            public string Verb => "fake";

            public bool TryPrepare(AgentStepContext ctx, Level level, LevelMeta meta, ref LevelState state,
                List<LevelEditorOperation> children, out string error)
            {
                error = null;
                foreach (var name in _names)
                {
                    var op = _pool.Get<BatchTestOp>();
                    op.Journal = _journal;
                    op.Name = name;
                    children.Add(op);
                }

                if (ThrowInPrepare) throw new InvalidOperationException("prepare threw");

                if (ThrowInRedo) ((BatchTestOp)children[0]).Throws = true;
                if (RefuseInRedo) ((BatchTestOp)children[0]).Refuses = true;

                if (!Invalid) return true;

                error = "target is missing";
                return false;
            }

            public void Applied(AgentStepContext ctx, IReadOnlyList<LevelEditorOperation> children)
            {
                AppliedCalls++;
                AppliedChildCount = children.Count;
                if (DefinesRef != null) ctx.TryDefineRef(DefinesRef, new ObjectId(7));
            }
        }

        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        private static OpAgentBatch NewBatch(OperationPool pool, out AgentStepContext context, string caption,
            params IAgentStep[] steps)
        {
            context = new AgentStepContext(pool);
            var batch = pool.Get<OpAgentBatch>();
            batch.Init(caption, pool, context, steps);
            return batch;
        }

        private static Level NewLevel()
        {
            var level = new Level();
            level.Settings.Fps = 60;
            return level;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_AppliesEveryStepInOrder_AndTellsEachStepItsOwnChildren()
        {
            using var pool = MakePool();
            var journal = new List<string>();
            var first = new FakeStep(pool, journal, "a", "b") { DefinesRef = "$x" };
            var second = new FakeStep(pool, journal, "c");
            var batch = NewBatch(pool, out var context, "caption", first, second);

            var state = default(LevelState);
            batch.Redo(NewLevel(), null, ref state);

            Assert.IsFalse(batch.WasRefused);
            Assert.AreEqual(new[] { "redo:a", "redo:b", "redo:c" }, journal.ToArray());
            Assert.AreEqual(3, batch.Children.Count);
            Assert.AreEqual((1, 2), (first.AppliedCalls, first.AppliedChildCount));
            Assert.AreEqual((1, 1), (second.AppliedCalls, second.AppliedChildCount));
            Assert.AreEqual(7, context.Created["$x"].value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_CopiesItsOwnScopeOntoEveryChildBeforeThatChildRuns()
        {
            using var pool = MakePool();
            var journal = new List<string>();
            var scope = new Prefab { PrefabId = PrefabId.NewGuid() };
            var batch = NewBatch(pool, out _, "c", new FakeStep(pool, journal, "a", "b"));
            batch.TargetScope = scope;
            batch.TargetCounter = scope;

            var state = default(LevelState);
            batch.Redo(NewLevel(), null, ref state);

            foreach (var child in batch.Children)
            {
                Assert.AreSame(scope, child.TargetScope);
                Assert.AreSame(scope, ((BatchTestOp)child).ScopeSeenAtRedo, "pinned before its own Redo");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_WhenAStepIsInvalid_UndoesInReverse_ReleasesEverythingRented_AndRefuses()
        {
            using var pool = MakePool();
            var journal = new List<string>();
            var good = new FakeStep(pool, journal, "a", "b");
            var bad = new FakeStep(pool, journal, "c", "d") { Invalid = true };
            var never = new FakeStep(pool, journal, "e");
            var batch = NewBatch(pool, out var context, "c", good, bad, never);

            var state = default(LevelState);
            batch.Redo(NewLevel(), null, ref state);

            Assert.IsTrue(batch.WasRefused);
            Assert.AreEqual(1, batch.FailureIndex);
            Assert.AreEqual("target is missing", batch.FailureReason);
            Assert.AreEqual((1, "target is missing"), (context.FailureIndex, context.FailureReason));
            Assert.AreEqual(0, batch.Children.Count, "cleared, or the pool releases them twice");
            Assert.AreEqual(new[]
            {
                "redo:a", "redo:b",
                "undo:b", "reset:b", "undo:a", "reset:a",
                "reset:c", "reset:d",
            }, journal.ToArray(), "reverse undo, then every rented operation released, rented-but-unrun included");
            Assert.AreEqual(0, never.AppliedCalls, "a step after the failure is never asked");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_WhenAChildIsRefused_RollsBackAndNamesTheStep()
        {
            using var pool = MakePool();
            var journal = new List<string>();
            var good = new FakeStep(pool, journal, "a");
            var refusing = new FakeStep(pool, journal, "b", "c") { RefuseInRedo = true };
            var batch = NewBatch(pool, out var context, "c", good, refusing);

            var state = default(LevelState);
            batch.Redo(NewLevel(), null, ref state);

            Assert.IsTrue(batch.WasRefused);
            Assert.AreEqual(1, batch.FailureIndex);
            StringAssert.Contains("fake", batch.FailureReason);
            Assert.AreEqual(1, context.FailureIndex);
            Assert.AreEqual(0, batch.Children.Count);
            Assert.AreEqual(new[] { "redo:a", "undo:a", "reset:a", "reset:b", "reset:c" }, journal.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_WhenAChildThrows_RollsBackThenRethrows()
        {
            using var pool = MakePool();
            var journal = new List<string>();
            var good = new FakeStep(pool, journal, "a");
            var throwing = new FakeStep(pool, journal, "b", "c") { ThrowInRedo = true };
            var batch = NewBatch(pool, out _, "c", good, throwing);

            var state = default(LevelState);
            var level = NewLevel();
            Assert.Throws<InvalidOperationException>(() => batch.Redo(level, null, ref state));

            Assert.AreEqual(0, batch.Children.Count);
            Assert.AreEqual(new[] { "redo:a", "undo:a", "reset:a", "reset:b", "reset:c" }, journal.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_WhenAStepThrowsWhilePreparing_ReleasesWhatItRentedAndRollsBack()
        {
            using var pool = MakePool();
            var journal = new List<string>();
            var good = new FakeStep(pool, journal, "a");
            var throwing = new FakeStep(pool, journal, "b") { ThrowInPrepare = true };
            var batch = NewBatch(pool, out _, "c", good, throwing);

            var state = default(LevelState);
            var level = NewLevel();
            Assert.Throws<InvalidOperationException>(() => batch.Redo(level, null, ref state));

            Assert.AreEqual(0, batch.Children.Count);
            Assert.AreEqual(new[] { "redo:a", "undo:a", "reset:a", "reset:b" }, journal.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UndoThenRedo_ReplaysTheSameChildren_InGroupOrder()
        {
            using var pool = MakePool();
            var journal = new List<string>();
            var batch = NewBatch(pool, out _, "c", new FakeStep(pool, journal, "a", "b"),
                new FakeStep(pool, journal, "c"));

            var state = default(LevelState);
            var level = NewLevel();
            batch.Redo(level, null, ref state);
            var children = new List<LevelEditorOperation>(batch.Children);
            journal.Clear();

            batch.Undo(level, null, ref state);
            batch.Redo(level, null, ref state);

            Assert.AreEqual(new[] { "undo:c", "undo:b", "undo:a", "redo:a", "redo:b", "redo:c" },
                journal.ToArray());
            CollectionAssert.AreEqual(children, batch.Children);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Reset_ClearsEverythingAndReleasesNothing()
        {
            using var pool = MakePool();
            var journal = new List<string>();
            var batch = NewBatch(pool, out _, "caption", new FakeStep(pool, journal, "a"));

            var state = default(LevelState);
            batch.Redo(NewLevel(), null, ref state);
            journal.Clear();

            batch.Reset();

            Assert.AreEqual(0, batch.Children.Count);
            Assert.IsNull(batch.OperationCaption);
            Assert.IsFalse(batch.WasRefused);
            Assert.AreEqual(-1, batch.FailureIndex);
            Assert.IsEmpty(journal, "OperationPool.Release returns the children, never Reset");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NameAndCaption_AreWhatTheHistoryShows()
        {
            using var pool = MakePool();
            var batch = NewBatch(pool, out _, "Chorus 1");

            Assert.AreEqual("op_group_ai-batch", batch.OperationNameKey);
            Assert.AreEqual("Chorus 1", batch.OperationCaption);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_OfARefusedBatch_LeavesNoHistory_AndTheContextKeepsTheFailure()
        {
            using var pool = MakePool();
            using var buffer = new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop);
            using var editor = new LevelEditor(buffer, pool);
            var journal = new List<string>();
            var batch = NewBatch(pool, out var context, "c", new FakeStep(pool, journal, "a"),
                new FakeStep(pool, journal, "b") { Invalid = true });

            var state = default(LevelState);
            var executed = editor.Execute(batch, NewLevel(), null, ref state);

            Assert.IsFalse(executed);
            Assert.AreSame(buffer.Graph.Root, buffer.Current, "the node was retracted");
            Assert.AreEqual(1, context.FailureIndex);
            Assert.AreEqual("target is missing", context.FailureReason);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_OfAThrowingBatch_LeavesNoHistory_AndRethrows()
        {
            using var pool = MakePool();
            using var buffer = new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop);
            using var editor = new LevelEditor(buffer, pool);
            var journal = new List<string>();
            var batch = NewBatch(pool, out _, "c", new FakeStep(pool, journal, "a") { ThrowInRedo = true });

            var state = default(LevelState);
            var level = NewLevel();
            LogAssert.Expect(LogType.Error, new Regex("threw"));
            Assert.Throws<InvalidOperationException>(() => editor.Execute(batch, level, null, ref state));

            Assert.AreSame(buffer.Graph.Root, buffer.Current);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_OfASucceedingBatch_IsOneNodeWithItsCaption_AndUndoRedoReplayIt()
        {
            using var pool = MakePool();
            using var buffer = new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop);
            using var editor = new LevelEditor(buffer, pool);
            var journal = new List<string>();
            var batch = NewBatch(pool, out _, "Chorus 1", new FakeStep(pool, journal, "a", "b"));

            var state = default(LevelState);
            var level = NewLevel();
            Assert.IsTrue(editor.Execute(batch, level, null, ref state));

            Assert.AreEqual("Chorus 1", buffer.Current.Caption);
            Assert.AreEqual("op_group_ai-batch", buffer.Current.NameKey);
            Assert.AreSame(buffer.Graph.Root, buffer.Current.Parent, "one node for the whole batch");

            editor.Undo(level, null, ref state);
            editor.Redo(level, null, ref state);

            Assert.AreEqual(new[] { "redo:a", "redo:b", "undo:b", "undo:a", "redo:a", "redo:b" },
                journal.ToArray());
        }
    }
}
