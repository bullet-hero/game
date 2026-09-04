using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary>
    /// Active is inherited, exactly as Layer is summed - so the question "is this object actually in
    /// the level" is never answered by its own checkbox alone.
    /// </summary>
    public class ActiveMathTests
    {
        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static RectObject Add(TestScope scope, int id, bool active, int parentId = 0)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Active = active,
            };
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Root_TakesItsOwnFlag()
        {
            var scope = new TestScope();
            var on = Add(scope, 1, true);
            var off = Add(scope, 2, false);

            Assert.IsTrue(ActiveMath.IsActiveInHierarchy(on, scope));
            Assert.IsFalse(ActiveMath.IsActiveInHierarchy(off, scope));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void InactiveAncestor_HidesTheWholeSubtree()
        {
            var scope = new TestScope();
            Add(scope, 1, false);
            Add(scope, 2, true, parentId: 1);
            var grandChild = Add(scope, 3, true, parentId: 2);

            Assert.IsFalse(ActiveMath.IsActiveInHierarchy(grandChild, scope));
            Assert.IsFalse(ActiveMath.IsAncestryActive(grandChild, scope));
        }

        // The split the brief line depends on: an object switched off by hand is not the same state
        // as one switched off by something the inspector does not show.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OwnFlag_DoesNotAffectTheAncestryAnswer()
        {
            var scope = new TestScope();
            Add(scope, 1, true);
            var child = Add(scope, 2, false, parentId: 1);

            Assert.IsTrue(ActiveMath.IsAncestryActive(child, scope));
            Assert.IsFalse(ActiveMath.IsActiveInHierarchy(child, scope));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void UnresolvedParent_ReadsAsActive()
        {
            var scope = new TestScope();
            var orphan = Add(scope, 2, true, parentId: 99);

            Assert.IsTrue(ActiveMath.IsActiveInHierarchy(orphan, scope));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UnknownId_ReadsAsActive()
        {
            var scope = new TestScope();
            Add(scope, 1, false);

            Assert.IsTrue(ActiveMath.IsActiveInHierarchy(new ObjectId(42), scope));
        }

        // Author data can be cyclic (RuleParentObjectIdValid does not check for it yet), and a walk
        // that trusts it hangs the editor rather than reporting anything.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ParentCycle_Terminates()
        {
            var scope = new TestScope();
            var a = Add(scope, 1, true, parentId: 2);
            Add(scope, 2, true, parentId: 1);

            var result = false;
            Assert.DoesNotThrow(() => result = ActiveMath.IsActiveInHierarchy(a, scope));
            Assert.IsTrue(result);
        }
    }
}
