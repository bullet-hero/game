using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UniRx;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.GameEditor.Tests
{
    // What each signal means: a fresh Execute raises AnyApplied alone, and BufferUpdated fires after the
    // operation ran. Prefab as TargetScope.

    public class LevelEditorSignalsTests
    {
        private const int StartFrame = 20;

        // Parameterless: OperationPool's static constructor instantiates every LevelEditorOperation.
        private class FailingOp : LevelEditorOperation
        {
            public bool Throws;
            public bool Refuses;

            public override string OperationNameKey => "test_op_LevelEditorSignalsTests";
            public override bool WasRefused => Refuses;

            public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
            {
                if (Throws) throw new InvalidOperationException("test failure");
            }

            public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
            {
            }

            public override void Reset()
            {
                Throws = false;
                Refuses = false;
            }
        }

        private static OperationPool MakePool()
        {
            var settings = ScriptableObject.CreateInstance<LevelEditorSettings>();
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, ScriptableObject.CreateInstance<ResourceSettings>());
            return new OperationPool(settings, builder, materializer, new GameEditorSettings());
        }

        private static Level BuildLevel(out Prefab scope, out RectObject obj)
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;

            scope = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            level.Resources.Prefabs.Add(scope.PrefabId, scope);

            obj = new RectObject
            {
                ObjectId = scope.GetNextObjectId(), Name = "moved", Span = new FrameSpan(StartFrame, 30),
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return level;
        }

        private static OpLevelObjectMove Move(OperationPool pool, Prefab scope, ObjectId objectId)
        {
            var operation = pool.Get<OpLevelObjectMove>();
            operation.TargetScope = scope;
            operation.TargetCounter = scope;
            operation.Init(objectId, 1, 0);
            return operation;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_RaisesAnyAppliedAlone_UndoAndRedoRaiseTheirOwn()
        {
            var level = BuildLevel(out var scope, out var obj);
            using var pool = MakePool();
            using var editor = new LevelEditor(
                new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop), pool);

            var undo = 0;
            var redo = 0;
            var any = 0;
            using var undoSub = editor.UndoApplied.Subscribe(_ => undo++);
            using var redoSub = editor.RedoApplied.Subscribe(_ => redo++);
            using var anySub = editor.AnyApplied.Subscribe(_ => any++);

            var levelState = default(LevelState);
            editor.Execute(Move(pool, scope, obj.ObjectId), level, null, ref levelState);
            Assert.AreEqual((0, 0, 1), (undo, redo, any), "a fresh edit is not a step through history");

            editor.Undo(level, null, ref levelState);
            Assert.AreEqual((1, 0, 2), (undo, redo, any));

            editor.Redo(level, null, ref levelState);
            Assert.AreEqual((1, 1, 3), (undo, redo, any));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BufferUpdated_SeesTheLevelAfterTheOperationRan()
        {
            var level = BuildLevel(out var scope, out var obj);
            using var pool = MakePool();
            using var buffer = new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop);
            using var editor = new LevelEditor(buffer, pool);

            var seen = new List<int>();
            using var sub = buffer.BufferUpdated.Subscribe(_ => seen.Add(obj.Span.StartFrame));

            var levelState = default(LevelState);
            editor.Execute(Move(pool, scope, obj.ObjectId), level, null, ref levelState);
            editor.Undo(level, null, ref levelState);
            editor.Redo(level, null, ref levelState);

            CollectionAssert.AreEqual(new[] { StartFrame + 1, StartFrame, StartFrame + 1 }, seen,
                "each notification reads the state its own step produced, once per step");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_AThrowingOperation_LeavesNoHistory_AndRethrows()
        {
            var level = BuildLevel(out var scope, out var obj);
            using var pool = MakePool();
            using var buffer = new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop);
            using var editor = new LevelEditor(buffer, pool);

            var levelState = default(LevelState);
            editor.Execute(Move(pool, scope, obj.ObjectId), level, null, ref levelState);
            var before = buffer.Graph.Current;

            var signals = 0;
            using var anySub = editor.AnyApplied.Subscribe(_ => signals++);
            using var bufferSub = buffer.BufferUpdated.Subscribe(_ => signals++);

            var failing = pool.Get<FailingOp>();
            failing.Throws = true;

            LogAssert.Expect(LogType.Error, new Regex("threw"));
            Assert.Throws<InvalidOperationException>(() => editor.Execute(failing, level, null, ref levelState));

            Assert.AreSame(before, buffer.Graph.Current);
            Assert.IsEmpty(before.Children, "the node recorded for the failed edit is gone");
            Assert.AreEqual(0, signals);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Execute_ARefusedOperation_ReturnsFalse_AndLeavesNoHistory()
        {
            var level = BuildLevel(out var scope, out var obj);
            using var pool = MakePool();
            using var buffer = new OperationBuffer(pool, new GameEditorSettings(), PlatformKind.Desktop);
            using var editor = new LevelEditor(buffer, pool);

            var levelState = default(LevelState);
            Assert.IsTrue(editor.Execute(Move(pool, scope, obj.ObjectId), level, null, ref levelState));
            var before = buffer.Graph.Current;

            var signals = 0;
            using var anySub = editor.AnyApplied.Subscribe(_ => signals++);
            using var bufferSub = buffer.BufferUpdated.Subscribe(_ => signals++);

            var refused = pool.Get<FailingOp>();
            refused.Refuses = true;

            Assert.IsFalse(editor.Execute(refused, level, null, ref levelState));
            Assert.AreSame(before, buffer.Graph.Current);
            Assert.IsEmpty(before.Children);
            Assert.AreEqual(0, signals);
            Assert.AreEqual(1, buffer.UndoCount, "the one real edit is still there");

            Assert.IsTrue(editor.Execute(Move(pool, scope, obj.ObjectId), level, null, ref levelState));
            Assert.AreEqual(2, signals, "an ordinary edit after it signals exactly as before");
        }
    }
}
