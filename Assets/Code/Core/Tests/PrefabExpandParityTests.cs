using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // TWO IMPLEMENTATIONS OF ONE THING, AND THIS IS WHAT KEEPS THEM ONE. A placement's copies are
    // written at edit time by BH.Core.Services.PrefabMaterializer, which MINTS their ids, and
    // rebuilt at load time by BH.SDK.Utils.PrefabVirtualizationUtils, which READS them back out of
    // placement.ObjectIds. They have to agree object for object, or a level looks different after a
    // save than it did before one - silently, because both halves are individually correct.
    //
    // They are not one function because they cannot be: the expander is SDK code (the SDK reads a
    // level on its own - an archive import, an Afterbeat export, a future server) and the SDK cannot
    // reference Core, while the materializer needs LevelState and a host id counter. So the
    // agreement is pinned by a test instead, and this is it.
    //
    // THE COMPARISON IS THE WHOLE Level, by the generated Equals, rather than a list of fields: the
    // failure this exists to catch is a field nobody thought to check.

    /// <summary> Load-time expansion produces exactly what edit-time materialization wrote. </summary>
    public class PrefabExpandParityTests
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

        // A template worth comparing: two levels of its own nesting, one root parented explicitly and
        // one left unset, so both halves of RemapParents are exercised.
        private static Prefab CreateTemplate(Level level, string name)
        {
            var template = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            template.Root.Name = name;

            var root = new ShapeObject
            {
                ObjectId = template.GetNextObjectId(),
                Name = name + "-root",
                Span = new FrameSpan(0, 10),
                Layer = 3,
            };
            template.Objects.Add(root.ObjectId, root);

            var child = new TextObject
            {
                ObjectId = template.GetNextObjectId(),
                Name = name + "-child",
                ParentObjectId = root.ObjectId,
                Span = new FrameSpan(2, 5),
                Layer = 1,
            };
            template.Objects.Add(child.ObjectId, child);

            var pinned = new RectObject
            {
                ObjectId = template.GetNextObjectId(),
                Name = name + "-pinned",
                ParentObjectId = ObjectId.PrefabRoot,
                Span = new FrameSpan(0, 10),
            };
            template.Objects.Add(pinned.ObjectId, pinned);

            level.Resources.Prefabs.Add(template.PrefabId, template);
            return template;
        }

        // Materialize -> thin -> expand, and the level must come out the way it went in.
        private static void AssertRoundTrips(Level level)
        {
            var materialized = level.Copy();

            var thin = PrefabVirtualizationUtils.Thin(level);
            Assert.Less(thin.Game.Objects.Count, materialized.Game.Objects.Count,
                "nothing was dropped, so this level never exercised the thing under test");

            var report = PrefabVirtualizationUtils.Expand(thin);

            Assert.IsTrue(report.IsEmpty, $"expansion reported {report}");
            Assert.IsTrue(materialized.Equals(thin),
                "the expanded level is not the level the materializer wrote");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Expand_ReproducesWhatTheMaterializerWrote()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level, "template");

            var placement = new PrefabObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                Name = "placement",
                Span = new FrameSpan(120, 240),
                PrefabId = template.PrefabId,
            };
            level.Game.Objects.Add(placement.ObjectId, placement);

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);

            AssertRoundTrips(level);
        }

        // Overrides are applied ONTO the copies, always last, and they are the half most likely to be
        // lost by a rebuild that otherwise looks right.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Expand_ReproducesWhatTheMaterializerWrote_WithPerInstanceOverrides()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level, "template");

            var placement = new PrefabObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                Name = "placement",
                Span = new FrameSpan(60, 120),
                PrefabId = template.PrefabId,
            };
            level.Game.Objects.Add(placement.ObjectId, placement);

            foreach (var inner in template.Objects.Values)
            {
                var key = new ModificationKey(inner.ObjectId, ModificationFields.Layer);
                placement.Modifications[key] = new Modification(key, 11);
            }

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);

            AssertRoundTrips(level);
        }

        // The path no corpus level exercises: a template holding a placement of another template.
        // It materializes FLAT into the outer template, so expanding the level placement is only
        // right if the outer template was rebuilt first.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Expand_ReproducesWhatTheMaterializerWrote_ForANestedTemplate()
        {
            var level = CreateLevel();
            var inner = CreateTemplate(level, "inner");

            var outer = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            outer.Root.Name = "outer";
            level.Resources.Prefabs.Add(outer.PrefabId, outer);

            var levelState = default(LevelState);
            var materializer = Materializer();

            var nested = new PrefabObject
            {
                ObjectId = outer.GetNextObjectId(),
                Name = "nested",
                Span = new FrameSpan(0, 10),
                PrefabId = inner.PrefabId,
            };
            outer.Objects.Add(nested.ObjectId, nested);
            materializer.MaterializePlacement(nested, outer, outer, level, false, ref levelState);

            var placement = new PrefabObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                Name = "level-placement",
                Span = new FrameSpan(30, 90),
                PrefabId = outer.PrefabId,
            };
            level.Game.Objects.Add(placement.ObjectId, placement);
            materializer.MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);

            AssertRoundTrips(level);
        }
    }
}
