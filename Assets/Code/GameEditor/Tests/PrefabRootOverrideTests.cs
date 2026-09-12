using System.Text.RegularExpressions;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.GameEditor.Tests
{
    // THE SECOND WAY AN EDIT BECOMES AN OVERRIDE, and the reason it had to exist at all. Since a
    // template owns its root, every template-owned field of a PLACEMENT is rewritten from
    // Prefab.Root on every materialize and every resync (PrefabRootUtils.ApplyRoot) - so dragging a
    // placement, scaling it or keyframing it must record a Modification keyed to
    // ObjectId.PrefabRoot or the next resync puts it straight back. That is not a feature on top of
    // the root; it is what keeps a placement movable.
    //
    // The narrowing is the other half: the span's START, Active and Layer remain the placement's own
    // authored fields, nothing copies them off the root, and an override on one of them would
    // restate what the author already said directly - and win, ApplyModifications running last.
    // The span's LENGTH is the exception in the other direction: it IS copied off the root and is
    // refused as an edit outright, so it never becomes an override either.

    /// <summary> Recording an override onto a placement's own template-owned half. </summary>
    public class PrefabRootOverrideTests
    {
        private static PrefabMaterializer Materializer()
            => new(new LevelStateBuilder(null, null, null, null),
                ScriptableObject.CreateInstance<ResourceSettings>());

        private static Level CreateLevel()
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;
            return level;
        }

        private static Prefab CreateTemplate(Level level)
        {
            var template = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            template.Root.Name = "wave";

            var inner = new ShapeObject
            {
                ObjectId = template.GetNextObjectId(),
                Name = "inner",
                ParentObjectId = ObjectId.PrefabRoot,
                Span = FrameSpan.FromBounds(FrameRules.MinFrame, FrameRules.MinFrame + 10),
            };
            template.Objects.Add(inner.ObjectId, inner);

            level.Resources.Prefabs.Add(template.PrefabId, template);
            return template;
        }

        private static PrefabObject Place(Level level, Prefab template)
        {
            var placement = new PrefabObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                PrefabId = template.PrefabId,
                Span = FrameSpan.FromBounds(100, 160),
            };
            level.Game.Objects.Add(placement.ObjectId, placement);

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);
            return placement;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Record_OnAPlacement_KeysTheTemplateRoot()
        {
            var level = CreateLevel();
            var placement = Place(level, CreateTemplate(level));

            ModificationRecorder.Record(level.Game, placement.ObjectId, ModificationFields.Name,
                "moved", out var owner, out var key, out _);

            Assert.AreSame(placement, owner, "a placement overrides itself - it IS the root's copy");
            Assert.AreEqual(ObjectId.PrefabRoot, key.ObjectId);
            Assert.AreEqual(ModificationFields.Name, key.Field);
            Assert.AreEqual(1, placement.Modifications.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Record_OnAPlacement_RecordsNothingForAPlacementOwnedField()
        {
            var level = CreateLevel();
            var placement = Place(level, CreateTemplate(level));

            ModificationRecorder.Record(level.Game, placement.ObjectId, ModificationFields.Layer,
                7, out var owner, out _, out _);

            Assert.IsNull(owner, "Layer is the placement's own and nothing copies the root's over it");
            Assert.AreEqual(0, placement.Modifications.Count);
        }

        // An EMPTY placement has no template and therefore no root to diverge from - its own fields
        // are simply its own, and nothing will ever rewrite them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Record_OnAnEmptyPlacement_RecordsNothing()
        {
            var level = CreateLevel();
            var placement = new PrefabObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                Span = FrameSpan.FromBounds(100, 160),
            };
            level.Game.Objects.Add(placement.ObjectId, placement);

            ModificationRecorder.Record(level.Game, placement.ObjectId, ModificationFields.Name,
                "x", out var owner, out _, out _);

            Assert.IsNull(owner);
            Assert.AreEqual(0, placement.Modifications.Count);
        }

        // THE ORDER BETWEEN THE TWO CASES IS NOT INTERCHANGEABLE. A materialized child is owned by
        // the placement that minted it, and the key names it by its template-inner id - not by
        // PrefabRoot, and not on itself even when the child is a placement of its own. An override
        // applies only within the prefab scope it lives in.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Record_OnAMaterializedChild_StillKeysItsOwner()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level);
            var placement = Place(level, template);

            var innerId = ObjectId.Null;
            var outerId = ObjectId.Null;
            foreach (var pair in placement.ObjectIds)
            {
                innerId = pair.Key;
                outerId = pair.Value;
            }

            ModificationRecorder.Record(level.Game, outerId, ModificationFields.Name,
                "child override", out var owner, out var key, out _);

            Assert.AreSame(placement, owner);
            Assert.AreEqual(innerId, key.ObjectId, "the template-inner id, never PrefabRoot");
        }

        // Revert is what an Undo runs, and it has to reach the same entry the record wrote.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Revert_DropsARootKeyedOverrideAgain()
        {
            var level = CreateLevel();
            var placement = Place(level, CreateTemplate(level));

            ModificationRecorder.Record(level.Game, placement.ObjectId, ModificationFields.Name,
                "moved", out var owner, out var key, out var previous);
            Assert.AreEqual(1, placement.Modifications.Count);

            ModificationRecorder.Revert(owner, key, previous);

            Assert.AreEqual(0, placement.Modifications.Count);
        }

        // A PLACEMENT HAS NO LENGTH OF ITS OWN, so the one operation that writes a span refuses
        // that half however it is reached - the timeline's resize gesture declines to build it at
        // all, but a shortcut and the command palette do not go through that. Only the length is
        // refused: the case below is the same edit with the length left alone, and it goes through.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Span_OnAPlacement_RefusesToChangeItsLength()
        {
            var level = CreateLevel();
            var placement = Place(level, CreateTemplate(level));
            var before = placement.Span;

            var operation = new OpLevelObjectSpan();
            operation.Init(placement.ObjectId, FrameSpan.FromBounds(100, 500));

            LogAssert.Expect(LogType.Error, new Regex("takes its length from its template"));
            operation.Redo(level);

            Assert.AreEqual(before, placement.Span, "nothing was written at all");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Span_OnAPlacement_StillMovesIt()
        {
            var level = CreateLevel();
            var placement = Place(level, CreateTemplate(level));
            var length = placement.Span.FrameDuration;

            var operation = new OpLevelObjectSpan();
            operation.Init(placement.ObjectId, placement.Span.WithStart(300));
            operation.Redo(level);

            Assert.AreEqual(300, placement.Span.StartFrame);
            Assert.AreEqual(length, placement.Span.FrameDuration);
        }
    }
}
