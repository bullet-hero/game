using System.Text.RegularExpressions;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // A TEMPLATE THAT TRANSITIVELY PLACES ITSELF CAN BE MATERIALIZED BY NOBODY: the subtree has no
    // bottom, so Resync and the load-time expander both walk into their depth backstop and stop,
    // leaving a level that draws part of what it says it holds. WouldCreateCycle is what keeps that
    // edge out of the data, and it sat written but called from nowhere for long enough that the
    // comment naming its call site pointed at a view that no longer exists.
    //
    // This fixture pins both altitudes: the predicate itself, and the materializer's refusal - the
    // backstop that catches an edge arriving by paste or by import rather than by assignment.
    // GameEditor's OpLevelObjectPrefabId refusal is the third and is tested with the operations.
    public class PrefabCycleRefusalTests
    {
        private static PrefabMaterializer Materializer()
            => new(new LevelStateBuilder(null, null, null, null),
                ScriptableObject.CreateInstance<ResourceSettings>());

        // OUTER holds a placement of INNER, which is the ordinary legal arrangement. Every test
        // below asks what may be added ON TOP of it.
        private static Level BuildLevel(out Prefab outer, out Prefab inner)
        {
            var level = new Level();
            level.Settings.Fps = 60;
            level.Settings.FrameDuration = 600;

            inner = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            inner.Root.Name = "inner";
            level.Resources.Prefabs.Add(inner.PrefabId, inner);

            outer = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            outer.Root.Name = "outer";
            level.Resources.Prefabs.Add(outer.PrefabId, outer);

            var nested = new PrefabObject
            {
                ObjectId = outer.GetNextObjectId(),
                Name = "nested",
                Span = new FrameSpan(0, 10),
                PrefabId = inner.PrefabId,
            };
            outer.Objects.Add(nested.ObjectId, nested);

            return level;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WouldCreateCycle_IsFalseForALevelHostedPlacement()
        {
            var level = BuildLevel(out var outer, out _);

            Assert.IsFalse(PrefabMaterializer.WouldCreateCycle(null, outer.PrefabId, level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WouldCreateCycle_IsTrueForATemplatePlacingItself()
        {
            var level = BuildLevel(out var outer, out _);

            Assert.IsTrue(PrefabMaterializer.WouldCreateCycle(outer.PrefabId, outer.PrefabId, level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WouldCreateCycle_IsTrueThroughANestedTemplate()
        {
            var level = BuildLevel(out var outer, out var inner);

            // Putting OUTER inside INNER closes the loop that already runs outer -> inner.
            Assert.IsTrue(PrefabMaterializer.WouldCreateCycle(inner.PrefabId, outer.PrefabId, level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WouldCreateCycle_IsFalseForAnUnrelatedTemplate()
        {
            var level = BuildLevel(out _, out var inner);

            var third = new Prefab { PrefabId = PrefabId.NewGuid(), ObjectIdCounter = 1 };
            level.Resources.Prefabs.Add(third.PrefabId, third);

            Assert.IsFalse(PrefabMaterializer.WouldCreateCycle(inner.PrefabId, third.PrefabId, level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MaterializePlacement_RefusesACyclicPlacementAndWritesNothing()
        {
            var level = BuildLevel(out var outer, out var inner);
            var levelState = default(LevelState);

            // The edge a paste would copy: OUTER placed inside INNER, which outer already places.
            var cyclic = new PrefabObject
            {
                ObjectId = inner.GetNextObjectId(),
                Name = "cyclic",
                Span = new FrameSpan(0, 10),
                PrefabId = outer.PrefabId,
            };
            inner.Objects.Add(cyclic.ObjectId, cyclic);
            var countBefore = inner.Objects.Count;

            LogAssert.Expect(LogType.Error, new Regex("would make a template place itself"));
            Materializer().MaterializePlacement(cyclic, inner, inner, level, false, ref levelState);

            Assert.AreEqual(0, cyclic.ObjectIds.Count, "nothing may be materialized for a cyclic placement");
            Assert.AreEqual(countBefore, inner.Objects.Count, "the host template must be untouched");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MaterializePlacement_StillMaterializesTheLegalNesting()
        {
            var level = BuildLevel(out var outer, out var inner);
            var levelState = default(LevelState);

            inner.Objects.Add(new ObjectId(1), new RectObject
            {
                ObjectId = new ObjectId(1),
                Name = "inner-content",
                Span = new FrameSpan(0, 10),
            });
            inner.ObjectIdCounter = 2;

            PrefabObject nested = null;
            foreach (var obj in outer.Objects.Values)
                if (obj is PrefabObject placement)
                    nested = placement;

            Materializer().MaterializePlacement(nested, outer, outer, level, false, ref levelState);

            Assert.AreEqual(1, nested.ObjectIds.Count, "the legal nesting must still materialize");
        }
    }
}
