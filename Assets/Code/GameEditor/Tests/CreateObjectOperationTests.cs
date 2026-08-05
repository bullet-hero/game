using System.Collections.Generic;
using BH.GameEditor.Base;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // Layer is local-to-parent everywhere (see BH.Core.Utils.LayerMath) - FindFirstFreeLayer must
    // therefore avoid collisions on the EFFECTIVE (parent-composed) layer, not the raw local field.
    public class CreateObjectOperationTests
    {
        // Exposes CreateObjectOperation<>'s protected static FindFirstFreeLayer directly - it only
        // operates on an IObjectScope, no LevelState/native collections needed to test it. The
        // abstract members are never exercised by these tests, so minimal stand-ins suffice.
        private class TestOp : CreateObjectOperation<RectObject>
        {
            public static int TestFindFirstFreeLayer(IObjectScope scope, int startLayer, ObjectId parentId) =>
                FindFirstFreeLayer(scope, startLayer, parentId);

            protected override string NewObjectNamePrefix => "Test";
            protected override void UpdateCreatedObject(RectObject obj) { }
            public override string OperationNameKey => "test_op_CreateObjectOperationTests";
        }

        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static void AddObject(TestScope scope, int id, int layer, int parentId = 0)
        {
            var obj = new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Layer = layer,
            };
            scope.Objects.Add(obj.ObjectId, obj);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SameParent_RequestedLayerOccupied_PushesApart()
        {
            var scope = new TestScope();
            AddObject(scope, 1, 10, parentId: ObjectId.Null.value); // parent, effective layer 10
            AddObject(scope, 2, 5, parentId: 1); // sibling already at effective 10 + 5 = 15

            // Same parent (effective offset 10) requesting local 5 again would also land on
            // effective 15 - must be pushed to the next free local value.
            var localLayer = TestOp.TestFindFirstFreeLayer(scope, startLayer: 5, parentId: new ObjectId(1));

            Assert.AreEqual(6, localLayer); // effective 16 is the next free value under this parent
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DifferentParents_SameLocalLayer_DoesNotCollide()
        {
            var scope = new TestScope();
            AddObject(scope, 1, 0, parentId: ObjectId.Null.value); // parentA, effective 0
            AddObject(scope, 2, 100, parentId: ObjectId.Null.value); // parentB, effective 100
            AddObject(scope, 3, 5, parentId: 1); // child of parentA at effective 5

            // Same local layer (5) requested under a DIFFERENT parent (effective 100) lands on
            // effective 105 - must NOT be treated as colliding with the child at effective 5.
            var localLayer = TestOp.TestFindFirstFreeLayer(scope, startLayer: 5, parentId: new ObjectId(2));

            Assert.AreEqual(5, localLayer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DifferentParents_SameEffectiveLayer_StillCollides()
        {
            var scope = new TestScope();
            AddObject(scope, 1, 0, parentId: ObjectId.Null.value); // parentA, effective 0
            AddObject(scope, 2, 10, parentId: ObjectId.Null.value); // parentB, effective 10
            AddObject(scope, 3, 10, parentId: 1); // child of parentA at effective 0 + 10 = 10

            // Requesting local 0 under parentB lands on effective 10 too, coinciding with the
            // existing child of parentA at effective 10 - must be pushed to the next free value.
            var localLayer = TestOp.TestFindFirstFreeLayer(scope, startLayer: 0, parentId: new ObjectId(2));

            Assert.AreEqual(1, localLayer); // effective 11 is the next free value under parentB
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void NoParent_BehavesAsFlatCollisionSearch()
        {
            var scope = new TestScope();
            AddObject(scope, 1, 0, parentId: ObjectId.Null.value);

            var localLayer = TestOp.TestFindFirstFreeLayer(scope, startLayer: 0, parentId: ObjectId.Null);

            Assert.AreEqual(1, localLayer);
        }
    }
}
