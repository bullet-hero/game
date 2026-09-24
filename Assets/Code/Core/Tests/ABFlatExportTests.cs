using System.Linq;
using BH.Core.Services;
using BH.SDK.Interop.AfterBeat.Export;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The one thing about the Afterbeat export that the SDK's own tests structurally cannot check:
    // materialization lives HERE, in the Unity project, so inside the SDK a placement never owns any
    // objects and an export of one looks fine.
    //
    // What it looks like when it is wrong: the level exports its materialized copies as ordinary
    // objects AND the placement as a prefab_objects entry, Afterbeat expands the placement again on
    // load, and every prefab in the level draws twice - in the right place, at the right time, at
    // double opacity, which reads as an art mistake rather than as a converter bug.
    public class ABFlatExportTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Export_MaterializedAnimatedPlacement_WritesItsObjectsOnceAndNoPlacement()
        {
            var level = CreateLevelWithMaterializedPlacement(out var placement);

            // A moving placement is one Afterbeat cannot express, so it takes the flatten path.
            placement.Positions.Add(new PosKey(new Vector2Value(0f, 0f), FrameRules.MinFrame));
            placement.Positions.Add(new PosKey(new Vector2Value(4f, 4f), FrameRules.MinFrame + 10));

            var exported = ABLevelExporter.Export(level, null);

            Assert.IsEmpty(exported.Level.PrefabPlacements,
                "a placement is a reference; exporting it as well would expand the same content twice");

            var ids = exported.Level.Objects.Select(o => o.Id).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);

            // The copies the placement owns, plus the placement itself written as an EMPTY - it is
            // the transform they hang off, so dropping it would leave their parent naming nothing.
            // Not the template's own objects, which live in prefabs[] as a library.
            Assert.AreEqual(placement.ObjectIds.Count + 1, ids.Length);
            CollectionAssert.Contains(ids, placement.ObjectId.value.ToString());
            foreach (var outerId in placement.ObjectIds.Values)
                CollectionAssert.Contains(ids, outerId.value.ToString());

            CollectionAssert.Contains(exported.Report.Issues.Select(i => i.Code).ToArray(),
                "prefabs_flattened");
            CollectionAssert.Contains(exported.Report.Issues.Select(i => i.Code).ToArray(),
                "placement_flattened:animated");
        }

        // The other half: a static placement playing its whole template is exactly what Afterbeat's
        // own prefab_objects entry says, so it crosses as one - and then its materialized copies
        // must NOT cross as well, or Afterbeat expands the placement on load and draws it twice.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Export_MaterializedStaticPlacement_WritesThePlacementAndNoCopies()
        {
            var level = CreateLevelWithMaterializedPlacement(out var placement);

            var exported = ABLevelExporter.Export(level, null);

            var written = exported.Level.PrefabPlacements.Single();
            Assert.AreEqual(placement.ObjectId.value.ToString(), written.Id);
            Assert.AreEqual(exported.Level.Prefabs.Single().Id, written.PrefabId);
            Assert.IsEmpty(exported.Level.Objects,
                "neither the placement nor its copies are objects - Afterbeat rebuilds them from the placement");
        }

        // A placement nobody materialized owns nothing, so its content is genuinely missing from the
        // exported level rather than merely written somewhere else - which has to be said out loud.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Export_UnmaterializedPlacement_IsReported()
        {
            var level = CreateLevelWithTemplate(out var prefabId);
            var placement = new PrefabObject
            {
                ObjectId = new ObjectId(1),
                PrefabId = prefabId,
                Active = true,
            };
            level.Game.Objects.Add(placement.ObjectId, placement);

            var exported = ABLevelExporter.Export(level, null);

            // The placement's own empty still crosses; what is missing is everything it would have
            // owned, so the exported level holds that one object and nothing else.
            CollectionAssert.AreEquivalent(new[] { placement.ObjectId.value.ToString() },
                exported.Level.Objects.Select(o => o.Id).ToArray());
            CollectionAssert.Contains(exported.Report.Issues.Select(i => i.Code).ToArray(),
                "placement_not_materialized");
        }

        private static Level CreateLevelWithMaterializedPlacement(out PrefabObject placement)
        {
            var level = CreateLevelWithTemplate(out var prefabId);

            placement = new PrefabObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                PrefabId = prefabId,
                Active = true,
            };
            level.Game.Objects.Add(placement.ObjectId, placement);

            // Both nulls are reachable only through syncLevelState, which this test does not use:
            // the state is the runtime's copy of the level, and what is under test is the level.
            var materializer = new PrefabMaterializer(null, null);
            var levelState = default(LevelState);
            materializer.MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);

            Assert.IsNotEmpty(placement.ObjectIds, "the placement has to own something to export");
            return level;
        }

        private static Level CreateLevelWithTemplate(out PrefabId prefabId)
        {
            var level = new Level();

            var template = new Prefab { PrefabId = PrefabId.NewId() };
            template.Root.Name = "Template";
            var inner = new ShapeObject
            {
                ObjectId = template.GetNextObjectId(),
                ShapeId = ShapeId.Square.Fill,
                ColliderId = ShapeId.Square.Fill,
                Active = true,
                Name = "Inner",
            };
            template.Objects.Add(inner.ObjectId, inner);

            prefabId = template.PrefabId;
            level.Resources.Prefabs.Add(prefabId, template);
            return level;
        }
    }
}