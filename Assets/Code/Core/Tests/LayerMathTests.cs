using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;
using Unity.Collections;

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

        // The native overload is what BuildInstancesJob keys randomness by, so it has to agree with
        // the managed one object for object - a disagreement would mean a level's randomness differs
        // between the editor's own idea of a layer and what actually plays.

        private static void FillNative(IObjectScope scope,
            out NativeHashMap<ObjectId, ObjectId> parents, out NativeHashMap<ObjectId, float> layers)
        {
            parents = new NativeHashMap<ObjectId, ObjectId>(scope.Objects.Count, Allocator.Temp);
            layers = new NativeHashMap<ObjectId, float>(scope.Objects.Count, Allocator.Temp);

            foreach (var pair in scope.Objects)
            {
                parents.Add(pair.Key, pair.Value.ParentObjectId);
                layers.Add(pair.Key, pair.Value.Layer);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalLayer_Native_MatchesManagedOverChain()
        {
            var scope = new TestScope();
            var a = MakeObject(1, 10, parentId: ObjectId.Null.value);
            var b = MakeObject(2, 20, parentId: 1);
            var c = MakeObject(3, 30, parentId: 2);
            scope.Objects.Add(a.ObjectId, a);
            scope.Objects.Add(b.ObjectId, b);
            scope.Objects.Add(c.ObjectId, c);

            FillNative(scope, out var parents, out var layers);
            try
            {
                Assert.AreEqual(10f, LayerMath.GetGlobalLayer(a.ObjectId, parents, layers));
                Assert.AreEqual(30f, LayerMath.GetGlobalLayer(b.ObjectId, parents, layers));
                Assert.AreEqual(60f, LayerMath.GetGlobalLayer(c.ObjectId, parents, layers));

                Assert.AreEqual(LayerMath.GetGlobalLayer(c, scope), LayerMath.GetGlobalLayer(c.ObjectId, parents, layers));
            }
            finally
            {
                parents.Dispose();
                layers.Dispose();
            }
        }

        // Two children carrying the SAME local layer under different parents: the whole reason
        // randomness keys off the effective layer instead of the authored one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalLayer_Native_SameLocalLayerUnderDifferentParents_Differs()
        {
            var scope = new TestScope();
            var parentA = MakeObject(1, 10, parentId: ObjectId.Null.value);
            var parentB = MakeObject(2, 100, parentId: ObjectId.Null.value);
            var childA = MakeObject(3, 5, parentId: 1);
            var childB = MakeObject(4, 5, parentId: 2);
            scope.Objects.Add(parentA.ObjectId, parentA);
            scope.Objects.Add(parentB.ObjectId, parentB);
            scope.Objects.Add(childA.ObjectId, childA);
            scope.Objects.Add(childB.ObjectId, childB);

            FillNative(scope, out var parents, out var layers);
            try
            {
                Assert.AreNotEqual(LayerMath.GetGlobalLayer(childA.ObjectId, parents, layers),
                    LayerMath.GetGlobalLayer(childB.ObjectId, parents, layers));
            }
            finally
            {
                parents.Dispose();
                layers.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalLayer_Native_UnknownId_ReturnsZero()
        {
            var scope = new TestScope();
            var a = MakeObject(1, 10, parentId: ObjectId.Null.value);
            scope.Objects.Add(a.ObjectId, a);

            FillNative(scope, out var parents, out var layers);
            try
            {
                Assert.AreEqual(0f, LayerMath.GetGlobalLayer(new ObjectId(999), parents, layers));
            }
            finally
            {
                parents.Dispose();
                layers.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalLayer_Native_ParentCycle_TerminatesInsteadOfHanging()
        {
            var scope = new TestScope();
            var a = MakeObject(1, 1, parentId: 2);
            var b = MakeObject(2, 1, parentId: 1);
            scope.Objects.Add(a.ObjectId, a);
            scope.Objects.Add(b.ObjectId, b);

            FillNative(scope, out var parents, out var layers);
            try
            {
                var result = 0f;
                Assert.DoesNotThrow(() => result = LayerMath.GetGlobalLayer(a.ObjectId, parents, layers));
                Assert.Greater(result, 0f);
            }
            finally
            {
                parents.Dispose();
                layers.Dispose();
            }
        }

        // ==================== FindFirstFreeLayer and the template root ====================

        // A TEMPLATE'S ROOT OCCUPIES A LANE AND IS NOT IN Objects. It is a field (see Prefab.Root),
        // so a search that swept the dictionary alone reported its lane free - and the Prefab
        // timeline draws the root on exactly that lane, so every object created inside a template
        // was stacked on top of the root's own row.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindFirstFreeLayer_InsideATemplate_SkipsTheRootsOwnLane()
        {
            var template = new Prefab { Root = { Span = new FrameSpan(FrameRules.MinFrame, 100) } };

            var layer = LayerMath.FindFirstFreeLayer(template, ValueRules.DefaultLayer, ObjectId.Null,
                new FrameSpan(FrameRules.MinFrame, 100));

            Assert.AreEqual(1, layer);
        }

        // The root's span is the template's whole timeline, so it is asked about like everything else
        // rather than counted unconditionally - a window outside it occupies nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindFirstFreeLayer_PastTheEndOfATemplate_LeavesLaneZeroFree()
        {
            var template = new Prefab { Root = { Span = new FrameSpan(FrameRules.MinFrame, 100) } };

            var layer = LayerMath.FindFirstFreeLayer(template, ValueRules.DefaultLayer, ObjectId.Null,
                new FrameSpan(500, 10));

            Assert.AreEqual(ValueRules.DefaultLayer, layer);
        }

        // THE LEVEL IS UNAFFECTED - there is no root object there, and lane zero of an empty scope
        // is free exactly as it was.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindFirstFreeLayer_OutsideATemplate_LeavesLaneZeroFree()
        {
            var scope = new TestScope();

            var layer = LayerMath.FindFirstFreeLayer(scope, ValueRules.DefaultLayer, ObjectId.Null,
                new FrameSpan(FrameRules.MinFrame, 100));

            Assert.AreEqual(ValueRules.DefaultLayer, layer);
        }

        // WHAT IS FOLDED AWAY DOES NOT PUSH A NEW OBJECT DOWN. The timeline hands its own hidden
        // set over on a create, and those lanes count as free: the rows are not drawn, so a
        // search that counted them climbed over lanes that look empty and dropped the object
        // below a folded prefab in blank space.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindFirstFreeLayer_AnIgnoredObjectsLane_IsOffered()
        {
            var scope = new TestScope();
            var hidden = MakeObject(1, ValueRules.DefaultLayer);
            hidden.Span = new FrameSpan(FrameRules.MinFrame, 100);
            scope.Objects.Add(hidden.ObjectId, hidden);

            var window = new FrameSpan(FrameRules.MinFrame, 100);

            var taken = LayerMath.FindFirstFreeLayer(scope, ValueRules.DefaultLayer, ObjectId.Null, window);
            var offered = LayerMath.FindFirstFreeLayer(scope, ValueRules.DefaultLayer, ObjectId.Null,
                window, new[] { hidden.ObjectId });

            Assert.AreEqual(ValueRules.DefaultLayer + 1, taken, "with nothing ignored the lane is taken");
            Assert.AreEqual(ValueRules.DefaultLayer, offered, "ignored, the same lane is offered");
        }

        // Only what is NAMED is ignored - an unrelated object on the next lane still occupies it,
        // so a partial fold cannot silently open the whole column.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindFirstFreeLayer_IgnoresOnlyWhatItIsGiven()
        {
            var scope = new TestScope();
            var window = new FrameSpan(FrameRules.MinFrame, 100);

            var hidden = MakeObject(1, ValueRules.DefaultLayer);
            hidden.Span = window;
            scope.Objects.Add(hidden.ObjectId, hidden);

            var visible = MakeObject(2, ValueRules.DefaultLayer + 1);
            visible.Span = window;
            scope.Objects.Add(visible.ObjectId, visible);

            var layer = LayerMath.FindFirstFreeLayer(scope, ValueRules.DefaultLayer + 1, ObjectId.Null,
                window, new[] { hidden.ObjectId });

            Assert.AreEqual(ValueRules.DefaultLayer + 2, layer);
        }
    }
}
