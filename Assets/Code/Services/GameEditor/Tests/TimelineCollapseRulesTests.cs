using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Services.GameEditor.Tests
{
    // WHICH ROWS A FOLD TAKES AWAY, which is the whole of what the timelines ask. The rule is one
    // sentence - an object is hidden when any ANCESTOR is folded - and every case below is a way of
    // getting that sentence wrong: reading the object's own state instead of its ancestors',
    // stopping at the first parent, answering a placement through its ObjectIds table rather than
    // through the parent chain, or hanging on a cycle the load path never validated.
    //
    // The prefab cases matter because they are the ones nothing here special-cases: a materialized
    // child is an ordinary object whose ParentObjectId points at the placement, so if the parent
    // walk is right the prefab behaviour is right for free.
    public class TimelineCollapseRulesTests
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

        // One plain object in the level, optionally under a parent.
        private static RectObject Add(Level level, string name, ObjectId parentId)
        {
            var obj = new RectObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                Name = name,
                ParentObjectId = parentId,
                Span = new FrameSpan(FrameRules.MinFrame, 100),
            };
            level.Game.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        private static Prefab CreateTemplate(Level level)
        {
            var template = new Prefab
            {
                PrefabId = PrefabId.NewGuid(),
                ObjectIdCounter = 1,
                Root = { Span = new FrameSpan(FrameRules.MinFrame, 100) },
            };
            template.Root.Name = "template";

            var inner = new ShapeObject
            {
                ObjectId = template.GetNextObjectId(),
                Name = "inner",
                ParentObjectId = ObjectId.PrefabRoot,
                Span = new FrameSpan(FrameRules.MinFrame, 10),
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
                Span = new FrameSpan(FrameRules.MinFrame, 100),
            };
            level.Game.Objects.Add(placement.ObjectId, placement);

            var levelState = default(LevelState);
            Materializer().MaterializePlacement(placement, level.Game, level.Settings, level, false,
                ref levelState);
            return placement;
        }

        private static ObjectId FirstMaterializedId(PrefabObject placement)
        {
            foreach (var outerId in placement.ObjectIds.Values) return outerId;
            return ObjectId.Null;
        }

        // ==================== CollectHidden ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectHidden_NothingFolded_HidesNothing()
        {
            var level = CreateLevel();
            var parent = Add(level, "parent", ObjectId.Null);
            Add(level, "child", parent.ObjectId);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, ExpandedAll(), hidden);

            Assert.AreEqual(0, hidden.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectHidden_AFoldedParent_HidesItsChildButNotItself()
        {
            var level = CreateLevel();
            var parent = Add(level, "parent", ObjectId.Null);
            var child = Add(level, "child", parent.ObjectId);

            var expansion = ExpandedAll();
            Fold(level.Game, expansion, parent.ObjectId, false);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, expansion, hidden);

            Assert.IsFalse(hidden.Contains(parent.ObjectId), "a folded row still draws");
            Assert.IsTrue(hidden.Contains(child.ObjectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectHidden_IsTransitive()
        {
            var level = CreateLevel();
            var grandparent = Add(level, "grandparent", ObjectId.Null);
            var parent = Add(level, "parent", grandparent.ObjectId);
            var child = Add(level, "child", parent.ObjectId);

            var expansion = ExpandedAll();
            Fold(level.Game, expansion, grandparent.ObjectId, false);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, expansion, hidden);

            Assert.IsTrue(hidden.Contains(parent.ObjectId));
            Assert.IsTrue(hidden.Contains(child.ObjectId), "a fold reaches the whole subtree");
        }

        // The failure this pins is the tempting one: asking the object's OWN state. An unfolded node
        // under a folded one is still not drawn - the nearest folded ancestor decides, and nothing
        // below it gets a vote.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectHidden_AnExpandedNodeUnderAFoldedOne_StaysHidden()
        {
            var level = CreateLevel();
            var grandparent = Add(level, "grandparent", ObjectId.Null);
            var parent = Add(level, "parent", grandparent.ObjectId);
            var child = Add(level, "child", parent.ObjectId);

            // Default COLLAPSED, so "parent is expanded" is a real exception rather than a
            // no-op write - which is what makes this the case it claims to be.
            var expansion = CollapsedAll();
            Fold(level.Game, expansion, parent.ObjectId, true);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, expansion, hidden);

            Assert.IsTrue(hidden.Contains(child.ObjectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectHidden_CollapsedByDefault_KeepsOnlyTheRoots()
        {
            var level = CreateLevel();
            var root = Add(level, "root", ObjectId.Null);
            var child = Add(level, "child", root.ObjectId);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, CollapsedAll(), hidden);

            Assert.IsFalse(hidden.Contains(root.ObjectId));
            Assert.IsTrue(hidden.Contains(child.ObjectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectHidden_AFoldedPlacement_HidesWhatItMaterialized()
        {
            var level = CreateLevel();
            var placement = Place(level, CreateTemplate(level));
            var copyId = FirstMaterializedId(placement);

            var expansion = ExpandedAll();
            Fold(level.Game, expansion, placement.ObjectId, false);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, expansion, hidden);

            Assert.IsTrue(copyId.IsValid(), "the placement materialized something to hide");
            Assert.IsTrue(hidden.Contains(copyId));
            Assert.IsFalse(hidden.Contains(placement.ObjectId));
        }

        // A cycle is only validated where validation runs, and the game's own load path skips it -
        // so the walk has to survive one rather than assume it cannot happen.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectHidden_AParentCycle_Terminates()
        {
            var level = CreateLevel();
            var a = Add(level, "a", ObjectId.Null);
            var b = Add(level, "b", a.ObjectId);
            a.ParentObjectId = b.ObjectId;

            var hidden = new HashSet<ObjectId>();
            LogAssert.ignoreFailingMessages = true;
            try
            {
                TimelineCollapseRules.CollectHidden(level.Game, ExpandedAll(), hidden);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }

            Assert.AreEqual(0, hidden.Count, "nothing is folded, so a cycle hides nothing either");
        }

        // ==================== CollectParents / HasChildren ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectParents_NamesOnlyWhatSomethingHangsOff()
        {
            var level = CreateLevel();
            var parent = Add(level, "parent", ObjectId.Null);
            var child = Add(level, "child", parent.ObjectId);
            var lonely = Add(level, "lonely", ObjectId.Null);

            var parents = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectParents(level.Game, parents);

            Assert.IsTrue(parents.Contains(parent.ObjectId));
            Assert.IsFalse(parents.Contains(child.ObjectId), "a leaf gets no arrow");
            Assert.IsFalse(parents.Contains(lonely.ObjectId));
        }

        // An unset parent, the camera and the local player are all legal values of that field and
        // none of them is a row a timeline draws - so none of them may end up in the set and get an
        // arrow drawn for it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectParents_IgnoresIdsNoObjectAnswersTo()
        {
            var level = CreateLevel();
            Add(level, "root", ObjectId.Null);
            Add(level, "on_camera", ObjectId.Camera);

            var parents = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectParents(level.Game, parents);

            Assert.AreEqual(0, parents.Count);
        }

        // Inside a TEMPLATE the root is a parent like any other, and it is the one object addressed
        // by a field rather than by an entry in Objects - so it is only found through TryGetObject.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectParents_InsideATemplate_CountsTheRoot()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level);

            var parents = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectParents(template, parents);

            Assert.IsTrue(parents.Contains(ObjectId.PrefabRoot));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectHidden_InsideATemplate_AFoldedRootHidesItsContent()
        {
            var level = CreateLevel();
            var template = CreateTemplate(level);

            var expansion = ExpandedAll();
            Fold(template, expansion, ObjectId.PrefabRoot, false);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(template, expansion, hidden);

            foreach (var obj in template.Objects.Values)
                Assert.IsTrue(hidden.Contains(obj.ObjectId), obj.Name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HasChildren_AnswersCollectParentsOneIdAtATime()
        {
            var level = CreateLevel();
            var parent = Add(level, "parent", ObjectId.Null);
            var child = Add(level, "child", parent.ObjectId);

            Assert.IsTrue(TimelineCollapseRules.HasChildren(level.Game, parent.ObjectId));
            Assert.IsFalse(TimelineCollapseRules.HasChildren(level.Game, child.ObjectId));
        }

        // ==================== ExpandAncestors ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ExpandAncestors_UnfoldsEveryAncestorAndNothingElse()
        {
            var level = CreateLevel();
            var grandparent = Add(level, "grandparent", ObjectId.Null);
            var parent = Add(level, "parent", grandparent.ObjectId);
            var child = Add(level, "child", parent.ObjectId);
            var sibling = Add(level, "sibling", ObjectId.Null);
            Add(level, "sibling_child", sibling.ObjectId);

            var expansion = CollapsedAll();

            Assert.IsTrue(TimelineCollapseRules.ExpandAncestors(level.Game, child.ObjectId, expansion));

            Assert.IsTrue(IsExpanded(level.Game, expansion, grandparent.ObjectId));
            Assert.IsTrue(IsExpanded(level.Game, expansion, parent.ObjectId));
            Assert.IsFalse(IsExpanded(level.Game, expansion, child.ObjectId), "revealing is not unfolding");
            Assert.IsFalse(IsExpanded(level.Game, expansion, sibling.ObjectId),
                "an unrelated subtree is untouched");

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, expansion, hidden);
            Assert.IsFalse(hidden.Contains(child.ObjectId), "and the row now exists");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ExpandAncestors_NothingToUnfold_ReportsNoChange()
        {
            var level = CreateLevel();
            var parent = Add(level, "parent", ObjectId.Null);
            var child = Add(level, "child", parent.ObjectId);

            var expansion = ExpandedAll();

            Assert.IsFalse(TimelineCollapseRules.ExpandAncestors(level.Game, child.ObjectId, expansion));
        }

        // ==================== The colours ====================

        // Four states, four colours, and the one that used to be missing is "folded": before this
        // existed a folded prefab drew exactly like an unfolded one, which is the whole complaint.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollapseTint_TellsTheFourStatesApart()
        {
            var prefabTint = new Color(0.55f, 0.35f, 0.85f, 0.85f);

            var folded = TimelineCollapseTint.ForCollapsed();
            var foldedPrefab = TimelineCollapseTint.ForCollapsedPrefab(prefabTint);

            Assert.AreNotEqual(folded, foldedPrefab);
            Assert.AreNotEqual(folded, prefabTint);
            Assert.AreNotEqual(foldedPrefab, prefabTint);
        }

        // ==================== The glyph ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FoldGlyph_OnlyAParentCarriesOne()
        {
            var parentId = new ObjectId(1);
            var leafId = new ObjectId(2);
            var parents = new HashSet<ObjectId> { parentId };

            var expansion = ExpandedAll();

            // No scope at all, which is a case the glyph really meets: a row whose object the
            // scope cannot answer for falls back to the kindless base rather than losing its arrow.
            Assert.AreEqual(TimelineFoldGlyph.Expanded,
                TimelineFoldGlyph.For(parents, null, expansion, parentId));
            Assert.AreEqual(TimelineFoldGlyph.None,
                TimelineFoldGlyph.For(parents, null, expansion, leafId));

            expansion.Set(parentId, false);
            Assert.AreEqual(TimelineFoldGlyph.Collapsed,
                TimelineFoldGlyph.For(parents, null, expansion, parentId));
        }

        // ==================== the Partial rung ====================

        // The rung the whole feature exists for: everything open except what a placement brought in.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CollectHidden_PartialWithoutPrefabs_HidesOnlyWhatAPlacementMaterialized()
        {
            var level = CreateLevel();
            var parent = Add(level, "parent", ObjectId.Null);
            var child = Add(level, "child", parent.ObjectId);
            var placement = Place(level, CreateTemplate(level));
            var copyId = FirstMaterializedId(placement);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game,
                Partial(ObjectTypeMask.All & ~ObjectTypeMask.PrefabObject), hidden);

            Assert.IsTrue(hidden.Contains(copyId), "a placement is folded, so its copies go");
            Assert.IsFalse(hidden.Contains(child.ObjectId), "an ordinary subtree is untouched");
            Assert.IsFalse(hidden.Contains(parent.ObjectId));
            Assert.IsFalse(hidden.Contains(placement.ObjectId), "a folded row still draws");
        }

        // THE EARLY-OUT IS THE TRAP: it used to read one bool, and a mask missing a single bit folds
        // real rows while no exception has ever been written. Reading it as "nothing is folded" here
        // would return before the walk and hide nothing at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectHidden_PartialMissingABitWithNoExceptions_StillWalks()
        {
            var level = CreateLevel();
            var parent = Add(level, "parent", ObjectId.Null);
            var child = Add(level, "child", parent.ObjectId);

            var expansion = Partial(ObjectTypeMask.All & ~ObjectTypeMask.RectObject);
            Assert.AreEqual(0, expansion.ExceptionCount, "the case is about a mask, not an exception");

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, expansion, hidden);

            Assert.IsTrue(hidden.Contains(child.ObjectId));
            Assert.IsFalse(hidden.Contains(parent.ObjectId));
        }

        // A whole mask with no exceptions IS the case the early-out is for, and it has to keep
        // answering "nothing is hidden" rather than merely being fast.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectHidden_PartialWithEveryBit_HidesNothing()
        {
            var level = CreateLevel();
            var parent = Add(level, "parent", ObjectId.Null);
            Add(level, "child", parent.ObjectId);

            var hidden = new HashSet<ObjectId>();
            TimelineCollapseRules.CollectHidden(level.Game, Partial(ObjectTypeMask.All), hidden);

            Assert.AreEqual(0, hidden.Count);
        }

        // A mixed chain is where a per-kind base can go wrong in one direction only: the reveal has
        // to unfold a Rect ancestor whose bit is missing, and leave the Shape one it already shows.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ExpandAncestors_ThroughAMixedChain_UnfoldsOnlyWhatTheMaskHid()
        {
            var level = CreateLevel();
            var grandparent = Add(level, "grandparent", ObjectId.Null);

            var parent = new ShapeObject
            {
                ObjectId = level.Settings.GetNextObjectId(),
                Name = "parent",
                ParentObjectId = grandparent.ObjectId,
                Span = new FrameSpan(FrameRules.MinFrame, 100),
            };
            level.Game.Objects.Add(parent.ObjectId, parent);

            var child = Add(level, "child", parent.ObjectId);

            var expansion = Partial(ObjectTypeMask.ShapeObject);

            Assert.IsTrue(TimelineCollapseRules.ExpandAncestors(level.Game, child.ObjectId, expansion));

            Assert.IsTrue(IsExpanded(level.Game, expansion, grandparent.ObjectId));
            Assert.IsTrue(IsExpanded(level.Game, expansion, parent.ObjectId));
            Assert.AreEqual(1, expansion.ExceptionCount,
                "only the Rect ancestor disagreed with its kind's base");
        }

        // ==================== helpers ====================

        // THE TWO END RUNGS ARE WHAT THESE CASES ARE ABOUT, and on an end rung the mask answers the
        // same for every kind - which is why a fixture of plain RectObjects reads exactly as it did
        // while the base was one bool. The Partial rung has its own cases below.
        private static HierarchyExpansion ExpandedAll()
            => new(() => ObjectTypeMask.All, () => ExpansionMode.Expanded);

        private static HierarchyExpansion CollapsedAll()
            => new(() => ObjectTypeMask.All, () => ExpansionMode.Collapsed);

        private static HierarchyExpansion Partial(ObjectTypeMask mask)
            => new(() => mask, () => ExpansionMode.Partial);

        // Both go through the scope for the row's KIND, exactly as every production caller does.
        private static void Fold(IObjectScope scope, HierarchyExpansion expansion, ObjectId objectId,
            bool expanded)
        {
            Assert.IsTrue(scope.TryGetObject(objectId, out var obj), $"{objectId} is not in the scope");
            expansion.Set(objectId, obj.GetModelType(), expanded);
        }

        private static bool IsExpanded(IObjectScope scope, HierarchyExpansion expansion,
            ObjectId objectId)
            => TimelineCollapseRules.IsExpandedRow(scope, expansion, objectId);
    }
}
