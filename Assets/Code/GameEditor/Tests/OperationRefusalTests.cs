using System.Collections.Generic;
using System.Text.RegularExpressions;
using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Beat;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.GameEditor.Tests
{
    // WasRefused is what LevelEditor.Execute reads to retract a refusal from the history: each case pins
    // that the refusing Redo wrote nothing, said so, and that Reset clears the flag for the next rental.
    public class OperationRefusalTests
    {
        private sealed class TestScope : IObjectScope, IObjectIdCounter
        {
            public int Counter = ObjectId.MinLevelValue;

            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
            public ObjectId GetNextObjectId() => new(Counter++);
            public long GetRemainingObjectIds() => LevelRules.RemainingObjectIds(Counter);
            public bool CanMintObjectIds(int count) => LevelRules.CanMintObjectIds(Counter, count);
        }

        private static RectObject AddObject(IObjectScope scope, int id, int parentId)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = parentId == 0 ? ObjectId.Null : new ObjectId(parentId),
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Parent_PastTheDepthCap_IsRefusedAndWritesNothing()
        {
            var scope = new TestScope();
            for (var id = 1; id <= LevelRules.MaxObjectDepth + 1; id++) AddObject(scope, id, id - 1);
            var loose = AddObject(scope, LevelRules.MaxObjectDepth + 100, 0);
            var level = new Level();
            var levelState = default(LevelState);

            var operation = new OpLevelObjectParent { TargetScope = scope, TargetCounter = scope };
            operation.Init(loose.ObjectId, new ObjectId(LevelRules.MaxObjectDepth + 1));

            LogAssert.Expect(LogType.Error, new Regex("deeper than"));
            operation.Redo(level, null, ref levelState);

            Assert.IsTrue(operation.WasRefused);
            Assert.AreEqual(ObjectId.Null, loose.ParentObjectId, "a refused reparent must not move the object");

            operation.Undo(level, null, ref levelState);
            Assert.AreEqual(ObjectId.Null, loose.ParentObjectId);

            operation.Reset();
            Assert.IsFalse(operation.WasRefused);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BeatAdd_Overlapping_IsRefusedAndWritesNothing()
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Game.Events.Beats.Add(new BeatSegment(FrameSpan.FromBounds(100, 300), 120f, 0f,
                LevelRules.DefaultBeatsPerBar, "test", new Color4Value()));
            var levelState = default(LevelState);

            var operation = new OpLevelBeatAdd();
            operation.Init(FrameSpan.FromBounds(200, 400));
            operation.Redo(level, null, ref levelState);

            Assert.IsTrue(operation.WasRefused);
            Assert.AreEqual(1, level.Game.Events.Beats.Count);

            operation.Reset();
            Assert.IsFalse(operation.WasRefused);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Delete_ATemplateRoot_IsRefusedAndUndoIsANoOp()
        {
            var template = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            var child = new RectObject { ObjectId = template.GetNextObjectId(), Name = "child" };
            template.Objects.Add(child.ObjectId, child);
            var level = new Level();
            var levelState = default(LevelState);

            var operation = new OpLevelDeleteObject { TargetScope = template, TargetCounter = template };
            operation.Init(ObjectId.PrefabRoot);

            LogAssert.Expect(LogType.Error, new Regex("root cannot be deleted"));
            operation.Redo(level, null, ref levelState);

            Assert.IsTrue(operation.WasRefused);
            Assert.AreEqual(1, template.Objects.Count);
            Assert.DoesNotThrow(() => operation.Undo(level, null, ref levelState),
                "nothing was cached, so Undo must not go looking for it");
            Assert.AreEqual(1, template.Objects.Count);

            operation.Reset();
            Assert.IsFalse(operation.WasRefused);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Create_WithAnExhaustedCounter_IsRefusedAndWritesNothing()
        {
            var scope = new TestScope { Counter = LevelRules.MaxObjectIds };
            scope.GetNextObjectId();
            var level = new Level();
            var levelState = default(LevelState);

            var operation = new OpLevelCreateRectObject { TargetScope = scope, TargetCounter = scope };
            operation.Init(FrameRules.MinFrame, ObjectId.Null);

            LogAssert.Expect(LogType.Error, new Regex("object id"));
            operation.Redo(level, null, ref levelState);

            Assert.IsTrue(operation.WasRefused);
            Assert.IsEmpty(scope.Objects);

            operation.Reset();
            Assert.IsFalse(operation.WasRefused);
        }
    }
}
