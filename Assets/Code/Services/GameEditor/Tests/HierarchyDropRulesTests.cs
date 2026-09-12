using System.Collections.Generic;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// HierarchyDropRules - what dragging one row of the frame hierarchy onto another does. The
    /// refusals are what the fixture is mostly about: a drop that is accepted and then does nothing
    /// is indistinguishable, to the author, from a gesture the editor ignored.
    /// </summary>
    [TestFixture]
    public class HierarchyDropRulesTests
    {
        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static TestScope _scope;

        [SetUp]
        public void SetUp() => _scope = new TestScope();

        private static RectObject Add(int id, int parentId = ObjectId.NullValue)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
            };
            _scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        private static HierarchyDrop Resolve(int draggedId, int targetId, bool prefabMode = false)
            => HierarchyDropRules.Resolve(_scope, new ObjectId(draggedId), new ObjectId(targetId), prefabMode);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OntoAnotherRootObject_Reparents()
        {
            Add(1);
            Add(2);

            Assert.AreEqual(HierarchyDrop.Reparent, Resolve(1, 2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OntoEmptySpace_UnparentsOnlyWhatHasAParent()
        {
            Add(1);
            Add(2, 1);

            Assert.AreEqual(HierarchyDrop.Unparent, Resolve(2, ObjectId.NullValue));
            Assert.AreEqual(HierarchyDrop.Refused, Resolve(1, ObjectId.NullValue),
                "a root object dropped on empty space has nothing to lose");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OntoItself_IsRefused()
        {
            Add(1);

            Assert.AreEqual(HierarchyDrop.Refused, Resolve(1, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OntoTheParentItAlreadyHas_IsRefused()
        {
            Add(1);
            Add(2, 1);

            Assert.AreEqual(HierarchyDrop.Refused, Resolve(2, 1));
        }

        // The cycle case, and the one worth having a test for: the runtime walks a parent chain into
        // a fixed-size stack, so a cycle is silence rather than a crash.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_OntoItsOwnDescendant_IsRefused()
        {
            Add(1);
            Add(2, 1);
            Add(3, 2);

            Assert.AreEqual(HierarchyDrop.Refused, Resolve(1, 2));
            Assert.AreEqual(HierarchyDrop.Refused, Resolve(1, 3), "a grandchild is still inside it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resolve_PastTheDepthCap_IsRefused()
        {
            // One unbroken chain as long as the cap allows, plus a loose PAIR to drop onto its end.
            // It is the moved subtree HEIGHT that breaches the cap here, not the moved object: the
            // chain has exactly one level of headroom, so a lone object still fits and one carrying
            // a child of its own does not.
            for (var id = 1; id <= LevelRules.MaxObjectDepth; id++)
                Add(id, id == 1 ? ObjectId.NullValue : id - 1);

            var loose = LevelRules.MaxObjectDepth + 1;
            Add(loose);
            Add(loose + 1, loose);

            Assert.AreEqual(HierarchyDrop.Refused, Resolve(loose, LevelRules.MaxObjectDepth));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OntoTheCameraOrThePlayer_ReparentsOutsidePrefabMode()
        {
            Add(1);

            Assert.AreEqual(HierarchyDrop.Reparent, Resolve(1, ObjectId.Camera.value));
            Assert.AreEqual(HierarchyDrop.Reparent, Resolve(1, ObjectId.LocalPlayer.value));
        }

        // Both are level-runtime objects a template's inner object cannot reach, and
        // RuleParentObjectIdValid rejects them there - so the gesture must not offer them either.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OntoTheCameraInsidePrefabMode_IsRefused()
        {
            Add(1);

            Assert.AreEqual(HierarchyDrop.Refused, Resolve(1, ObjectId.Camera.value, prefabMode: true));
            Assert.AreEqual(HierarchyDrop.Refused, Resolve(1, ObjectId.LocalPlayer.value, prefabMode: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OntoAnInframeRow_IsRefused()
        {
            Add(1);

            Assert.AreEqual(HierarchyDrop.Refused, Resolve(1, ObjectId.MaxInframe.value));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_DraggingAReservedRow_IsRefused()
        {
            Add(1);

            Assert.AreEqual(HierarchyDrop.Refused, Resolve(ObjectId.Camera.value, 1),
                "the camera is a row, not content - it is never what moves");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsCarriedBy_IsTrueOnlyForSomethingInsideTheOther()
        {
            Add(1);
            Add(2, 1);
            Add(3);

            Assert.IsTrue(HierarchyDropRules.IsCarriedBy(_scope, new ObjectId(2), new ObjectId(1)));
            Assert.IsFalse(HierarchyDropRules.IsCarriedBy(_scope, new ObjectId(1), new ObjectId(2)));
            Assert.IsFalse(HierarchyDropRules.IsCarriedBy(_scope, new ObjectId(3), new ObjectId(1)));
            Assert.IsFalse(HierarchyDropRules.IsCarriedBy(_scope, new ObjectId(1), new ObjectId(1)));
        }
    }
}
