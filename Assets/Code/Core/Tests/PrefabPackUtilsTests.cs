using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Packing is the inverse of PrefabFlattenUtils/PrefabMaterializer, and like ObjectSubtreeUtils
    // it is pure dictionary arithmetic on purpose - no Level, no LevelState, no Unity types - so the
    // whole "what does a selection become as a template" question is answered here rather than only
    // through a running editor.
    public class PrefabPackUtilsTests
    {
        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static RectObject AddObject(TestScope scope, int id, int parentId = 0,
            int startFrame = 0, int frameDuration = 10, int layer = 0,
            FrameAnchor anchors = FrameAnchor.None)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Span = new FrameSpan(startFrame, frameDuration, anchors),
                Layer = layer,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        // A SHAPE WHERE THE TEST IS NOT ABOUT PROMOTION. A selection whose single root is a plain
        // RectObject makes that node the template's ROOT (Pack's own header), so it stops being an
        // entry in Objects - which is right, and would quietly make every test below about that one
        // path instead of the one it names. A ShapeObject cannot be promoted (Prefab.Root is a
        // RectObject and a shape carries six fields more), so it is what an ordinary pack is
        // exercised through.
        private static ShapeObject AddShape(TestScope scope, int id, int parentId = 0,
            int startFrame = 0, int frameDuration = 10, int layer = 0,
            FrameAnchor anchors = FrameAnchor.None)
        {
            var obj = new ShapeObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Span = new FrameSpan(startFrame, frameDuration, anchors),
                Layer = layer,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        private static PrefabObject AddPlacement(TestScope scope, int id, int parentId = 0,
            int startFrame = 0, int frameDuration = 10)
        {
            var placement = new PrefabObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Span = new FrameSpan(startFrame, frameDuration),
                PrefabId = PrefabId.NewGuid(),
            };
            scope.Objects.Add(placement.ObjectId, placement);
            return placement;
        }

        private static RectObject FindByName(Prefab prefab, string name)
        {
            foreach (var obj in prefab.Objects.Values)
                if (obj.Name == name)
                    return obj;
            return null;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_TakesWholeSubtree()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);
            AddObject(scope, 3, parentId: 2);
            AddObject(scope, 4); // unrelated, must not come along

            var collected = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            CollectionAssert.AreEquivalent(
                new[] { new ObjectId(1), new ObjectId(2), new ObjectId(3) }, collected.Keys);
        }

        // The one place packing and copying disagree: a paste re-materializes a copied placement
        // from its template, so ObjectSubtreeUtils.Collect drops the materialized copies. A pack
        // keeps them, because a template stores its nested placements ALREADY materialized (see
        // Prefab.Objects' own comment) - leaving them out would write a template whose nested
        // placement owns nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_TakesMaterializedCopiesOfANestedPlacement()
        {
            var scope = new TestScope();
            var placement = AddPlacement(scope, 1);
            var copy = AddObject(scope, 2, parentId: 1);
            placement.ObjectIds[new ObjectId(50)] = copy.ObjectId;

            var collected = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            CollectionAssert.AreEquivalent(new[] { new ObjectId(1), new ObjectId(2) }, collected.Keys);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_CopiesRatherThanAliases()
        {
            var scope = new TestScope();
            var original = AddObject(scope, 1);

            var collected = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });
            collected[new ObjectId(1)].Layer = 42;

            Assert.AreNotSame(original, collected[new ObjectId(1)]);
            Assert.AreEqual(0, original.Layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_MintsIdsFromTheTemplatesOwnCounter()
        {
            var scope = new TestScope();
            AddShape(scope, 7);
            AddObject(scope, 9, parentId: 7);
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(7) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            Assert.AreEqual(2, prefab.Objects.Count);
            foreach (var pair in prefab.Objects)
            {
                Assert.AreEqual(pair.Key, pair.Value.ObjectId);
                Assert.GreaterOrEqual(pair.Key.value, ObjectId.MinLevelValue);
            }

            Assert.AreEqual(ObjectId.MinLevelValue + 2, prefab.ObjectIdCounter);
        }

        // Null and PrefabRoot are equivalent to the materializer, but the picker can only SAY
        // PrefabRoot - so a packed root says it explicitly rather than relying on the fallback.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_RootsParentToThePrefabRoot()
        {
            var scope = new TestScope();
            AddShape(scope, 1).Name = "root";
            AddObject(scope, 2, parentId: 1).Name = "child";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            Assert.AreEqual(ObjectId.PrefabRoot, FindByName(prefab, "root").ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_RemapsInnerParents()
        {
            var scope = new TestScope();
            AddShape(scope, 1).Name = "root";
            AddObject(scope, 2, parentId: 1).Name = "child";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            var root = FindByName(prefab, "root");
            var child = FindByName(prefab, "child");
            Assert.AreEqual(root.ObjectId, child.ParentObjectId);
        }

        // A template's objects are stored LOCAL to its own timeline (0 = the template's start), and
        // the materializer adds the placement's start back on - so the placement created alongside
        // this template starts at the frame reported here, and the level looks unchanged.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_NormalizesRootSpansAndReportsTheOffset()
        {
            var scope = new TestScope();
            AddObject(scope, 1, startFrame: 300, frameDuration: 60).Name = "early";
            AddObject(scope, 2, startFrame: 380, frameDuration: 20).Name = "late";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1), new ObjectId(2) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out var startFrame, out _);

            Assert.AreEqual(300, startFrame);

            // A packed template is rebased onto its OWN timeline, which starts where every timeline
            // starts - the offsets between its objects are what has to survive, not their numbers.
            Assert.AreEqual(FrameRules.MinFrame, FindByName(prefab, "early").Span.StartFrame);
            Assert.AreEqual(FrameRules.MinFrame + 80, FindByName(prefab, "late").Span.StartFrame);
            Assert.AreEqual(60, FindByName(prefab, "early").Span.FrameDuration);
        }

        // A span is ABSOLUTE, so a child moves onto the template's timeline exactly as its root
        // does - PrefabMaterializer.ApplyPlacementFrameOffset puts the placement's start back onto
        // every copy it writes, and a child left where it was comes back out (startFrame - MinFrame)
        // frames late, outside the very parent it is fitted against.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_MovesChildSpansWithTheirRoot()
        {
            var scope = new TestScope();
            AddShape(scope, 1, startFrame: 300, frameDuration: 60).Name = "root";
            AddObject(scope, 2, parentId: 1, startFrame: 310, frameDuration: 10).Name = "child";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out var startFrame, out _);

            Assert.AreEqual(300, startFrame);
            Assert.AreEqual(FrameRules.MinFrame, FindByName(prefab, "root").Span.StartFrame);
            Assert.AreEqual(FrameRules.MinFrame + 10, FindByName(prefab, "child").Span.StartFrame);
            Assert.AreEqual(10, FindByName(prefab, "child").Span.FrameDuration);
        }

        // The whole contract in one assertion: what a placement at the reported start frame
        // materializes back is what was packed, frame for frame, at every depth.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_RoundTripsEverySpanThroughThePlacementOffset()
        {
            var scope = new TestScope();
            AddShape(scope, 1, startFrame: 300, frameDuration: 60).Name = "root";
            AddObject(scope, 2, parentId: 1, startFrame: 310, frameDuration: 10).Name = "child";
            AddObject(scope, 3, parentId: 2, startFrame: 312, frameDuration: 4).Name = "grandchild";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out var startFrame, out _);
            var placementSpan = new FrameSpan(startFrame, prefab.Root.Span.FrameDuration);

            foreach (var name in new[] { "root", "child", "grandchild" })
            {
                var local = FindByName(prefab, name).Span;
                Assert.AreEqual(scope.Objects[FindSourceId(scope, name)].Span.StartFrame,
                    placementSpan.ToGlobalFrame(local.StartFrame),
                    $"'{name}' does not materialize back onto the frame it was packed from");
            }
        }

        private static ObjectId FindSourceId(TestScope scope, string name)
        {
            foreach (var pair in scope.Objects)
                if (pair.Value.Name == name)
                    return pair.Key;
            return ObjectId.Null;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_FrameDurationCoversEveryRoot()
        {
            var scope = new TestScope();
            AddObject(scope, 1, startFrame: 100, frameDuration: 50);
            AddObject(scope, 2, startFrame: 120, frameDuration: 200);
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1), new ObjectId(2) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            // [100, 320) normalized to [0, 220).
            Assert.AreEqual(220, prefab.Root.Span.FrameDuration);
        }

        // An anchor means "this edge follows the parent's", and a packed root's parent is now the
        // placement rather than whatever it was anchored against - keeping the flag would state an
        // intent the author never expressed about the new parent.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_ClearsAnchorsOnRootsOnly()
        {
            var scope = new TestScope();
            AddShape(scope, 1, anchors: FrameAnchor.Start | FrameAnchor.End).Name = "root";
            AddObject(scope, 2, parentId: 1, anchors: FrameAnchor.Start).Name = "child";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            Assert.AreEqual(FrameAnchor.None, FindByName(prefab, "root").Span.Anchors);
            Assert.AreEqual(FrameAnchor.Start, FindByName(prefab, "child").Span.Anchors);
        }

        // The table's KEYS are ids in the nested template's own scope and mean the same thing
        // wherever the placement lives; its VALUES name objects in the scope around it, which is
        // exactly what packing renames.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_RemapsANestedPlacementsObjectIds()
        {
            var scope = new TestScope();
            var placement = AddPlacement(scope, 1);
            placement.Name = "placement";
            AddObject(scope, 2, parentId: 1).Name = "copy";
            placement.ObjectIds[new ObjectId(50)] = new ObjectId(2);
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            var packedPlacement = (PrefabObject)FindByName(prefab, "placement");
            var packedCopy = FindByName(prefab, "copy");
            Assert.AreEqual(1, packedPlacement.ObjectIds.Count);
            Assert.AreEqual(packedCopy.ObjectId, packedPlacement.ObjectIds[new ObjectId(50)]);
        }

        // Modifications are keyed by the nested TEMPLATE's inner id, so they survive packing
        // untouched - the same property that lets them survive every re-materialization.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_KeepsANestedPlacementsModifications()
        {
            var scope = new TestScope();
            var placement = AddPlacement(scope, 1);
            placement.Name = "placement";
            var key = new ModificationKey(new ObjectId(50), ModificationFields.Layer);
            placement.Modifications[key] = new Modification(key, 7L);
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            var packedPlacement = (PrefabObject)FindByName(prefab, "placement");
            Assert.AreEqual(1, packedPlacement.Modifications.Count);
            Assert.AreEqual(7L, packedPlacement.Modifications[key].Value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_RebasesRootLayersOntoTheTemplateRoot()
        {
            var scope = new TestScope();
            AddShape(scope, 1, layer: 5).Name = "root";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out var layer);

            // LAYERS ARE REBASED LIKE SPANS ARE, onto the template's own root - which OCCUPIES layer
            // zero, so the lowest packed root lands one above it and the rest of the offset goes to
            // the placement. The draw order is preserved by the sum, exactly as before: the placement
            // is created on the layer reported back, and an effective layer is the sum of the chain.
            Assert.AreEqual(1, FindByName(prefab, "root").Layer, "relative to the root, not to the level");
            Assert.AreEqual(4, layer, "and the rest of what it used to be goes to the placement");
        }

        // The invariant the rebase has to keep, stated on a selection where it can actually break:
        // two roots on different layers keep the distance between them, and each one's own draw
        // order comes back as placement + copy.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_KeepsEveryRootsEffectiveLayer()
        {
            var scope = new TestScope();
            AddShape(scope, 1, layer: 5).Name = "low";
            AddShape(scope, 2, layer: 9).Name = "high";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1), new ObjectId(2) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out var layer);

            Assert.AreEqual(4, layer);
            Assert.AreEqual(1, FindByName(prefab, "low").Layer, "the lowest root sits above the template root");
            Assert.AreEqual(5, layer + FindByName(prefab, "low").Layer, "low draws where it did");
            Assert.AreEqual(9, layer + FindByName(prefab, "high").Layer, "and so does high");
        }

        // A CHILD IS NOT REBASED, for the reason a layer is parent-relative at all: its Layer is
        // already a distance from its own parent, and that parent came along.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_LeavesAChildsLayerAlone()
        {
            var scope = new TestScope();
            AddShape(scope, 1, layer: 5).Name = "root";
            AddObject(scope, 2, parentId: 1, layer: 3).Name = "child";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out var layer);

            Assert.AreEqual(4, layer);
            Assert.AreEqual(1, FindByName(prefab, "root").Layer);
            Assert.AreEqual(3, FindByName(prefab, "child").Layer, "still three above its own parent");
        }

        #region Promotion

        // ONE PLAIN GROUP NODE BECOMES THE ROOT, with no second command and nothing said in the UI:
        // packing it otherwise yields placement -> node -> children, two grouping nodes in a row,
        // and there is no operation anywhere that merges one into the other. The node keeps its own
        // name and its own keys, so the row an author then sees in Prefab Mode is the node they
        // selected.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_Promotion_OneRectBecomesTheRoot()
        {
            var scope = new TestScope();
            var node = AddObject(scope, 1);
            node.Name = "group";
            node.Positions.Add(new PosKey(new Vector2Value(3f, 4f), FrameRules.MinFrame));
            AddObject(scope, 2, parentId: 1).Name = "child";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            Assert.AreEqual("group", prefab.Root.Name, "the template owns the node's name");
            Assert.AreEqual(1, prefab.Root.Positions.Count, "and its positional tracks");
            Assert.IsNull(FindByName(prefab, "group"), "the node is the root, not an entry");
            Assert.AreEqual(1, prefab.Objects.Count);
            Assert.AreEqual(ObjectId.PrefabRoot, FindByName(prefab, "child").ParentObjectId,
                "its children hang off the root it became");
        }

        // The two halves the placement owns. The span becoming the template's whole timeline is what
        // makes the promotion reversible: the node's lifetime is not recomputed from its children,
        // so a group outliving what it holds keeps outliving it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_Promotion_HandsTheNodesLayerAndSpanToThePlacement()
        {
            var scope = new TestScope();
            AddObject(scope, 1, startFrame: 300, frameDuration: 200, layer: 5).Name = "group";
            AddObject(scope, 2, parentId: 1, startFrame: 300, frameDuration: 10).Name = "child";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source,
                out var startFrame, out var layer);

            Assert.AreEqual(300, startFrame);
            Assert.AreEqual(200, prefab.Root.Span.FrameDuration,
                "the node's own lifetime, not its children's");
            Assert.AreEqual(5, layer);
        }

        // An anchor means "this edge follows the parent's". An ordinary pack clears a root's because
        // its parent genuinely changed; a promotion changes nothing about which object a child hangs
        // off, so the flag still states what the author said.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_Promotion_KeepsAnchorsOnTheNodesChildren()
        {
            var scope = new TestScope();
            AddObject(scope, 1).Name = "group";
            AddObject(scope, 2, parentId: 1, anchors: FrameAnchor.Start | FrameAnchor.End).Name = "child";
            var source = PrefabPackUtils.Collect(scope, new[] { new ObjectId(1) });

            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", source, out _, out _);

            Assert.AreEqual(FrameAnchor.Start | FrameAnchor.End,
                FindByName(prefab, "child").Span.Anchors);
        }

        // The two refusals, and both are the type restriction or the count. A leaf of another type
        // carries fields Prefab.Root has nowhere to put; two roots cannot both be the root.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_NoPromotion_ForAnotherTypeOrForTwoRoots()
        {
            var shapeScope = new TestScope();
            AddShape(shapeScope, 1).Name = "shape";
            var shapeSource = PrefabPackUtils.Collect(shapeScope, new[] { new ObjectId(1) });
            var shapePrefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", shapeSource, out _, out _);

            Assert.AreEqual(1, shapePrefab.Objects.Count, "a shape cannot be a root");
            Assert.AreEqual("Packed", shapePrefab.Root.Name, "so the root is a fresh one");

            var pairScope = new TestScope();
            AddObject(pairScope, 1).Name = "first";
            AddObject(pairScope, 2).Name = "second";
            var pairSource = PrefabPackUtils.Collect(pairScope,
                new[] { new ObjectId(1), new ObjectId(2) });
            var pairPrefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed", pairSource, out _, out _);

            Assert.AreEqual(2, pairPrefab.Objects.Count, "two roots cannot both be the root");
            Assert.AreEqual("Packed", pairPrefab.Root.Name);
        }

        #endregion

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Pack_EmptySelection_YieldsAnEmptyTemplateAtTheFirstFrame()
        {
            var prefab = PrefabPackUtils.Pack(PrefabId.NewGuid(), "Packed",
                new Dictionary<ObjectId, RectObject>(), out var startFrame, out _);

            Assert.AreEqual(FrameRules.MinFrame, startFrame);
            Assert.AreEqual(0, prefab.Objects.Count);
            Assert.AreEqual(PrefabRules.DefaultFrameDuration, prefab.Root.Span.FrameDuration);
        }
    }
}
