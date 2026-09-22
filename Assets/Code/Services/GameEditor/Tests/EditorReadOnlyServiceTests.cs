using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.Services.GameEditor.Services;
using NUnit.Framework;
using UniRx;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // Two things are being pinned, and the second is the one that matters. Nesting by COUNT means an
    // inner session ending must not unlock the editor while an outer one is still open. And a refused
    // Execute has to RELEASE the operation it was handed - every caller rents from the pool before
    // calling, so a plain early return leaks that instance for good.
    public class EditorReadOnlyServiceTests
    {
        // Parameterless by necessity - OperationPool's static constructor Activator.CreateInstances
        // every non-abstract LevelEditorOperation in the AppDomain, this one included. Same reason
        // GroupBuilderTests.TestOp is shaped this way.
        private class ReadOnlyTestOp : LevelEditorOperation
        {
            public override string OperationNameKey => "test_op_EditorReadOnlyServiceTests";

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState) { }
            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState) { }
        }

        private sealed class Fixture
        {
            public readonly OperationPool Pool;
            public readonly LevelEditor Editor;
            public readonly OperationBuffer Buffer;
            public readonly EditorReadOnlyService ReadOnly;
            public readonly List<bool> Transitions = new();

            public Level Level = new();
            public LevelMeta Meta = new();
            public LevelState State;

            public Fixture()
            {
                var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
                var builder = new LevelStateBuilder(null, null, null, null);
                var materializer = new PrefabMaterializer(builder, null);

                Pool = new OperationPool(settings, builder, materializer, new GameEditorSettings());
                Buffer = new OperationBuffer(Pool, new GameEditorSettings(), PlatformKind.Desktop);
                Editor = new LevelEditor(Buffer, Pool);
                ReadOnly = new EditorReadOnlyService(Editor);

                ReadOnly.Changed.Subscribe(Transitions.Add);
            }

            public void Execute(LevelEditorOperation operation) =>
                Editor.Execute(operation, Level, Meta, ref State);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enter_LocksTheEditor_AndExitUnlocksIt()
        {
            var fixture = new Fixture();

            Assert.IsFalse(fixture.ReadOnly.IsReadOnly);
            Assert.IsFalse(fixture.Editor.IsLocked);

            var session = fixture.ReadOnly.Enter();
            Assert.IsTrue(fixture.ReadOnly.IsReadOnly);
            Assert.IsTrue(fixture.Editor.IsLocked);

            session.Dispose();
            Assert.IsFalse(fixture.ReadOnly.IsReadOnly);
            Assert.IsFalse(fixture.Editor.IsLocked);

            Assert.That(fixture.Transitions, Is.EqualTo(new[] { true, false }),
                "one notification per real transition, never twice on the same value");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sessions_NestByCount()
        {
            var fixture = new Fixture();

            var outer = fixture.ReadOnly.Enter();
            var inner = fixture.ReadOnly.Enter();

            inner.Dispose();
            Assert.IsTrue(fixture.ReadOnly.IsReadOnly, "the outer session still holds it");
            Assert.IsTrue(fixture.Editor.IsLocked);

            outer.Dispose();
            Assert.IsFalse(fixture.ReadOnly.IsReadOnly);

            Assert.That(fixture.Transitions, Is.EqualTo(new[] { true, false }),
                "the inner session raised nothing of its own");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DisposingTheSameSessionTwice_DoesNotUnlockSomebodyElse()
        {
            var fixture = new Fixture();

            var first = fixture.ReadOnly.Enter();
            first.Dispose();

            var second = fixture.ReadOnly.Enter();
            first.Dispose();

            Assert.IsTrue(fixture.ReadOnly.IsReadOnly, "the second session is still open");
            second.Dispose();
            Assert.IsFalse(fixture.ReadOnly.IsReadOnly);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Execute_WhileLocked_RefusesAndReturnsTheOperationToThePool()
        {
            var fixture = new Fixture();

            using (fixture.ReadOnly.Enter())
            {
                var refused = fixture.Pool.Get<ReadOnlyTestOp>();
                fixture.Execute(refused);

                Assert.AreEqual(0, fixture.Buffer.UndoCount, "nothing reached the history");
                Assert.AreSame(refused, fixture.Pool.Get<ReadOnlyTestOp>(),
                    "the refused operation came back from the pool rather than leaking");
            }

            fixture.Execute(fixture.Pool.Get<ReadOnlyTestOp>());
            Assert.AreEqual(1, fixture.Buffer.UndoCount, "editing works again once the session ends");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void UndoAndRedo_AreRefusedWhileLocked()
        {
            var fixture = new Fixture();

            fixture.Execute(fixture.Pool.Get<ReadOnlyTestOp>());

            using (fixture.ReadOnly.Enter())
            {
                Assert.IsNull(fixture.Editor.Undo(fixture.Level, fixture.Meta, ref fixture.State));
                Assert.AreEqual(1, fixture.Buffer.UndoCount, "the pointer did not move either");
            }

            Assert.IsNotNull(fixture.Editor.Undo(fixture.Level, fixture.Meta, ref fixture.State));
            Assert.IsNotNull(fixture.Editor.Redo(fixture.Level, fixture.Meta, ref fixture.State));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Dispose_UnlocksTheEditor()
        {
            var fixture = new Fixture();

            fixture.ReadOnly.Enter();
            fixture.ReadOnly.Dispose();

            Assert.IsFalse(fixture.Editor.IsLocked,
                "a screen torn down mid-jump must not hand the next one a dead editor");
        }
    }
}
