using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // THE OWNERSHIP TABLE, EXERCISED THROUGH THE EDIT-TIME HALF. PrefabRootUtils states which half
    // of Prefab.Root travels onto a placement and which half is the placement's own; this drives
    // that through MaterializePlacement and Resync, where PrefabExpandParityTests drives the same
    // rule through the load-time expander and compares the two.
    //
    // What makes it worth its own file rather than a case in the parity fixture: parity proves the
    // two halves AGREE, not that either is right. A rule both implement wrongly passes it.

    /// <summary> A placement is the materialization of its template's root. </summary>
    public class PrefabRootMaterializeTests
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

        private static Prefab CreateTemplate(Level level, string rootName)
        {
            var template = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            template.Root.Name = rootName;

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

        private static PrefabObject Place(Level level, Prefab template, int startFrame = 100)
        {
            var placement = new PrefabObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                PrefabId = template.PrefabId,
                Span = FrameSpan.FromBounds(startFrame, startFrame + 60),
                Layer = 3,
            };
            level.Game.Objects.Add(placement.ObjectId, placement);
            return placement;
        }

        // THE RESYNC CASES PLACE INSIDE ANOTHER TEMPLATE RATHER THAN AT LEVEL SCOPE, and that is a
        // fixture constraint rather than a statement about the feature: Resync writes LevelState for
        // a level-scope placement unconditionally, and a LevelState this fixture never built cannot
        // be written to. A nested placement takes the same ResyncPlacement with syncLevelState
        // false, so the rule under test - what ApplyRoot writes and what it leaves alone - is the
        // identical code path.
        private static PrefabObject PlaceInside(Level level, Prefab host, Prefab template, int startFrame)
        {
            var placement = new PrefabObject
            {
                ObjectId = host.GetNextObjectId(),
                PrefabId = template.PrefabId,
                Span = FrameSpan.FromBounds(startFrame, startFrame + 60),
                Layer = 3,
            };
            host.Objects.Add(placement.ObjectId, placement);
            return placement;
        }

        private static Prefab CreateHost(Level level)
        {
            var host = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            host.Root.Name = "host";
            level.Resources.Prefabs.Add(host.PrefabId, host);
            return host;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_WritesTheTemplateOwnedHalfOntoThePlacement()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level, "wave");
            template.Root.Positions.Add(new PosKey(new Vector2Value(3f, 4f), FrameRules.MinFrame));

            var placement = Place(level, template);
            placement.Name = "whatever the author typed here";

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);

            Assert.AreEqual("wave", placement.Name);
            Assert.AreEqual(1, placement.Positions.Count);
            Assert.AreNotSame(template.Root.Positions, placement.Positions,
                "copied, not aliased - an edit to one must not reach the other");
        }

        // WHERE the placement plays it owns; HOW LONG it plays the template does. The start is the
        // anchor every copy is offset by (PrefabMaterializer.ApplyPlacementFrameOffset), so writing
        // the root's over it would put the whole subtree somewhere else - while the length is the
        // template's own timeline and a placement has no second one. Active and Layer are the
        // placement's outright.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_TakesTheLengthAndLeavesTheStartActiveAndLayerAlone()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level, "wave");
            template.Root.Span = new FrameSpan(FrameRules.MinFrame, 50);
            template.Root.Layer = 9;
            template.Root.Active = false;

            var placement = Place(level, template);
            placement.Active = false;

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);

            Assert.AreEqual(100, placement.Span.StartFrame, "the placement's own start");
            Assert.AreEqual(50, placement.Span.FrameDuration, "the template's own length");
            Assert.AreEqual(3, placement.Layer);
            Assert.IsFalse(placement.Active, "the placement's own answer, not the root's");
        }

        // What the whole change exists for: editing the root in Prefab Mode reaches every placement
        // of that template, through the resync hook the editor already runs.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resync_MovesEveryPlacementOfTheTemplate()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level, "wave");
            var host = CreateHost(level);
            var materializer = Materializer();
            var levelState = default(LevelState);

            var first = PlaceInside(level, host, template, 100);
            var second = PlaceInside(level, host, template, 300);
            materializer.MaterializePlacement(first, host, host, level, false, ref levelState);
            materializer.MaterializePlacement(second, host, host, level, false, ref levelState);

            template.Root.Name = "renamed";
            template.Root.Positions.Add(new PosKey(new Vector2Value(1f, 2f), FrameRules.MinFrame));

            materializer.Resync(template.PrefabId, level, ref levelState);

            Assert.AreEqual("renamed", first.Name);
            Assert.AreEqual("renamed", second.Name);
            Assert.AreEqual(1, first.Positions.Count);
            Assert.AreEqual(1, second.Positions.Count);

            Assert.AreEqual(100, first.Span.StartFrame, "a resync moves no placement");
            Assert.AreEqual(300, second.Span.StartFrame);
        }

        // The other half of the same propagation, and the one the author asked for by name: the
        // template's length is Prefab.Root.Span's duration, so re-lengthening the template
        // re-lengthens every placement of it - through the exact same resync, with no per-placement
        // edit and no override to lose. Their STARTS stay where the author put them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resync_RelengthensEveryPlacementOfTheTemplate()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level, "wave");
            var host = CreateHost(level);
            var materializer = Materializer();
            var levelState = default(LevelState);

            var first = PlaceInside(level, host, template, 100);
            var second = PlaceInside(level, host, template, 300);
            materializer.MaterializePlacement(first, host, host, level, false, ref levelState);
            materializer.MaterializePlacement(second, host, host, level, false, ref levelState);

            PrefabRootUtils.SetTemplateLength(template, 240);
            materializer.Resync(template.PrefabId, level, ref levelState);

            Assert.AreEqual(240, first.Span.FrameDuration);
            Assert.AreEqual(240, second.Span.FrameDuration);
            Assert.AreEqual(100, first.Span.StartFrame, "and neither of them moved");
            Assert.AreEqual(300, second.Span.StartFrame);
        }

        // THE LINCHPIN. Every template-owned field is rewritten from the root on every resync, so a
        // placement keeps a value of its own ONLY through a Modification keyed to
        // ObjectId.PrefabRoot. Without that path a placement would snap back to the template the
        // next time anything in it changed - which is to say it would stop being movable at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resync_ARootKeyedOverrideSurvives()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level, "wave");
            var host = CreateHost(level);
            var materializer = Materializer();
            var levelState = default(LevelState);

            var diverged = PlaceInside(level, host, template, 100);
            var plain = PlaceInside(level, host, template, 300);
            materializer.MaterializePlacement(diverged, host, host, level, false, ref levelState);
            materializer.MaterializePlacement(plain, host, host, level, false, ref levelState);

            var key = new ModificationKey(ObjectId.PrefabRoot, ModificationFields.Name);
            diverged.Modifications[key] = new Modification(key, "this one only");

            template.Root.Name = "renamed";
            materializer.Resync(template.PrefabId, level, ref levelState);

            Assert.AreEqual("this one only", diverged.Name, "the override wins, being applied last");
            Assert.AreEqual("renamed", plain.Name, "and reaches nothing else");
        }

        // A template holding nothing but a root still materializes that much, and the guard that
        // returns early on an empty Objects must not be what stops it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_ATemplateOfNothingButARootStillWritesIt()
        {
            var level = CreateLevel();
            var template = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            template.Root.Name = "group";
            level.Resources.Prefabs.Add(template.PrefabId, template);

            var placement = Place(level, template);
            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);

            Assert.AreEqual("group", placement.Name);
            Assert.AreEqual(0, placement.ObjectIds.Count);
        }
    }
}
