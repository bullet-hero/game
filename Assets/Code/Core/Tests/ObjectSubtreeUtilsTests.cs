using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Collect/Materialize are the whole copy half of the editor's clipboard, and both are pure
    // dictionary arithmetic on purpose (no LevelState, no Unity types) precisely so they can be
    // driven from here rather than only through a running editor.
    public class ObjectSubtreeUtilsTests
    {
        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private class TestCounter : IObjectIdCounter
        {
            private int _next = 100;
            public ObjectId GetNextObjectId() => new(_next++);
            public long GetRemainingObjectIds() => LevelRules.RemainingObjectIds(_next);
            public bool CanMintObjectIds(int count) => LevelRules.CanMintObjectIds(_next, count);
        }

        private static RectObject AddObject(TestScope scope, int id, int parentId = 0,
            int startFrame = 0, int frameDuration = 10, int layer = 0)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Span = new FrameSpan(startFrame, frameDuration),
                Layer = layer,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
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

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });

            Assert.AreEqual(3, collected.Count);
            CollectionAssert.AreEquivalent(
                new[] { new ObjectId(1), new ObjectId(2), new ObjectId(3) }, collected.Keys);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_ParentAndChildBothSelected_TakesEachOnce()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1), new ObjectId(2) });

            Assert.AreEqual(2, collected.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_ParentLeftBehind_BecomesRoot()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);

            // The child alone: its parent stayed in the level, so the copy cannot keep pointing at
            // an id that means nothing where it will be pasted.
            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(2) });

            Assert.AreEqual(1, collected.Count);
            Assert.AreEqual(ObjectId.Null, collected[new ObjectId(2)].ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectKeepingParents_ParentLeftBehind_StaysARootWithItsParent()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);

            // The duplicate's half of the rule Collect_ParentLeftBehind_BecomesRoot states: the copy
            // is going back into the very scope it came from, so the id still means something.
            var collected = ObjectSubtreeUtils.CollectKeepingParents(scope, new[] { new ObjectId(2) });

            Assert.AreEqual(1, collected.Count);
            Assert.AreEqual(new ObjectId(1), collected[new ObjectId(2)].ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_KeptParent_IsWhatTheCopyHangsOff()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);

            var collected = ObjectSubtreeUtils.CollectKeepingParents(scope, new[] { new ObjectId(2) });

            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, scope, new TestCounter(), 0, ObjectId.Null, created);

            Assert.AreEqual(1, created.Count);
            Assert.AreEqual(new ObjectId(1), created[0].ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_KeptParentTheHostDoesNotHave_FallsBackToTheRequestedOne()
        {
            var source = new TestScope();
            AddObject(source, 1);
            AddObject(source, 2, parentId: 1);

            var collected = ObjectSubtreeUtils.CollectKeepingParents(source, new[] { new ObjectId(2) });

            // Another scope entirely - a paste into a template, or an imported clipboard whose ids
            // belong to a level that is not open. The reference cannot be honoured, so it is dropped.
            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 0, ObjectId.Null, created);

            Assert.AreEqual(1, created.Count);
            Assert.AreEqual(ObjectId.Null, created[0].ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_KeptReservedParent_SurvivesWithoutALookup()
        {
            // PrefabRoot, Camera and LocalPlayer are never keys in Objects, so a ContainsKey test
            // would throw all three away - and a template's own top level is exactly PrefabRoot.
            //
            // THE HOST IS A REAL Prefab, and it has to be: a reserved parent is checked against
            // the DESTINATION now, mirroring RuleParentObjectIdValid, and PrefabRoot means "the
            // template I am inside" - which a plain scope is not. The complementary cases are
            // Materialize_ACameraParentDoesNotCrossIntoATemplate and its inverse below.
            var template = new Prefab();
            var inner = new RectObject
            {
                ObjectId = new ObjectId(1),
                ParentObjectId = ObjectId.PrefabRoot,
                Span = new FrameSpan(0, 10),
            };
            template.Objects.Add(inner.ObjectId, inner);

            var collected = ObjectSubtreeUtils.CollectKeepingParents(template, new[] { new ObjectId(1) });

            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, template, new TestCounter(), 0, ObjectId.Null, created);

            Assert.AreEqual(ObjectId.PrefabRoot, created[0].ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_KeptParents_FreeLayerIsHuntedOnTheEFFECTIVELayer()
        {
            // The copy of 3 lands under parent 1, whose own layer is 10 - so local layer 0 is
            // effective layer 10, which object 2 already occupies. Reading the local layer instead
            // would report layer 0 free and stack the copy straight onto its sibling.
            var scope = new TestScope();
            AddObject(scope, 1, layer: 10);
            AddObject(scope, 2, parentId: 1, layer: 0);
            AddObject(scope, 3, parentId: 1, layer: 0);

            var collected = ObjectSubtreeUtils.CollectKeepingParents(scope, new[] { new ObjectId(3) });

            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, scope, new TestCounter(), 0, ObjectId.Null, created);

            Assert.AreEqual(new ObjectId(1), created[0].ParentObjectId);
            Assert.AreNotEqual(0, created[0].Layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_RewritesAnIdSuffixInTheName()
        {
            var source = new TestScope();
            var original = AddObject(source, 1);
            original.Name = "Shape_1";
            var child = AddObject(source, 2, parentId: 1);
            child.Name = "intro";

            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 0, ObjectId.Null, created);

            foreach (var obj in created)
            {
                if (obj.ParentObjectId.IsValid()) Assert.AreEqual("intro", obj.Name);
                else Assert.AreEqual($"Shape_{obj.ObjectId.value}", obj.Name);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_CopiesRatherThanAliases()
        {
            var scope = new TestScope();
            var original = AddObject(scope, 1);

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });
            collected[new ObjectId(1)].Layer = 42;

            Assert.AreNotSame(original, collected[new ObjectId(1)]);
            Assert.AreEqual(0, original.Layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_SkipsMaterializedPrefabChildren()
        {
            var scope = new TestScope();
            var placement = new PrefabObject
            {
                ObjectId = new ObjectId(1),
                ParentObjectId = ObjectId.Null,
                Span = new FrameSpan(0, 10),
            };
            scope.Objects.Add(placement.ObjectId, placement);

            AddObject(scope, 2, parentId: 1); // materialized child of that placement
            placement.ObjectIds[new ObjectId(7)] = new ObjectId(2);

            // The child is rebuilt from the template when the copied placement re-materializes -
            // carrying it along as an ordinary object would double it.
            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });

            Assert.AreEqual(1, collected.Count);
            Assert.IsTrue(collected.ContainsKey(new ObjectId(1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_CyclicParenting_Terminates()
        {
            var scope = new TestScope();
            AddObject(scope, 1, parentId: 2);
            AddObject(scope, 2, parentId: 1);

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });

            Assert.AreEqual(2, collected.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_MintsFreshIdsAndRemapsInternalParents()
        {
            var source = new TestScope();
            AddObject(source, 1);
            AddObject(source, 2, parentId: 1);
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 0, ObjectId.Null, created);

            Assert.AreEqual(2, created.Count);
            Assert.AreEqual(2, host.Objects.Count);
            foreach (var obj in created) Assert.GreaterOrEqual(obj.ObjectId.value, 100);

            // Exactly one root, and the other one points at it - not at the id it had in the source.
            RectObject root = null;
            RectObject child = null;
            foreach (var obj in created)
            {
                if (obj.ParentObjectId.IsValid()) child = obj;
                else root = obj;
            }

            Assert.NotNull(root);
            Assert.NotNull(child);
            Assert.AreEqual(root.ObjectId, child.ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_ShiftsEverySpanAndOnlyTheRootsLayer()
        {
            var source = new TestScope();
            AddObject(source, 1, startFrame: 30, frameDuration: 10, layer: 3);
            AddObject(source, 2, parentId: 1, startFrame: 35, frameDuration: 5, layer: 4);
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 100, ObjectId.Null, created);

            foreach (var obj in created)
            {
                if (obj.ParentObjectId.IsValid())
                {
                    // A span is absolute, so the child keeps its distance from the root rather than
                    // its own number; its layer is parent-relative and must not move at all.
                    Assert.AreEqual(105, obj.Span.StartFrame);
                    Assert.AreEqual(4, obj.Layer);
                }
                else
                {
                    Assert.AreEqual(100, obj.Span.StartFrame);
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_KeepsRelativeSpacingBetweenRoots()
        {
            var source = new TestScope();
            AddObject(source, 1, startFrame: 10);
            AddObject(source, 2, startFrame: 25);
            var collected = ObjectSubtreeUtils.Collect(source,
                new[] { new ObjectId(1), new ObjectId(2) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 200, ObjectId.Null, created);

            var starts = new List<int>();
            foreach (var obj in created) starts.Add(obj.Span.StartFrame);
            starts.Sort();

            Assert.AreEqual(200, starts[0]);
            Assert.AreEqual(215, starts[1]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_MovesRootsOffOccupiedLayersTogether()
        {
            var source = new TestScope();
            AddObject(source, 1, layer: 0);
            AddObject(source, 2, layer: 3);
            var collected = ObjectSubtreeUtils.Collect(source,
                new[] { new ObjectId(1), new ObjectId(2) });

            var host = new TestScope();
            AddObject(host, 50, layer: 0); // the layer the first copy would otherwise land on

            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 0, ObjectId.Null, created);

            var layers = new List<int>();
            foreach (var obj in created) layers.Add(obj.Layer);
            layers.Sort();

            // One shared offset, so the gap the author authored (0 and 3) survives the move.
            Assert.AreEqual(3, layers[1] - layers[0]);
            Assert.AreNotEqual(0, layers[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_ClearsCopiedPlacementObjectIds()
        {
            var source = new TestScope();
            var placement = new PrefabObject
            {
                ObjectId = new ObjectId(1),
                Span = new FrameSpan(0, 10),
            };
            placement.ObjectIds[new ObjectId(7)] = new ObjectId(2);
            source.Objects.Add(placement.ObjectId, placement);

            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            var host = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, host, new TestCounter(), 0, ObjectId.Null, created);

            var copy = (PrefabObject)created[0];
            Assert.AreEqual(0, copy.ObjectIds.Count);
            // The original's own table is untouched - the copy is a different instance entirely.
            Assert.AreEqual(1, placement.ObjectIds.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetMinStartFrame_IgnoresChildren()
        {
            var source = new TestScope();
            AddObject(source, 1, startFrame: 50);
            AddObject(source, 2, parentId: 1, startFrame: 5); // overhangs its parent, never plays
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(1) });

            Assert.AreEqual(50, ObjectSubtreeUtils.GetMinStartFrame(collected));
        }
        // ==================== CollectIds: what a delete has to take ====================

        // THE ORPHAN IS THE FAILURE THIS PREVENTS. Deleting a parent and leaving its child behind
        // writes an object whose ParentObjectId names nothing: the runtime declines to draw it, the
        // hierarchy has no row to put it under, and the rules analyzer reports an object the author
        // cannot reach. One was found in a real level exactly that way.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectIds_TakesTheWholeSubtree_ParentsFirst()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);
            AddObject(scope, 3, parentId: 2);
            AddObject(scope, 4); // unrelated, must not come along

            var ids = new List<ObjectId>();
            ObjectSubtreeUtils.CollectIds(scope, new[] { new ObjectId(1) }, ids);

            CollectionAssert.AreEqual(
                new[] { new ObjectId(1), new ObjectId(2), new ObjectId(3) }, ids,
                "parents before children, so a caller undoing in reverse restores a parent first");
        }


        // ONE BUFFER FOR BOTH ARGUMENTS IS WHAT A CALLER ACTUALLY DID, and it deleted nothing at
        // all: DeleteSelectionService filled its roots list, handed that same list over as the
        // output, and this method's first act cleared it - so the lazy walk over `roots` found an
        // empty collection, collected nothing, and Delete reported an empty selection while the
        // objects stayed on screen. The snapshot is what makes the signature honest.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectIds_RootsAndIntoMayBeTheSameList()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);
            AddObject(scope, 3); // unrelated

            var buffer = new List<ObjectId> { new ObjectId(1) };
            ObjectSubtreeUtils.CollectIds(scope, buffer, buffer);

            CollectionAssert.AreEqual(
                new[] { new ObjectId(1), new ObjectId(1), new ObjectId(2) }, buffer,
                "the roots the caller put in stay where they were - the subtree is APPENDED, exactly " +
                "as it is for two separate lists");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectIds_OverlappingRoots_NameEachIdOnce()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);

            var ids = new List<ObjectId>();
            ObjectSubtreeUtils.CollectIds(scope, new[] { new ObjectId(1), new ObjectId(2) }, ids);

            CollectionAssert.AreEqual(new[] { new ObjectId(1), new ObjectId(2) }, ids);
        }

        // A placement's materialized children are removed by destroying the placement, so naming
        // them here would delete each of them twice.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectIds_LeavesAPlacementsMaterializedChildrenToThePlacement()
        {
            var scope = new TestScope();
            var placement = new PrefabObject
            {
                ObjectId = new ObjectId(1),
                ParentObjectId = ObjectId.Null,
                Span = new FrameSpan(0, 10),
            };
            scope.Objects.Add(placement.ObjectId, placement);

            AddObject(scope, 2, parentId: 1); // materialized
            placement.ObjectIds[new ObjectId(7)] = new ObjectId(2);
            AddObject(scope, 3, parentId: 2); // hand-authored, under a materialized child

            var ids = new List<ObjectId>();
            ObjectSubtreeUtils.CollectIds(scope, new[] { new ObjectId(1) }, ids);

            CollectionAssert.AreEqual(new[] { new ObjectId(1), new ObjectId(3) }, ids,
                "walked THROUGH the materialized child, which would otherwise orphan what hangs off it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectIds_AnIdTheScopeDoesNotHold_IsSkipped()
        {
            var scope = new TestScope();
            AddObject(scope, 1);

            var ids = new List<ObjectId>();
            ObjectSubtreeUtils.CollectIds(scope, new[] { new ObjectId(99) }, ids);

            Assert.AreEqual(0, ids.Count);
        }

        // A PASTE DROPS AN ORDINARY PARENT AND KEEPS A RESERVED ONE, which is the one
        // exception to "a paste lands at the top level". Camera and LocalPlayer are fixed
        // runtime addresses rather than ids a scope minted, so "does this still resolve where
        // the copy is going" has the same answer everywhere - and a copy of an object parented
        // to the camera that lands at the top level reads a different transform and a different
        // effective layer than the thing it was copied from.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_APasteKeepsTheCameraAndDropsAnOrdinaryParent()
        {
            var scope = new TestScope();
            AddObject(scope, 1);
            AddObject(scope, 2, parentId: 1);
            AddObject(scope, 3, parentId: ObjectId.Camera.value);

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(2), new ObjectId(3) });

            Assert.AreEqual(ObjectId.Null, collected[new ObjectId(2)].ParentObjectId,
                "its parent did not come along, so the copy lands at the top level");
            Assert.AreEqual(ObjectId.Camera, collected[new ObjectId(3)].ParentObjectId,
                "the camera resolves in any scope and is kept");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_ACameraParentedRootSurvivesThePaste()
        {
            var scope = new TestScope();
            AddObject(scope, 1, parentId: ObjectId.Camera.value);

            var collected = ObjectSubtreeUtils.Collect(scope, new[] { new ObjectId(1) });

            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, scope, new TestCounter(), 0, ObjectId.Null, created);

            Assert.AreEqual(ObjectId.Camera, created[0].ParentObjectId);
        }

        // The reserved ids are not legal in both directions, and Materialize is where that is
        // enforced - RuleParentObjectIdValid rejects Camera inside a template and PrefabRoot at
        // level scope, so a paste crossing that boundary must not author one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_ACameraParentDoesNotCrossIntoATemplate()
        {
            var scope = new TestScope();
            AddObject(scope, 1, parentId: ObjectId.Camera.value);
            var collected = ObjectSubtreeUtils.CollectKeepingParents(scope, new[] { new ObjectId(1) });

            var template = new Prefab();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, template, new TestCounter(), 0,
                ObjectId.PrefabRoot, created);

            Assert.AreEqual(ObjectId.PrefabRoot, created[0].ParentObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_APrefabRootParentDoesNotCrossIntoTheLevel()
        {
            var template = new Prefab();
            var inner = new RectObject
            {
                ObjectId = new ObjectId(1),
                ParentObjectId = ObjectId.PrefabRoot,
                Span = new FrameSpan(0, 10),
            };
            template.Objects.Add(inner.ObjectId, inner);

            var collected = ObjectSubtreeUtils.CollectKeepingParents(template, new[] { new ObjectId(1) });

            var level = new TestScope();
            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, level, new TestCounter(), 0, ObjectId.Null, created);

            Assert.AreEqual(ObjectId.Null, created[0].ParentObjectId);
        }

        // A FOLDED SUBTREE'S LANES ARE FREE TO A PASTE. The set arrives from the surface that drew
        // the fold (Services.GameEditor's TimelineCollapseRules) and names what is not on screen;
        // climbing over those lanes is what dropped a copy far above anything the author can point
        // at. See LayerMath's own note - the create path has taken the same set for longer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_FoldedLanes_DoNotPushTheCopy()
        {
            // Two hosts rather than one: the first paste OCCUPIES a lane, so asking the same scope
            // twice would measure that copy instead of the fold.
            var withFold = MakeFoldedHost();
            var withoutFold = MakeFoldedHost();

            // Authored on lane 1, i.e. a lane one of the folded children holds - exactly the case
            // the fold is supposed to hand back. The folded parent itself stays on lane 0 and is
            // still drawn, so it still occupies.
            var source = new TestScope();
            AddObject(source, 10, layer: 1);
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(10) });

            var climbed = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, withoutFold, new TestCounter(),
                FrameRules.MinFrame, ObjectId.Null, climbed);

            var offered = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, withFold, new TestCounter(),
                FrameRules.MinFrame, ObjectId.Null, offered,
                new[] { new ObjectId(2), new ObjectId(3) });

            Assert.AreEqual(3, climbed[0].Layer, "with nothing folded the whole block is in the way");
            Assert.AreEqual(1, offered[0].Layer, "folded away, the copy keeps its authored layer");
        }

        /// <summary> A parent on lane 0 with two children folded under it, on lanes 1 and 2. </summary>
        private static TestScope MakeFoldedHost()
        {
            var scope = new TestScope();
            AddObject(scope, 1, layer: 0);
            AddObject(scope, 2, parentId: 1, layer: 1);
            AddObject(scope, 3, parentId: 1, layer: 2);
            return scope;
        }

        // A ROOT IS BLOCKED BY WHAT OVERLAPS IT, not by everything between two roots. The window
        // used to be the union of the whole selection, so a copy spread across a level counted the
        // content in the gap as occupied.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Materialize_ContentBetweenTwoRoots_DoesNotMoveThem()
        {
            var scope = new TestScope();
            AddObject(scope, 1, startFrame: 200, frameDuration: 100, layer: 0);

            var source = new TestScope();
            AddObject(source, 10, startFrame: 1, frameDuration: 10, layer: 0);
            AddObject(source, 11, startFrame: 500, frameDuration: 10, layer: 0);
            var collected = ObjectSubtreeUtils.Collect(source,
                new[] { new ObjectId(10), new ObjectId(11) });

            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, scope, new TestCounter(),
                FrameRules.MinFrame, ObjectId.Null, created);

            foreach (var copy in created) Assert.AreEqual(0, copy.Layer);
        }

        // LAYER IS CLAMPED WHERE THE OFFSET LANDS. RuleInRange on the field is validation run on
        // demand, not a write-time guard, so a copy pushed past the ceiling used to be authored out
        // of range and reported much later by the analyzer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Materialize_AtTheCeiling_ClampsTheCopysLayer()
        {
            var scope = new TestScope();
            AddObject(scope, 1, layer: ValueRules.MaxLayer - 1);
            AddObject(scope, 2, layer: ValueRules.MaxLayer);

            var source = new TestScope();
            AddObject(source, 10, layer: ValueRules.MaxLayer - 1);
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(10) });

            var created = new List<RectObject>();
            ObjectSubtreeUtils.Materialize(collected, scope, new TestCounter(),
                FrameRules.MinFrame, ObjectId.Null, created);

            Assert.AreEqual(ValueRules.MaxLayer, created[0].Layer);
        }

        // A SPLIT STILL ANSWERS ABOUT THE WHOLE SCOPE, because it runs no search at all: the second
        // half IS the object it was cut from, so it keeps that object's frame and its layer, fold
        // or no fold.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MaterializePreserving_OnAnOccupiedLane_MovesNothing()
        {
            var scope = new TestScope();
            AddObject(scope, 1, layer: 0);

            var source = new TestScope();
            AddObject(source, 10, startFrame: 5, frameDuration: 10, layer: 0);
            var collected = ObjectSubtreeUtils.Collect(source, new[] { new ObjectId(10) });

            var created = new List<RectObject>();
            ObjectSubtreeUtils.MaterializePreserving(collected, scope, new TestCounter(),
                ObjectId.Null, created);

            Assert.AreEqual(0, created[0].Layer);
            Assert.AreEqual(5, created[0].Span.StartFrame);
        }
    }
}
