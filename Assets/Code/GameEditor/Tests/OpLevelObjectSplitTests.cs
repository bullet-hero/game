using System.Collections.Generic;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // WHAT SCISSORS MAY REACH, and the two answers differ. A MATERIALIZED CHILD is refused: it is
    // rebuilt from its template on the next Resync and an override is keyed by the TEMPLATE-inner
    // id, which a brand-new second half can never have. A PLACEMENT is allowed - its two halves are
    // one template read from two in-points (PrefabObject.PlacementOffset), so the cut needs no
    // template edit at all; PlacementSplitTests is where that half is pinned. The rule is asked
    // BEFORE the gesture is offered, so a refusal never becomes an undo step that does nothing.
    public class OpLevelObjectSplitTests
    {
        private sealed class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static RectObject Add(TestScope scope, RectObject obj, int id, int parentId = 0)
        {
            obj.ObjectId = new ObjectId(id);
            obj.ParentObjectId = new ObjectId(parentId);
            obj.Span = new FrameSpan(1, 20);
            scope.Objects.Add(obj.ObjectId, obj);
            return obj;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CanCut_AnOrdinaryObject_IsAllowed()
        {
            var scope = new TestScope();
            Add(scope, new ShapeObject(), 1);

            Assert.IsTrue(OpLevelObjectSplit.CanCut(scope, new ObjectId(1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CanCut_APlacement_IsAllowed()
        {
            var scope = new TestScope();
            var placement = (PrefabObject)Add(scope, new PrefabObject(), 1);
            placement.PrefabId = PrefabId.NewGuid();

            Assert.IsTrue(OpLevelObjectSplit.CanCut(scope, placement.ObjectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CanCut_AMaterializedChild_IsRefused()
        {
            var scope = new TestScope();
            var placement = (PrefabObject)Add(scope, new PrefabObject(), 1);
            placement.PrefabId = PrefabId.NewGuid();
            Add(scope, new ShapeObject(), 2, parentId: 1);
            placement.ObjectIds[new ObjectId(7)] = new ObjectId(2);

            Assert.IsFalse(OpLevelObjectSplit.CanCut(scope, new ObjectId(2)));
        }

        // An id the scope does not hold is "no" rather than "yes": the caller is about to run an
        // operation against it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CanCut_AnUnknownId_IsRefused()
        {
            Assert.IsFalse(OpLevelObjectSplit.CanCut(new TestScope(), new ObjectId(99)));
            Assert.IsFalse(OpLevelObjectSplit.CanCut(null, new ObjectId(1)));
        }
    }
}
