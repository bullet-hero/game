using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // THE ONE FAILURE MODE FLATTENING CAN INTRODUCE, AND IT IS SILENT AND DESTRUCTIVE.
    //
    // A template holding a nested placement materializes FLAT: the nested placement is copied into
    // the host as an ordinary entry that still happens to be PrefabObject-typed, and its own
    // ObjectIds table names ids in the TEMPLATE's scope rather than the host's.
    // PrefabMaterializer.FindPlacements skips such a copy for exactly one reason - its id appears as
    // a VALUE in the outer placement's ObjectIds. Flatten the outer placement without taking the copy
    // with it and that reason is gone: the copy reads as a genuine placement, and the next resync of
    // the inner template runs `hostScope.Objects[outerId] = refreshed` over template-scope ids that
    // in the level belong to entirely unrelated objects.
    //
    // Nothing throws and nothing is reported. That is why this fixture drives the real materializer
    // rather than asserting on the flatten's own output, which the SDK's PrefabFlattenUtilsTests
    // already covers.
    public class PrefabFlattenResyncTests
    {
        private static PrefabMaterializer Materializer()
            => new(new LevelStateBuilder(null, null, null, null),
                ScriptableObject.CreateInstance<ResourceSettings>());

        // Two templates: OUTER holds a placement of INNER, so a level placement of OUTER materializes
        // both the nested placement and inner's own object as flat entries.
        private static Level BuildLevel(out PrefabObject levelPlacement, out PrefabId innerId,
            out ObjectId bystanderId)
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;

            var inner = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            inner.Root.Name = "inner";
            inner.Objects.Add(new ObjectId(1), new RectObject
            {
                ObjectId = new ObjectId(1),
                Name = "inner-content",
                Span = new FrameSpan(0, 10),
            });
            inner.ObjectIdCounter = 2;
            level.Resources.Prefabs.Add(inner.PrefabId, inner);
            innerId = inner.PrefabId;

            var outer = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            outer.Root.Name = "outer";
            level.Resources.Prefabs.Add(outer.PrefabId, outer);

            var levelState = default(LevelState);
            var materializer = Materializer();

            // The nested placement, materialized INSIDE the outer template - which is what puts
            // inner's copy into outer.Objects as an ordinary entry.
            var nested = new PrefabObject
            {
                ObjectId = outer.GetNextObjectId(),
                Name = "nested",
                Span = new FrameSpan(0, 10),
                PrefabId = inner.PrefabId,
            };
            outer.Objects.Add(nested.ObjectId, nested);
            materializer.MaterializePlacement(nested, outer, outer, level, false, ref levelState);

            // A hand-placed object taking the very id the nested placement's remap table names. That
            // table is in the TEMPLATE's id space and ids are minted per scope, so a collision like
            // this is the ordinary case rather than a contrived one - the id is read off the table
            // rather than guessed, since which number it lands on is the counters' business.
            var collidingId = ObjectId.Null;
            foreach (var innerOuterId in nested.ObjectIds.Values)
                collidingId = innerOuterId;

            var bystander = new ShapeObject
            {
                ObjectId = collidingId,
                Name = "bystander",
                Span = new FrameSpan(0, 10),
            };
            level.Game.Objects.Add(bystander.ObjectId, bystander);
            level.Settings.ObjectIdCounter = collidingId.value + 1;
            bystanderId = bystander.ObjectId;

            levelPlacement = new PrefabObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                Name = "level-placement",
                Span = new FrameSpan(0, 10),
                PrefabId = outer.PrefabId,
            };
            level.Game.Objects.Add(levelPlacement.ObjectId, levelPlacement);
            materializer.MaterializePlacement(levelPlacement, level.Game, level.Settings, level, false,
                ref levelState);

            return level;
        }

        // The fixture is only worth anything if it actually reproduces the shape: a level-scope
        // PrefabObject copy whose remap table points at an id belonging to something else.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Fixture_MaterializesANestedPlacementCopyWithATemplateScopedRemapTable()
        {
            var level = BuildLevel(out var levelPlacement, out _, out var bystanderId);

            PrefabObject nestedCopy = null;
            foreach (var outerId in levelPlacement.ObjectIds.Values)
                if (level.Game.Objects[outerId] is PrefabObject found)
                    nestedCopy = found;

            Assert.IsNotNull(nestedCopy, "the whole scenario depends on this copy existing");
            CollectionAssert.Contains(nestedCopy.ObjectIds.Values, bystanderId,
                "and on its stale table naming an unrelated level object");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resync_AfterFlatteningTheWholeChain_TouchesNothing()
        {
            var level = BuildLevel(out var levelPlacement, out var innerId, out var bystanderId);
            var levelState = default(LevelState);

            var chain = new System.Collections.Generic.List<ObjectId>();
            PrefabFlattenUtils.CollectChain(level.Game, levelPlacement, chain);
            foreach (var id in chain)
                level.Game.Objects[id] = PrefabFlattenUtils.Flatten(level.Game.Objects[id]);

            var before = level.Copy();
            Materializer().Resync(innerId, level, ref levelState);

            Assert.IsTrue(before.Equals(level),
                "no placement is left anywhere, so a resync of any template must be a no-op");
            Assert.AreEqual("bystander", level.Game.Objects[bystanderId].Name);
            Assert.IsInstanceOf<ShapeObject>(level.Game.Objects[bystanderId]);
        }
    }
}