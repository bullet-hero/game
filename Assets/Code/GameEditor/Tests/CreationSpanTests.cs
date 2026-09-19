using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.Shared.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.GameEditor.Tests
{
    // WHERE A NEW OBJECT LANDS ON THE TIME AXIS, which is one decision with two answers: an object
    // that has a parent OBJECT spans it from edge to edge with both anchors ticked, and one that has
    // none keeps the old "SecondsExists from where the author is looking".
    //
    // Both halves fail quietly in the same direction - an object is created, it just is not where the
    // author meant. The playhead-based span put every object in a template in the MIDDLE of it, so
    // the first gesture after every single create was dragging both edges out; and the level half is
    // what keeps the layer search honest, since LayerMath answers "what is occupied over THESE
    // frames" and a whole-level window makes every new object climb one layer higher than the last.
    //
    // Driven against a scope that is not level.Game for CreationSeedTests' reason: every creation
    // skips its LevelState writes unless the pinned scope IS the level's own, so the model half runs
    // with no LevelState and no native collections behind it. A plain TestScope stands in for the
    // level wherever the point is the absence of a parent object, since a template always has one.
    public class CreationSpanTests
    {
        private const int TemplateDuration = 90;
        private const int Playhead = 45;

        private sealed class TestScope : IObjectScope, IObjectIdCounter
        {
            private int _counter = 100;

            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
            public ObjectId GetNextObjectId() => new(++_counter);
            public long GetRemainingObjectIds() => LevelRules.RemainingObjectIds(_counter);
            public bool CanMintObjectIds(int count) => LevelRules.CanMintObjectIds(_counter, count);
        }

        private static OperationPool MakePool()
        {
            var builder = new LevelStateBuilder(null, null, null, null);
            var materializer = new PrefabMaterializer(builder, null);
            return new OperationPool(ScriptableObject.CreateInstance<LevelEditorSettings>(),
                builder, materializer, new GameEditorSettings());
        }

        private static RectObject Create(OperationPool pool, IObjectScope scope, IObjectIdCounter counter,
            ObjectId parentId, int startFrame = Playhead)
        {
            var level = new Level();
            var levelState = default(LevelState);

            var operation = pool.Get<OpLevelCreateRectObject>();
            operation.TargetScope = scope;
            operation.TargetCounter = counter;
            operation.Init(startFrame, parentId);
            operation.Redo(level, null, ref levelState);

            return scope.Objects[operation.CreatedObjectId];
        }

        private static Prefab MakeTemplate() => new()
        {
            ObjectIdCounter = 100,
            Root = { Span = new FrameSpan(FrameRules.MinFrame, TemplateDuration) },
        };

        // The root is the parent of everything in a template even with the reference left unset, so
        // the playhead handed in is deliberately mid-template: it must not survive into the span.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_InsideATemplate_TakesTheWholeRootSpanAnchored()
        {
            using var pool = MakePool();
            var template = MakeTemplate();

            var obj = Create(pool, template, template, ObjectId.Null);

            Assert.AreEqual(FrameRules.MinFrame, obj.Span.StartFrame);
            Assert.AreEqual(TemplateDuration, obj.Span.FrameDuration);
            Assert.AreEqual(FrameAnchor.Start | FrameAnchor.End, obj.Span.Anchors);
        }

        // Lane zero is the root's own row in the Prefab timeline, and the root is a FIELD rather than
        // an entry in Objects - so a layer search that swept the dictionary alone reported it free
        // and stacked every new object on top of it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_InsideATemplate_DoesNotLandOnTheRootsLane()
        {
            using var pool = MakePool();
            var template = MakeTemplate();

            var first = Create(pool, template, template, ObjectId.Null);
            var second = Create(pool, template, template, ObjectId.Null);

            Assert.AreEqual(1, first.Layer);
            Assert.AreEqual(2, second.Layer, "and the next one stacks above it, not onto it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_UnderAChosenParent_SpansThatParentAnchored()
        {
            using var pool = MakePool();
            var template = MakeTemplate();
            var parent = new RectObject
            {
                ObjectId = new ObjectId(1),
                Span = new FrameSpan(20, 30),
            };
            template.Objects.Add(parent.ObjectId, parent);

            var obj = Create(pool, template, template, parent.ObjectId);

            Assert.AreEqual(20, obj.Span.StartFrame);
            Assert.AreEqual(30, obj.Span.FrameDuration);
            Assert.AreEqual(FrameAnchor.Start | FrameAnchor.End, obj.Span.Anchors);
        }

        // THE HALF THAT DID NOT CHANGE. A root object in a level is bounded by nothing - running past
        // the end of the level is legal - so there is no edge to follow and no length to inherit.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_WithNoParentObject_StillStartsAtThePlayhead()
        {
            using var pool = MakePool();
            var scope = new TestScope();

            var obj = Create(pool, scope, scope, ObjectId.Null);

            Assert.AreEqual(Playhead, obj.Span.StartFrame);
            Assert.AreEqual(FrameUtils.ToFrameCount(CreateObjectOperation<RectObject>.SecondsExists,
                new Level().Settings.Fps), obj.Span.FrameDuration);
            Assert.AreEqual(FrameAnchor.None, obj.Span.Anchors);
        }

        // A reserved parent id names no object (ObjectId.Camera is a viewport-relative parent, not
        // content), so it has no span to follow either - the same branch as no parent at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Redo_UnderTheCamera_StillStartsAtThePlayhead()
        {
            using var pool = MakePool();
            var scope = new TestScope();

            var obj = Create(pool, scope, scope, ObjectId.Camera);

            Assert.AreEqual(Playhead, obj.Span.StartFrame);
            Assert.AreEqual(FrameAnchor.None, obj.Span.Anchors);
        }
    }
}
