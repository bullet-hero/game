using BH.Core.Utils;
using BH.SDK.Models.Game;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The depth cap is enforced in two unrelated places (reparenting in GameEditor, prefab
    // materialization in Core), and both are refusals an author sees only as "nothing happened" -
    // so the math deciding it has to be right on its own, independent of either call site.
    public class HierarchyMathTests
    {
        private static GameLevel CreateScope() => new();

        private static RectObject AddObject(GameLevel scope, int id, int parentId)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = parentId == 0 ? ObjectId.Null : new ObjectId(parentId),
                Name = $"obj_{id}",
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        /// <summary> A chain of `length` objects, each parented to the previous one, ids 1..length. </summary>
        private static GameLevel CreateChain(int length)
        {
            var scope = CreateScope();
            for (var i = 1; i <= length; i++) AddObject(scope, i, i - 1);
            return scope;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetDepth_CountsTheChainIncludingTheObjectItself()
        {
            var scope = CreateChain(3);

            Assert.AreEqual(1, HierarchyMath.GetDepth(scope, new ObjectId(1)), "root-level object");
            Assert.AreEqual(2, HierarchyMath.GetDepth(scope, new ObjectId(2)));
            Assert.AreEqual(3, HierarchyMath.GetDepth(scope, new ObjectId(3)));
            Assert.AreEqual(0, HierarchyMath.GetDepth(scope, ObjectId.Null), "the scope root itself");
        }

        // A cycle is author data the per-property rules do not catch (LevelGraphAnalyzer does,
        // separately) - it must read as "too deep" here rather than hang.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetDepth_CyclicChain_ReportsMinusOneInsteadOfHanging()
        {
            var scope = CreateScope();
            var a = AddObject(scope, 1, 2);
            var b = AddObject(scope, 2, 1);

            Assert.AreEqual(-1, HierarchyMath.GetDepth(scope, a.ObjectId));
            Assert.AreEqual(-1, HierarchyMath.GetDepth(scope, b.ObjectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetSubtreeHeight_MeasuresTheLongestBranchBelow()
        {
            var scope = CreateChain(4);

            Assert.AreEqual(3, HierarchyMath.GetSubtreeHeight(scope, new ObjectId(1)));
            Assert.AreEqual(1, HierarchyMath.GetSubtreeHeight(scope, new ObjectId(3)));
            Assert.AreEqual(0, HierarchyMath.GetSubtreeHeight(scope, new ObjectId(4)), "a leaf");
        }

        // Moving a deep SUBTREE is what breaches the cap - the moved object alone would fit.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void WouldExceedDepth_Reparent_CountsTheMovedSubtreesHeight()
        {
            // A chain one longer than the cap: its last object already has MaxObjectDepth ancestors.
            var scope = CreateChain(LevelRules.MaxObjectDepth + 1);
            var loose = AddObject(scope, LevelRules.MaxObjectDepth + 100, 0);

            Assert.IsTrue(HierarchyMath.WouldExceedDepth(scope, loose.ObjectId,
                new ObjectId(LevelRules.MaxObjectDepth + 1)), "one level too far");
            Assert.IsFalse(HierarchyMath.WouldExceedDepth(scope, loose.ObjectId,
                new ObjectId(LevelRules.MaxObjectDepth)), "exactly at the cap still fits");

            // The same target, but now with a two-object subtree hanging off the moved object - the
            // height is what breaches it.
            AddObject(scope, LevelRules.MaxObjectDepth + 101, LevelRules.MaxObjectDepth + 100);
            Assert.IsTrue(HierarchyMath.WouldExceedDepth(scope, loose.ObjectId,
                new ObjectId(LevelRules.MaxObjectDepth)));
        }

        // The measured-height overload is what a parent picker filters its rows with - it asks about
        // one moved subtree against every candidate parent, so it may not re-measure per candidate.
        // It has to answer exactly what the pair overload answers, or the rows offered and the
        // operation's own refusal would disagree.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void WouldExceedDepth_MeasuredHeight_AgreesWithTheMovedObjectOverload()
        {
            var scope = CreateChain(LevelRules.MaxObjectDepth + 1);
            var loose = AddObject(scope, LevelRules.MaxObjectDepth + 100, 0);
            AddObject(scope, LevelRules.MaxObjectDepth + 101, LevelRules.MaxObjectDepth + 100);

            var height = HierarchyMath.GetSubtreeHeight(scope, loose.ObjectId);
            Assert.AreEqual(1, height);

            for (var id = 1; id <= LevelRules.MaxObjectDepth + 1; id++)
            {
                var parentId = new ObjectId(id);
                Assert.AreEqual(HierarchyMath.WouldExceedDepth(scope, loose.ObjectId, parentId),
                    HierarchyMath.WouldExceedDepth(scope, parentId, height), $"parent {id}");
            }

            Assert.IsFalse(HierarchyMath.WouldExceedDepth(scope, ObjectId.Null, height),
                "the scope root always fits");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetTemplateDepth_TreatsNullAndPrefabRootAsTheTemplateRoot()
        {
            var template = new Prefab { PrefabId = new PrefabId(System.Guid.NewGuid()) };

            var root = new RectObject { ObjectId = new ObjectId(1), ParentObjectId = ObjectId.Null };
            var alsoRoot = new RectObject { ObjectId = new ObjectId(2), ParentObjectId = ObjectId.PrefabRoot };
            var child = new RectObject { ObjectId = new ObjectId(3), ParentObjectId = new ObjectId(2) };
            template.Objects.Add(root.ObjectId, root);
            template.Objects.Add(alsoRoot.ObjectId, alsoRoot);
            template.Objects.Add(child.ObjectId, child);

            Assert.AreEqual(1, HierarchyMath.GetTemplateDepth(template));
        }

        // The template's own depth stacks onto the placement's - which is how prefab materialization
        // can breach a cap nothing about the placement alone would suggest.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void WouldExceedDepth_Materialize_StacksTemplateDepthOntoThePlacement()
        {
            // Placed so that a copy of a template ROOT object lands exactly on the cap.
            var scope = CreateChain(LevelRules.MaxObjectDepth - 1);

            var placement = new PrefabObject
            {
                ObjectId = new ObjectId(500),
                ParentObjectId = new ObjectId(LevelRules.MaxObjectDepth - 1),
            };
            scope.Objects.Add(placement.ObjectId, placement);

            var flat = new Prefab { PrefabId = new PrefabId(System.Guid.NewGuid()) };
            var only = new RectObject { ObjectId = new ObjectId(1), ParentObjectId = ObjectId.PrefabRoot };
            flat.Objects.Add(only.ObjectId, only);
            Assert.IsFalse(HierarchyMath.WouldExceedDepth(scope, placement, flat), "one level of copies fits");

            var nested = new Prefab { PrefabId = new PrefabId(System.Guid.NewGuid()) };
            var inner = new RectObject { ObjectId = new ObjectId(1), ParentObjectId = ObjectId.PrefabRoot };
            var innerChild = new RectObject { ObjectId = new ObjectId(2), ParentObjectId = new ObjectId(1) };
            nested.Objects.Add(inner.ObjectId, inner);
            nested.Objects.Add(innerChild.ObjectId, innerChild);
            Assert.IsTrue(HierarchyMath.WouldExceedDepth(scope, placement, nested),
                "the template's own child is the level that no longer fits");
        }
    }
}