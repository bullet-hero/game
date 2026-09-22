using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using NUnit.Framework;
using UniRx;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // The degenerate counts are the whole reason this type exists rather than an inline loop: zero
    // operations must reach the undo buffer as nothing at all, and exactly one must reach it as
    // ITSELF, not wrapped - that is what keeps every ordinary single-selection inspector edit on
    // the same path it has always been on.
    public class GroupBuilderTests
    {
        // Parameterless by necessity - OperationPool's static constructor reflects over every
        // non-abstract LevelEditorOperation in the AppDomain and Activator.CreateInstances each one,
        // this fixture's stand-in included. Redo/Undo are no-ops, so LevelEditor.Execute runs
        // end to end without any Level content, LevelStateBuilder or PrefabMaterializer being
        // touched.
        private class TestOp : LevelEditorOperation
        {
            public override string OperationNameKey => "test_op_GroupBuilderTests";

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState) { }
            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState) { }
        }

        private sealed class Fixture
        {
            public readonly OperationPool Pool;
            public readonly LevelEditor Editor;
            public readonly GameData GameData;
            public readonly List<LevelEditorOperation> Applied = new();

            public Fixture()
            {
                var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
                var builder = new LevelStateBuilder(null, null, null, null);
                var materializer = new PrefabMaterializer(builder, null);

                Pool = new OperationPool(settings, builder, materializer, new GameEditorSettings());
                Editor = new LevelEditor(new OperationBuffer(Pool, new GameEditorSettings(), PlatformKind.Desktop), Pool);

                GameData = new GameData();
                GameData.SetLevel(new Level());

                Editor.AnyApplied.Subscribe(Applied.Add);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Commit_WithNoChildren_ExecutesNothing()
        {
            var f = new Fixture();

            using var group = f.Editor.BeginGroup(f.Pool, f.GameData);
            var committed = group.Commit();

            Assert.IsFalse(committed);
            Assert.AreEqual(0, f.Applied.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Commit_WithOneChild_ExecutesTheChildItself_NotAGroup()
        {
            var f = new Fixture();

            LevelEditorOperation only;
            using (var group = f.Editor.BeginGroup(f.Pool, f.GameData))
            {
                only = group.Add<TestOp>();
                Assert.IsTrue(group.Commit());
            }

            Assert.AreEqual(1, f.Applied.Count);
            Assert.AreSame(only, f.Applied[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Commit_WithTwoChildren_ExecutesOneGroupHoldingBoth()
        {
            var f = new Fixture();

            LevelEditorOperation first, second;
            using (var group = f.Editor.BeginGroup(f.Pool, f.GameData))
            {
                first = group.Add<TestOp>();
                second = group.Add<TestOp>();
                Assert.IsTrue(group.Commit());
            }

            Assert.AreEqual(1, f.Applied.Count, "one undo step, not two");
            var composite = f.Applied[0] as OpGroup;
            Assert.IsNotNull(composite);
            Assert.AreEqual(new[] { first, second }, composite.Children);
        }

        // A group nobody named borrows its first child's key, so the editor log and any future undo
        // history read as the edit that actually happened rather than as "op_level_group".
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Commit_WithoutNameKey_ForwardsTheFirstChildsKey()
        {
            var f = new Fixture();

            using (var group = f.Editor.BeginGroup(f.Pool, f.GameData))
            {
                group.Add<TestOp>();
                group.Add<TestOp>();
                group.Commit();
            }

            Assert.AreEqual("test_op_GroupBuilderTests", f.Applied[0].OperationNameKey);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Dispose_WithoutCommit_ReleasesEveryRentedOperation()
        {
            var f = new Fixture();

            LevelEditorOperation first, second;
            using (var group = f.Editor.BeginGroup(f.Pool, f.GameData))
            {
                first = group.Add<TestOp>();
                second = group.Add<TestOp>();
            }

            Assert.AreEqual(0, f.Applied.Count);
            Assert.That(new[] { f.Pool.Get<TestOp>(), f.Pool.Get<TestOp>() },
                Is.EquivalentTo(new[] { first, second }), "both came back from the pool");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Discard_ReleasesTheOperationAndKeepsItOutOfTheStep()
        {
            var f = new Fixture();

            LevelEditorOperation kept, dropped;
            using (var group = f.Editor.BeginGroup(f.Pool, f.GameData))
            {
                kept = group.Add<TestOp>();
                dropped = group.Add<TestOp>();
                group.Discard(dropped);

                Assert.AreEqual(1, group.Count);
                group.Commit();
            }

            Assert.AreSame(kept, f.Applied[0], "one survivor executes unwrapped");
            Assert.AreSame(dropped, f.Pool.Get<TestOp>(), "the discarded one came back from the pool");
        }

        // Every child has to be pinned, not just the group: each operation base reads
        // `TargetScope ?? level.Game` on ITSELF, and an unpinned child inside Prefab Mode would
        // silently edit a level object sharing the same scope-relative ObjectId.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Commit_PinsScopeAndCounterOnEveryChild()
        {
            var f = new Fixture();

            LevelEditorOperation first, second;
            using (var group = f.Editor.BeginGroup(f.Pool, f.GameData))
            {
                first = group.Add<TestOp>();
                second = group.Add<TestOp>();
                group.Commit();
            }

            foreach (var child in new[] { first, second })
            {
                Assert.AreSame(f.GameData.Level.Game, child.TargetScope);
                Assert.AreSame(f.GameData.Level.Settings, child.TargetCounter);
            }
        }
    }
}
