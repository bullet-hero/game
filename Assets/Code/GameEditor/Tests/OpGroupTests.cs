using System;
using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.SDK.Models;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // Reverse-order Undo is a correctness requirement (the group's operations do not commute); most of this
    // pins it.
    public class OpGroupTests
    {
        // A journaling stand-in; it must stay constructible with no arguments: OperationPool's static
        // constructor instantiates every LevelEditorOperation in the AppDomain.
        private class TestOp : LevelEditorOperation
        {
            private List<string> _journal;
            private string _name;
            private bool _throws;
            private bool _refuses;

            public TestOp Init(List<string> journal, string name, bool throws = false, bool refuses = false)
            {
                _journal = journal;
                _name = name;
                _throws = throws;
                _refuses = refuses;
                return this;
            }

            public override string OperationNameKey => $"test_op_{_name}";
            public override bool WasRefused => _refuses;

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
            {
                if (_throws) throw new InvalidOperationException($"redo:{_name} threw");
                if (!_refuses) _journal.Add($"redo:{_name}");
            }
            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
                => _journal.Add($"undo:{_name}");
        }

        private static TestOp Op(List<string> journal, string name) => new TestOp().Init(journal, name);

        private static OpGroup Group(List<string> journal, string nameKey, params string[] children)
        {
            var group = new OpGroup();
            group.Init(nameKey);
            foreach (var child in children)
                group.Add(Op(journal, child));
            return group;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_AppliesChildrenInDeclaredOrder()
        {
            var journal = new List<string>();
            var group = Group(journal, "op_test", "a", "b", "c");

            var state = default(LevelState);
            group.Redo(null, null, ref state);

            Assert.AreEqual(new[] { "redo:a", "redo:b", "redo:c" }, journal.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_AppliesChildrenInReverseOrder()
        {
            var journal = new List<string>();
            var group = Group(journal, "op_test", "a", "b", "c");

            var state = default(LevelState);
            group.Undo(null, null, ref state);

            Assert.AreEqual(new[] { "undo:c", "undo:b", "undo:a" }, journal.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Nested_RedoUndo_RoundTrips()
        {
            var journal = new List<string>();

            var inner = Group(journal, "op_inner", "b", "c");
            var outer = new OpGroup();
            outer.Init("op_outer");
            outer.Add(Op(journal, "a"));
            outer.Add(inner);
            outer.Add(Op(journal, "d"));

            var state = default(LevelState);
            outer.Redo(null, null, ref state);
            outer.Undo(null, null, ref state);

            Assert.AreEqual(new[]
            {
                "redo:a", "redo:b", "redo:c", "redo:d",
                "undo:d", "undo:c", "undo:b", "undo:a",
            }, journal.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Reset_ClearsChildrenAndNameKey()
        {
            var journal = new List<string>();
            var group = Group(journal, "op_test", "a", "b");

            group.Reset();

            Assert.AreEqual(0, group.Count);
            Assert.AreEqual(0, group.Children.Count);
            Assert.AreEqual("op_level_group", group.OperationNameKey);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OperationNameKey_ForwardsWhatTheCallerPassed()
        {
            var group = new OpGroup();
            Assert.AreEqual("op_level_group", group.OperationNameKey); // never Init'ed - the fallback

            group.Init("op_level_object_move");
            Assert.AreEqual("op_level_object_move", group.OperationNameKey);
        }

        // Reset() must not touch the children themselves - OperationPool.Release is what returns
        // them, and it reads Children BEFORE the pool resets the group. A Reset that disposed or
        // released them here would double-release every one of them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Reset_LeavesTheChildrenThemselvesUsable()
        {
            var journal = new List<string>();
            var child = Op(journal, "a");

            var group = new OpGroup();
            group.Init("op_test");
            group.Add(child);
            group.Reset();

            var state = default(LevelState);
            child.Redo(null, null, ref state);

            Assert.AreEqual(new[] { "redo:a" }, journal.ToArray());
        }

        // Atomic over exceptions: whatever ran before the throw is undone in reverse, and the caller still
        // sees the exception - LevelEditor.Execute retracts the node on it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Redo_AChildThrowing_UndoesTheOnesBeforeIt_AndRethrows()
        {
            var journal = new List<string>();
            var group = new OpGroup();
            group.Init("op_test");
            group.Add(Op(journal, "a"));
            group.Add(Op(journal, "b"));
            group.Add(new TestOp().Init(journal, "c", throws: true));

            var state = default(LevelState);
            Assert.Throws<InvalidOperationException>(() => group.Redo(null, null, ref state));

            Assert.AreEqual(new[] { "redo:a", "redo:b", "undo:b", "undo:a" }, journal.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WasRefused_OnlyWhenEveryChildRefused()
        {
            var journal = new List<string>();

            var allRefused = new OpGroup();
            allRefused.Init("op_test");
            allRefused.Add(new TestOp().Init(journal, "a", refuses: true));
            allRefused.Add(new TestOp().Init(journal, "b", refuses: true));
            Assert.IsTrue(allRefused.WasRefused, "a group of refusals changed nothing");

            var mixed = new OpGroup();
            mixed.Init("op_test");
            mixed.Add(new TestOp().Init(journal, "a", refuses: true));
            mixed.Add(Op(journal, "b"));
            Assert.IsFalse(mixed.WasRefused, "one applied child is a change worth a history step");

            var empty = new OpGroup();
            empty.Init("op_test");
            Assert.IsTrue(empty.WasRefused);
        }
    }
}
