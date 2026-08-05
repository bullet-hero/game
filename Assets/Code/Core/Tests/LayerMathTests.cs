using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    public class LayerMathTests
    {
        private class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static RectObject MakeObject(int id, int layer, int parentId = 0)
        {
            return new RectObject
            {
                ObjectId = new ObjectId(id),
                ParentObjectId = new ObjectId(parentId),
                Layer = layer,
            };
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetGlobalLayer_NoParent_ReturnsOwnLayer()
        {
            var scope = new TestScope();
            var obj = MakeObject(1, 5, parentId: ObjectId.Null.value);
            scope.Objects.Add(obj.ObjectId, obj);

            Assert.AreEqual(5, LayerMath.GetGlobalLayer(obj, scope));
            Assert.AreEqual(5, LayerMath.GetGlobalLayer(obj.ObjectId, scope));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetGlobalLayer_SingleParent_SumsBoth()
        {
            var scope = new TestScope();
            var parent = MakeObject(1, 10, parentId: ObjectId.Null.value);
            var child = MakeObject(2, 5, parentId: 1);
            scope.Objects.Add(parent.ObjectId, parent);
            scope.Objects.Add(child.ObjectId, child);

            Assert.AreEqual(15, LayerMath.GetGlobalLayer(child, scope));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetGlobalLayer_MultiLevelChain_SumsCumulatively()
        {
            var scope = new TestScope();
            var a = MakeObject(1, 10, parentId: ObjectId.Null.value);
            var b = MakeObject(2, 20, parentId: 1);
            var c = MakeObject(3, 30, parentId: 2);
            var d = MakeObject(4, 40, parentId: 3);
            scope.Objects.Add(a.ObjectId, a);
            scope.Objects.Add(b.ObjectId, b);
            scope.Objects.Add(c.ObjectId, c);
            scope.Objects.Add(d.ObjectId, d);

            Assert.AreEqual(10, LayerMath.GetGlobalLayer(a, scope));
            Assert.AreEqual(30, LayerMath.GetGlobalLayer(b, scope));
            Assert.AreEqual(60, LayerMath.GetGlobalLayer(c, scope));
            Assert.AreEqual(100, LayerMath.GetGlobalLayer(d, scope));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetGlobalLayer_ParentUnresolvableInScope_ContributesZero()
        {
            var scope = new TestScope();
            // ParentObjectId = PrefabRoot - only meaningful inside a Prefab template, never a key
            // in Objects - the walk must terminate here contributing nothing more, exactly like a
            // template's own top-level object ("root = 0", see LayerMath's own doc comment).
            var obj = MakeObject(1, 7, parentId: ObjectId.PrefabRoot.value);
            scope.Objects.Add(obj.ObjectId, obj);

            Assert.AreEqual(7, LayerMath.GetGlobalLayer(obj, scope));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetGlobalLayer_ObjectIdOverload_UnresolvableId_ReturnsZero()
        {
            var scope = new TestScope();

            Assert.AreEqual(0, LayerMath.GetGlobalLayer(new ObjectId(999), scope));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetGlobalLayer_ParentCycle_TerminatesInsteadOfHanging()
        {
            var scope = new TestScope();
            var a = MakeObject(1, 10, parentId: 2);
            var b = MakeObject(2, 20, parentId: 1);
            scope.Objects.Add(a.ObjectId, a);
            scope.Objects.Add(b.ObjectId, b);

            int result = 0;
            Assert.DoesNotThrow(() => result = LayerMath.GetGlobalLayer(a, scope));
            // Not asserting the exact sum (depends on the guard's cutoff point) - only that a cycle
            // can't hang or throw.
            Assert.IsTrue(result >= a.Layer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetGlobalLayer_BothOverloads_AgreeForSameObject()
        {
            var scope = new TestScope();
            var parent = MakeObject(1, 10, parentId: ObjectId.Null.value);
            var child = MakeObject(2, 5, parentId: 1);
            scope.Objects.Add(parent.ObjectId, parent);
            scope.Objects.Add(child.ObjectId, child);

            Assert.AreEqual(LayerMath.GetGlobalLayer(child, scope), LayerMath.GetGlobalLayer(child.ObjectId, scope));
        }
    }
}
