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
    // The span's LENGTH is the exception in the other direction: it IS copied off the root, so it
    // is the one half of the span that has to be an override - ModificationFields.PlacementDuration,
    // recorded by OpLevelObjectSpan only when the written duration actually differs.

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

        // A PLACEMENT'S LENGTH IS ITS TEMPLATE'S BY DEFAULT AND ITS OWN ONCE IT DIVERGES. The write
        // goes through now, and what makes it survive the ApplyRoot of the next resync is the
        // override recorded beside it - keyed (PrefabRoot, PlacementDuration), the duration alone,
        // never the whole span. This used to be a refusal; Docs/Issues/PREFAB_ROOT_HISTORY.md
        // carries why it stopped being one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Span_OnAPlacement_RecordsItsLengthAsAnOverride()
        {
            var level = CreateLevel();
            var placement = Place(level, CreateTemplate(level));

            var operation = new OpLevelObjectSpan();
            operation.Init(placement.ObjectId, FrameSpan.FromBounds(100, 500));
            operation.Redo(level);

            Assert.AreEqual(400, placement.Span.FrameDuration, "the length was written");

            var key = new ModificationKey(ObjectId.PrefabRoot, ModificationFields.PlacementDuration);
            Assert.IsTrue(placement.Modifications.ContainsKey(key), "and recorded as an override");
            Assert.AreEqual(400L, placement.Modifications[key].Value);
            Assert.IsFalse(
                placement.Modifications.ContainsKey(new ModificationKey(ObjectId.PrefabRoot, ModificationFields.Span)),
                "the whole span is never overridden - the start stays the placement's own field");
        }

        // The mechanism the override exists for, end to end: a resync copies the template's length
        // back over the placement and the override puts the author's own back on top of it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Span_OnAPlacement_SurvivesTheNextResync()
        {
            // Driven on a NESTED placement - one living inside another template rather than in
            // level.Game - because that is the branch of Resync that writes no LevelState, and the
            // claim being made is about the model. What it pins is the ordering every trimmed
            // placement depends on: ApplyRoot copies the template's length back, ApplyModifications
            // runs after it and puts the author's own length on top.
            var level = CreateLevel();
            var template = CreateTemplate(level);

            var host = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 500 };
            host.Root.Name = "host";
            level.Resources.Prefabs.Add(host.PrefabId, host);

            var placement = new PrefabObject
            {
                ObjectId = host.GetNextObjectId(),
                PrefabId = template.PrefabId,
                Span = FrameSpan.FromBounds(100, 160),
            };
            host.Objects.Add(placement.ObjectId, placement);

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, host, host, level, false, ref levelState);

            var operation = new OpLevelObjectSpan { TargetScope = host };
            operation.Init(placement.ObjectId, FrameSpan.FromBounds(100, 130));
            operation.Redo(level);

            Materializer().Resync(template.PrefabId, level, ref levelState);

            Assert.AreEqual(30, placement.Span.FrameDuration);
        }

        // A MOVE RECORDS NOTHING, and that is what keeps the template's length propagating to every
        // placement nobody has trimmed: an override written by an ordinary move would freeze the
        // length at whatever it happened to be.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Span_MovingAPlacement_RecordsNoLengthOverride()
        {
            var level = CreateLevel();
            var placement = Place(level, CreateTemplate(level));
            var length = placement.Span.FrameDuration;

            var operation = new OpLevelObjectSpan();
            operation.Init(placement.ObjectId, new FrameSpan(200, length));
            operation.Redo(level);

            Assert.AreEqual(200, placement.Span.StartFrame);
            Assert.IsFalse(placement.Modifications.ContainsKey(
                new ModificationKey(ObjectId.PrefabRoot, ModificationFields.PlacementDuration)));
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
