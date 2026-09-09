using System.Collections.Generic;
using System.Linq;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // THE INSPECTOR'S WHOLE ROUTING, AND THE ONE PART OF IT THAT NEEDS NO PANEL. Which foldouts the
    // Object tab shows is decided here, and two of the decisions look like details until the case
    // that makes them matter turns up:
    //
    //   A MIXED SELECTION KEEPS EVERY TYPE'S BUCKET. Three shapes and one text object show the
    //     shared Rect fields over all four, the shape foldout over the three and the text foldout
    //     over the one. Collapsing to "uniform selections only" is the obvious alternative and
    //     silently removes the shape editors from the commonest mixed selection there is.
    //
    //   AN ID THAT NO LONGER RESOLVES IS SKIPPED, NOT REPORTED. A raw canvas click resolves against
    //     what is RENDERED, which can legitimately not exist in the active scope - an inner template
    //     object while Prefab Mode is off, most obviously. Throwing there would make clicking the
    //     viewport a crash.
    //
    // The type is read off the MODEL and never off LevelState.Instances.ObjectTypes, for the same
    // reason: an inner template object selected inside Prefab Mode has no LevelState entry at all.
    // That is not directly checkable here (this fixture has no LevelState), but it is why `Split`
    // takes a scope and not a state, and the shape of these tests follows from it.

    /// <summary> SelectionBuckets.Split/Typed: a heterogeneous selection keeps every bucket, buffers
    /// are reused rather than reallocated, and an unresolvable id is skipped. </summary>
    public class SelectionBucketsTests
    {
        private sealed class Scope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static ObjectId Id(int value) => new(value);

        private static Scope WithObjects(params RectObject[] objects)
        {
            var scope = new Scope();
            foreach (var obj in objects) scope.Objects.Add(obj.ObjectId, obj);
            return scope;
        }

        private static T Object<T>(int id) where T : RectObject, new()
            => new() { ObjectId = Id(id), Name = typeof(T).Name + id };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_AHomogeneousSelection_FillsOneBucketAndTheWholeList()
        {
            var scope = WithObjects(Object<ShapeObject>(1), Object<ShapeObject>(2));
            var all = new List<RectObject>();
            var byType = new Dictionary<ObjectType, List<RectObject>>();

            SelectionBuckets.Split(scope, new[] { Id(1), Id(2) }, all, byType);

            Assert.AreEqual(2, all.Count);
            Assert.AreEqual(2, byType[ObjectType.ShapeObject].Count);
        }

        // The one this file exists for.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_AMixedSelection_KeepsEveryTypesBucketRatherThanCollapsing()
        {
            var scope = WithObjects(
                Object<ShapeObject>(1), Object<ShapeObject>(2), Object<ShapeObject>(3),
                Object<TextObject>(4));

            var all = new List<RectObject>();
            var byType = new Dictionary<ObjectType, List<RectObject>>();

            SelectionBuckets.Split(scope, new[] { Id(1), Id(2), Id(3), Id(4) }, all, byType);

            Assert.AreEqual(4, all.Count, "the shared Rect fields apply to every one of them");
            Assert.AreEqual(3, byType[ObjectType.ShapeObject].Count);
            Assert.AreEqual(1, byType[ObjectType.TextObject].Count);
        }

        // Clicking the viewport resolves against what is drawn, which is not always what the active
        // scope holds - so this is an ordinary case, not an error one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_AnIdTheScopeDoesNotHold_IsSkippedRatherThanThrown()
        {
            var scope = WithObjects(Object<ShapeObject>(1));
            var all = new List<RectObject>();
            var byType = new Dictionary<ObjectType, List<RectObject>>();

            Assert.DoesNotThrow(() =>
                SelectionBuckets.Split(scope, new[] { Id(1), Id(99) }, all, byType));

            Assert.AreEqual(1, all.Count);
            Assert.AreEqual(Id(1), all[0].ObjectId);
        }

        // Both buffers are the caller's own and are reused every time the selection changes, so a
        // Split that appended instead of clearing would grow the inspector's idea of the selection
        // with every click.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_ClearsWhateverTheBuffersHeldBefore()
        {
            var scope = WithObjects(Object<ShapeObject>(1), Object<TextObject>(2));
            var all = new List<RectObject>();
            var byType = new Dictionary<ObjectType, List<RectObject>>();

            SelectionBuckets.Split(scope, new[] { Id(1), Id(2) }, all, byType);
            SelectionBuckets.Split(scope, new[] { Id(1) }, all, byType);

            Assert.AreEqual(1, all.Count, "the previous selection was appended to rather than replaced");
            Assert.AreEqual(1, byType[ObjectType.ShapeObject].Count);
            CollectionAssert.IsEmpty(byType[ObjectType.TextObject],
                "a bucket the new selection does not fill must be emptied, not left standing");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Split_WithNoScopeOrNoIds_LeavesEmptyBuffers()
        {
            var all = new List<RectObject> { Object<ShapeObject>(1) };
            var byType = new Dictionary<ObjectType, List<RectObject>>
            {
                [ObjectType.ShapeObject] = new() { Object<ShapeObject>(1) },
            };

            SelectionBuckets.Split(null, new[] { Id(1) }, all, byType);
            CollectionAssert.IsEmpty(all);
            CollectionAssert.IsEmpty(byType[ObjectType.ShapeObject]);

            SelectionBuckets.Split(WithObjects(Object<ShapeObject>(1)), null, all, byType);
            CollectionAssert.IsEmpty(all);
        }

        // Never null is the contract, because the caller feeds the result straight into a foldout's
        // bind loop - a null there is a null-ref one frame after a selection changes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Typed_ForATypeWithNoBucket_IsAnEmptyListRatherThanNull()
        {
            var byType = new Dictionary<ObjectType, List<RectObject>>();
            var reuse = new List<ShapeObject> { Object<ShapeObject>(9) };

            var result = SelectionBuckets.Typed(byType, ObjectType.ShapeObject, reuse);

            Assert.IsNotNull(result);
            CollectionAssert.IsEmpty(result, "the reused buffer kept its previous contents");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Typed_NarrowsTheBucketToTheRequestedSubtype()
        {
            var scope = WithObjects(Object<ShapeObject>(1), Object<TextObject>(2));
            var all = new List<RectObject>();
            var byType = new Dictionary<ObjectType, List<RectObject>>();

            SelectionBuckets.Split(scope, new[] { Id(1), Id(2) }, all, byType);

            var shapes = SelectionBuckets.Typed(byType, ObjectType.ShapeObject, new List<ShapeObject>());
            var texts = SelectionBuckets.Typed(byType, ObjectType.TextObject, new List<TextObject>());

            Assert.AreEqual(1, shapes.Count);
            Assert.AreEqual(Id(1), shapes[0].ObjectId);
            Assert.AreEqual(1, texts.Count);
            Assert.AreEqual(Id(2), texts[0].ObjectId);
        }

        // The order the ids arrive in is the order the author picked them, and the inspector shows
        // fields in that order - a Split that reordered would shuffle the panel on every click.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_KeepsTheSelectionOrder()
        {
            var scope = WithObjects(Object<ShapeObject>(1), Object<ShapeObject>(2), Object<ShapeObject>(3));
            var all = new List<RectObject>();
            var byType = new Dictionary<ObjectType, List<RectObject>>();

            SelectionBuckets.Split(scope, new[] { Id(3), Id(1), Id(2) }, all, byType);

            CollectionAssert.AreEqual(new[] { Id(3), Id(1), Id(2) },
                all.Select(obj => obj.ObjectId).ToList());
        }
    }
}
