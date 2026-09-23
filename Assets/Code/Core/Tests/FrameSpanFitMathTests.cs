using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    // The containment half of the frame standard: a child plays inside its parent object, a root
    // plays wherever it likes. Nothing here writes to a model - Fit answers "clipped by this one
    // parent", TryResolve answers "clipped by the whole chain", and RectObject.Span keeps whatever
    // the author put there either way.

    public class FrameSpanFitMathTests
    {
        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static RectObject Add(TestScope scope, int id, int parentId, FrameSpan span)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Span = span,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Fit_UnanchoredChild_IsClampedIntoTheParent()
        {
            var parent = FrameSpan.FromBounds(10, 40);

            var overhanging = FrameSpanFitMath.Fit(FrameSpan.FromBounds(5, 100), parent);
            Assert.AreEqual(10, overhanging.StartFrame);
            Assert.AreEqual(40, overhanging.EndFrame);

            var inside = FrameSpanFitMath.Fit(FrameSpan.FromBounds(15, 20), parent);
            Assert.AreEqual(15, inside.StartFrame);
            Assert.AreEqual(20, inside.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Fit_AnchoredEdges_SitExactlyOnTheParents()
        {
            var parent = FrameSpan.FromBounds(10, 40);
            var child = FrameSpan.FromBounds(20, 30, FrameAnchor.Both);

            var fitted = FrameSpanFitMath.Fit(child, parent);

            Assert.AreEqual(10, fitted.StartFrame);
            Assert.AreEqual(40, fitted.EndFrame);
            Assert.AreEqual(FrameAnchor.Both, fitted.Anchors);
        }

        // The behaviour the anchors exist for: the parent moves, the anchored edge follows without
        // anyone touching the child.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Fit_AnchoredEnd_FollowsAParentThatGrows()
        {
            var child = FrameSpan.FromBounds(10, 40, FrameAnchor.End);

            var grown = FrameSpanFitMath.Fit(child, FrameSpan.FromBounds(0, 100));
            Assert.AreEqual(10, grown.StartFrame);
            Assert.AreEqual(100, grown.EndFrame);

            var shrunk = FrameSpanFitMath.Fit(child, FrameSpan.FromBounds(0, 20));
            Assert.AreEqual(10, shrunk.StartFrame);
            Assert.AreEqual(20, shrunk.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Fit_AlwaysKeepsAtLeastOneFrame()
        {
            var parent = FrameSpan.FromBounds(50, 51);

            var fitted = FrameSpanFitMath.Fit(FrameSpan.FromBounds(0, 10), parent);

            Assert.AreEqual(50, fitted.StartFrame);
            Assert.AreEqual(1, fitted.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetParentSpan_RootObject_FallsBackToTheScopeTimeline()
        {
            var scope = new TestScope();
            var root = Add(scope, 1, 0, FrameSpan.FromBounds(0, 10));

            var parentSpan = FrameSpanFitMath.GetParentSpan(scope, root.ParentObjectId, 600);

            Assert.AreEqual(FrameRules.MinFrame, parentSpan.StartFrame);
            Assert.AreEqual(FrameRules.EndBoundaryOf(600), parentSpan.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetParentSpan_Child_UsesItsParentsSpan()
        {
            var scope = new TestScope();
            Add(scope, 1, 0, FrameSpan.FromBounds(10, 40));
            var child = Add(scope, 2, 1, FrameSpan.FromBounds(15, 20));

            var parentSpan = FrameSpanFitMath.GetParentSpan(scope, child.ParentObjectId, 600);

            Assert.AreEqual(10, parentSpan.StartFrame);
            Assert.AreEqual(40, parentSpan.EndFrame);
        }

        // Parents strictly before children: a grandchild fitted against a stale grandparent would
        // land somewhere the cascade then has to fix a second time.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetSubtreeTopDown_ListsParentsBeforeChildren()
        {
            var scope = new TestScope();
            Add(scope, 1, 0, FrameSpan.FromBounds(0, 100));
            Add(scope, 2, 1, FrameSpan.FromBounds(0, 50));
            Add(scope, 3, 2, FrameSpan.FromBounds(0, 20));
            Add(scope, 4, 1, FrameSpan.FromBounds(0, 30));

            var subtree = FrameSpanFitMath.GetSubtreeTopDown(scope, new ObjectId(1));

            CollectionAssert.AreEquivalent(
                new[] { new ObjectId(2), new ObjectId(3), new ObjectId(4) }, subtree);
            Assert.Less(subtree.IndexOf(new ObjectId(2)), subtree.IndexOf(new ObjectId(3)),
                "a parent must be fitted before its own child");
        }

        // The reason the resolver exists at all: clipping is computed, never stored, so the number
        // the author typed survives a parent that shrank and comes back when it grows again. The old
        // cascade wrote the clipped span onto the child, and 80 was gone for good.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryResolve_ClippingIsNotStored_SoRegrowingTheParentRestoresTheChild()
        {
            var scope = new TestScope();
            var parent = Add(scope, 1, 0, FrameSpan.FromBounds(0, 100));
            var child = Add(scope, 2, 1, FrameSpan.FromBounds(20, 80));

            parent.Span = FrameSpan.FromBounds(0, 50);
            Assert.IsTrue(FrameSpanFitMath.TryResolve(scope, child.ObjectId, out var clipped));
            Assert.AreEqual(50, clipped.EndFrame);
            Assert.AreEqual(80, child.Span.EndFrame, "the authored span is untouched");

            parent.Span = FrameSpan.FromBounds(0, 100);
            Assert.IsTrue(FrameSpanFitMath.TryResolve(scope, child.ObjectId, out var restored));
            Assert.AreEqual(80, restored.EndFrame, "nothing had to be undone for this to come back");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryResolve_ClipsThroughTheWholeChain()
        {
            var scope = new TestScope();
            Add(scope, 1, 0, FrameSpan.FromBounds(0, 30));
            Add(scope, 2, 1, FrameSpan.FromBounds(0, 80));
            var grandchild = Add(scope, 3, 2, FrameSpan.FromBounds(0, 80));

            Assert.IsTrue(FrameSpanFitMath.TryResolve(scope, grandchild.ObjectId, out var resolved));

            Assert.AreEqual(30, resolved.EndFrame,
                "clipped by the grandparent through a parent that is itself clipped");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryResolve_RootObject_IsNotBoundedByAnything()
        {
            var scope = new TestScope();
            var root = Add(scope, 1, 0, FrameSpan.FromBounds(500, 900));

            Assert.IsTrue(FrameSpanFitMath.TryResolve(scope, root.ObjectId, out var resolved));

            Assert.AreEqual(FrameSpan.FromBounds(500, 900), resolved,
                "running past the end of the level is legal, it simply never plays");
        }

        // A one-frame span at the parent's edge would be a visible flicker, which reads as a bug -
        // an object authored past its parent entirely is content that does not play, not content
        // that plays for a moment.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryResolve_ChildFullyOutsideItsParent_PlaysOnNoFrame()
        {
            var scope = new TestScope();
            Add(scope, 1, 0, FrameSpan.FromBounds(0, 50));
            var child = Add(scope, 2, 1, FrameSpan.FromBounds(200, 300));

            Assert.IsFalse(FrameSpanFitMath.TryResolve(scope, child.ObjectId, out _));
            Assert.AreEqual(FrameSpan.FromBounds(200, 300), child.Span, "still authored, still there");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryResolve_AnAnchoredChildAlwaysPlays_HoweverFarItHasDrifted()
        {
            var scope = new TestScope();
            Add(scope, 1, 0, FrameSpan.FromBounds(0, 50));
            var anchored = Add(scope, 2, 1, FrameSpan.FromBounds(200, 300, FrameAnchor.End));

            Assert.IsTrue(FrameSpanFitMath.TryResolve(scope, anchored.ObjectId, out var resolved),
                "follow the parent's edge is an instruction to move, not a span to discard");
            Assert.AreEqual(50, resolved.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryResolve_ChildOfAnObjectThatNeverPlays_NeverPlaysEither()
        {
            var scope = new TestScope();
            Add(scope, 1, 0, FrameSpan.FromBounds(0, 50));
            Add(scope, 2, 1, FrameSpan.FromBounds(200, 300));
            var grandchild = Add(scope, 3, 2, FrameSpan.FromBounds(200, 300));

            Assert.IsFalse(FrameSpanFitMath.TryResolve(scope, grandchild.ObjectId, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryResolve_CyclicParents_GiveUpInsteadOfHanging()
        {
            var scope = new TestScope();
            Add(scope, 1, 2, FrameSpan.FromBounds(0, 50));
            Add(scope, 2, 1, FrameSpan.FromBounds(0, 50));

            Assert.IsFalse(FrameSpanFitMath.TryResolve(scope, new ObjectId(1), out _));
        }

        // One cache for a whole sweep is the point: a shared cache resolves each ancestor once, and
        // must still answer identically to resolving every object on its own.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryResolve_SharedCache_AnswersTheSameAsResolvingEachAlone()
        {
            var scope = new TestScope();
            Add(scope, 1, 0, FrameSpan.FromBounds(0, 30));
            Add(scope, 2, 1, FrameSpan.FromBounds(0, 80));
            Add(scope, 3, 2, FrameSpan.FromBounds(10, 80));

            var cache = new Dictionary<ObjectId, FrameSpan>();
            foreach (var id in new[] { 3, 2, 1 }) // children first, so the cache fills upwards
            {
                var objectId = new ObjectId(id);
                Assert.AreEqual(
                    FrameSpanFitMath.TryResolve(scope, objectId, out var alone),
                    FrameSpanFitMath.TryResolve(scope, objectId, cache, out var cached));
                Assert.AreEqual(alone, cached);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsInside_MatchesTheGraphRule()
        {
            var parent = FrameSpan.FromBounds(10, 40);

            Assert.IsTrue(FrameSpanFitMath.IsInside(FrameSpan.FromBounds(10, 40), parent));
            Assert.IsTrue(FrameSpanFitMath.IsInside(FrameSpan.FromBounds(20, 30), parent));
            Assert.IsFalse(FrameSpanFitMath.IsInside(FrameSpan.FromBounds(5, 20), parent));
            Assert.IsFalse(FrameSpanFitMath.IsInside(FrameSpan.FromBounds(30, 41), parent));
        }

        // RESOLVE-ON-READ, THE EDITOR'S HALF. Fit answers what a child PLAYS as; this answers what an
        // author is SHOWN, and the two differ on an unanchored edge hanging outside its parent -
        // legal authored data the inspector and the Local timeline both have to keep showing as
        // typed. Both surfaces call this one method, which is the point of it existing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveAnchors_WithoutAnchors_ChangesNothing()
        {
            var parent = FrameSpan.FromBounds(10, 40);
            var child = FrameSpan.FromBounds(5, 100);

            var shown = FrameSpanFitMath.ResolveAnchors(child, parent);

            Assert.AreEqual(5, shown.StartFrame);
            Assert.AreEqual(100, shown.EndFrame, "an overhang is authored data, not a mistake to clip");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveAnchors_AnchoredEnd_FollowsAShrinkingParent()
        {
            var child = FrameSpan.FromBounds(1, 121, FrameAnchor.End);

            var shown = FrameSpanFitMath.ResolveAnchors(child, FrameSpan.FromBounds(1, 91));

            Assert.AreEqual(1, shown.StartFrame, "the unanchored edge is still what was authored");
            Assert.AreEqual(91, shown.EndFrame);
            Assert.AreEqual(90, shown.FrameDuration, "what the inspector and the Local ruler both show");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveAnchors_AnchoredStart_FollowsAMovingParent()
        {
            var child = FrameSpan.FromBounds(10, 50, FrameAnchor.Start);

            var shown = FrameSpanFitMath.ResolveAnchors(child, FrameSpan.FromBounds(30, 80));

            Assert.AreEqual(30, shown.StartFrame);
            Assert.AreEqual(50, shown.EndFrame);
        }

        // Inside a template an unset parent means the ROOT, not "no parent at all" - a top-level
        // object pasted past the template's own end used to keep its raw span here while its
        // materialized copies played it fitted.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryResolve_TemplateObjectWithNoParent_IsBoundedByTheRoot()
        {
            var template = new Prefab { PrefabId = PrefabId.NewId() };
            template.Root.Span = FrameSpan.FromBounds(FrameRules.MinFrame, 101);

            var inside = new RectObject
            {
                ObjectId = new ObjectId(ObjectId.MinLevelValue),
                ParentObjectId = ObjectId.Null,
                Span = FrameSpan.FromBounds(50, 300),
            };
            template.Objects.Add(inside.ObjectId, inside);

            var anchored = new RectObject
            {
                ObjectId = new ObjectId(ObjectId.MinLevelValue + 1),
                ParentObjectId = ObjectId.Null,
                Span = FrameSpan.FromBounds(200, 260, FrameAnchor.Start | FrameAnchor.End),
            };
            template.Objects.Add(anchored.ObjectId, anchored);

            Assert.IsTrue(FrameSpanFitMath.TryResolve(template, inside.ObjectId, out var clipped));
            Assert.AreEqual(50, clipped.StartFrame);
            Assert.AreEqual(101, clipped.EndFrame, "clipped by the template's own timeline");

            Assert.IsTrue(FrameSpanFitMath.TryResolve(template, anchored.ObjectId, out var followed));
            Assert.AreEqual(FrameRules.MinFrame, followed.StartFrame,
                "both edges follow the root even from outside it");
            Assert.AreEqual(101, followed.EndFrame);

            Assert.IsTrue(FrameSpanFitMath.TryResolve(template, ObjectId.PrefabRoot, out var root),
                "the root is not its own parent");
            Assert.AreEqual(template.Root.Span, root);
        }

        // THE REST OF GetSubtreeTopDown'S CONTRACT, pinned when the walk stopped rescanning the whole
        // scope per depth level: template roots, cycles, leaves and the depth cap answer what the
        // sweep did, except that a cycle no longer lists the root among its own descendants.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetSubtreeTopDown_RootedAtPrefabRoot_FindsItsChildren()
        {
            var scope = new TestScope();
            Add(scope, 1, ObjectId.PrefabRoot.value, FrameSpan.FromBounds(0, 100));
            Add(scope, 2, 1, FrameSpan.FromBounds(0, 50));
            Add(scope, 3, 0, FrameSpan.FromBounds(0, 50));

            var subtree = FrameSpanFitMath.GetSubtreeTopDown(scope, ObjectId.PrefabRoot);

            CollectionAssert.AreEqual(new[] { new ObjectId(1), new ObjectId(2) }, subtree,
                "an invalid parent id is still a parent here - a template hangs off its root");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetSubtreeTopDown_ParentCycle_TerminatesWithoutListingTheRoot()
        {
            var scope = new TestScope();
            Add(scope, 1, 3, FrameSpan.FromBounds(0, 100));
            Add(scope, 2, 1, FrameSpan.FromBounds(0, 100));
            Add(scope, 3, 2, FrameSpan.FromBounds(0, 100));

            var subtree = FrameSpanFitMath.GetSubtreeTopDown(scope, new ObjectId(1));

            CollectionAssert.AreEqual(new[] { new ObjectId(2), new ObjectId(3) }, subtree);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetSubtreeTopDown_Leaf_IsEmpty()
        {
            var scope = new TestScope();
            Add(scope, 1, 0, FrameSpan.FromBounds(0, 100));
            Add(scope, 2, 1, FrameSpan.FromBounds(0, 50));

            Assert.IsEmpty(FrameSpanFitMath.GetSubtreeTopDown(scope, new ObjectId(2)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetSubtreeTopDown_ChainPastTheDepthCap_StopsAtMaxObjectDepthLevels()
        {
            var scope = new TestScope();
            var lastId = LevelRules.MaxObjectDepth + 3;
            Add(scope, 1, 0, FrameSpan.FromBounds(0, 100));
            for (var id = 2; id <= lastId; id++)
                Add(scope, id, id - 1, FrameSpan.FromBounds(0, 100));

            var subtree = FrameSpanFitMath.GetSubtreeTopDown(scope, new ObjectId(1));

            Assert.AreEqual(LevelRules.MaxObjectDepth, subtree.Count);
            for (var i = 0; i < subtree.Count; i++)
                Assert.AreEqual(new ObjectId(i + 2), subtree[i], "one level per round, in chain order");
        }
    }
}