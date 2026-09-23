using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;
using UniRx;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // WHAT EACH SIGNAL MEANS, pinned after two of them lied. A fresh Execute used to raise
    // RedoApplied, so every edit played the undo/redo tick; and OperationBuffer.BufferUpdated fired
    // when the pointer moved, BEFORE the operation ran, so a listener reading the level saw it as it
    // was one edit ago. Driven against a Prefab as TargetScope so no LevelState is needed.

    public class LevelEditorSignalsTests
    {
        private const int StartFrame = 20;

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
    }
}
