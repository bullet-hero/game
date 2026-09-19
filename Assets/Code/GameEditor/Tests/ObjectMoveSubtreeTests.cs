using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Operations.Objects;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    // WHY A MOVE IS A TRANSLATION AND NOT A RESYNC. A child's Span is authored in the same absolute
    // frames its parent's is, so moving only the parent leaves the children behind and
    // FrameSpanFitMath clips them - or drops them from the level entirely, with nothing said. What
    // makes it silent is that resyncing LevelState afterwards looks like the work was done: it
    // re-reads what the descendants play as, it does not retime them.
    //
    // Driven against a scope that is NOT level.Game, for CreationSpanTests' reason: every state
    // write is skipped unless the pinned scope is the level's own, so the model half runs with no
    // LevelState and no native collections behind it. What these pin is therefore the arithmetic
    // and the subtree rule, which is where the bug was.

    /// <summary> OpLevelObjectMove carrying its descendants: which ones travel, how far the gesture
    /// may go, and that Undo puts every one of them back. </summary>
    public class ObjectMoveSubtreeTests
    {
        private static readonly ObjectId ParentId = new(1);
        private static readonly ObjectId ChildId = new(2);
        private static readonly ObjectId GrandChildId = new(3);
        private static readonly ObjectId StrangerId = new(4);

        private sealed class Scope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static FrameSpan Span(int start, int duration) => new(start, duration);

        private static Scope Chain()
        {
            var scope = new Scope();
            Add(scope, ParentId, ObjectId.Null, Span(10, 60));
            Add(scope, ChildId, ParentId, Span(20, 30));
            Add(scope, GrandChildId, ChildId, Span(25, 10));
            Add(scope, StrangerId, ObjectId.Null, Span(10, 60));
            return scope;
        }

        private static void Add(Scope scope, ObjectId id, ObjectId parentId, FrameSpan span)
            => scope.Objects.Add(id, new RectObject { ObjectId = id, ParentObjectId = parentId, Span = span });

        private static void Move(Scope scope, ObjectId objectId, int deltaFrame, out OpLevelObjectMove operation)
        {
            var level = new Level();
            var levelState = default(LevelState);

            operation = new OpLevelObjectMove { TargetScope = scope };
            operation.Init(objectId, deltaFrame, 0);
            operation.Redo(level, null, ref levelState);
        }

        private static void Undo(OpLevelObjectMove operation)
        {
            var levelState = default(LevelState);
            operation.Undo(new Level(), null, ref levelState);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AMove_TakesTheWholeSubtreeWithIt()
        {
            var scope = Chain();

            Move(scope, ParentId, 15, out _);

            Assert.AreEqual(25, scope.Objects[ParentId].Span.StartFrame);
            Assert.AreEqual(35, scope.Objects[ChildId].Span.StartFrame);
            Assert.AreEqual(40, scope.Objects[GrandChildId].Span.StartFrame);
        }

        // The durations are what tell a carry from a fit: fitting a child into a moved parent would
        // stretch or crop it, and the author's own lengths would be gone.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ACarriedSpan_KeepsItsLength()
        {
            var scope = Chain();

            Move(scope, ParentId, -5, out _);

            Assert.AreEqual(30, scope.Objects[ChildId].Span.FrameDuration);
            Assert.AreEqual(10, scope.Objects[GrandChildId].Span.FrameDuration);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AnObjectOutsideTheSubtree_StaysWhereItIs()
        {
            var scope = Chain();

            Move(scope, ParentId, 15, out _);

            Assert.AreEqual(10, scope.Objects[StrangerId].Span.StartFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Undo_PutsEveryCarriedSpanBack()
        {
            var scope = Chain();
            // Authored outside its parent on purpose: an overhang is legal data, and a carry that
            // quietly repaired it would destroy the number the author typed.
            scope.Objects[GrandChildId].Span = Span(80, 10);

            Move(scope, ParentId, 15, out var operation);
            Undo(operation);

            Assert.AreEqual(10, scope.Objects[ParentId].Span.StartFrame);
            Assert.AreEqual(20, scope.Objects[ChildId].Span.StartFrame);
            Assert.AreEqual(80, scope.Objects[GrandChildId].Span.StartFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectCarried_ReturnsEveryDescendantAndNothingElse()
        {
            var buffer = new List<ObjectId>();

            OpLevelObjectMove.CollectCarried(Chain(), ParentId, buffer);

            CollectionAssert.AreEquivalent(new[] { ChildId, GrandChildId }, buffer);
        }

        // A materialized copy is not authored data at all - the next resync rebuilds it from the
        // template, and the placement's own span is what decides where it lands.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectCarried_LeavesAPlacementsOwnCopiesAlone()
        {
            var scope = new Scope();
            Add(scope, ParentId, ObjectId.Null, Span(10, 60));

            var placement = new PrefabObject { ObjectId = ChildId, ParentObjectId = ParentId, Span = Span(20, 30) };
            placement.ObjectIds[new ObjectId(77)] = GrandChildId;
            scope.Objects.Add(ChildId, placement);
            Add(scope, GrandChildId, ChildId, Span(25, 10));

            var buffer = new List<ObjectId>();
            OpLevelObjectMove.CollectCarried(scope, ParentId, buffer);

            CollectionAssert.AreEquivalent(new[] { ChildId }, buffer);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampDelta_IsDecidedByTheEarliestStartInTheSubtree()
        {
            var scope = Chain();
            // Earlier than its own parent, which is legal - and it is what stops the gesture, since
            // the whole subtree travels by one delta.
            scope.Objects[ChildId].Span = Span(4, 30);

            Assert.AreEqual(-3, OpLevelObjectMove.ClampDelta(scope, ParentId, -50,
                FrameRules.MinFrame, int.MaxValue));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampDelta_WithRoomToSpare_PassesTheDeltaThrough()
        {
            Assert.AreEqual(25, OpLevelObjectMove.ClampDelta(Chain(), ParentId, 25,
                FrameRules.MinFrame, int.MaxValue));
        }

        // A template bounds its content on both sides, unlike a level - the latest end in the
        // subtree is what stops a rightward drag there.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampDelta_HonoursAnUpperBound()
        {
            Assert.AreEqual(10, OpLevelObjectMove.ClampDelta(Chain(), ParentId, 50, 0, 80));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampDelta_WithNoLegalShiftAtAll_RefusesTheGesture()
        {
            // A subtree wider than the bounds allow: the two corrections would otherwise fight each
            // other into an arbitrary shift.
            Assert.AreEqual(0, OpLevelObjectMove.ClampDelta(Chain(), ParentId, 50, 20, 60));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsCarried_KnowsADescendantOfAnotherDraggedObject()
        {
            var scope = Chain();
            var dragged = new List<ObjectId> { ParentId, GrandChildId };

            Assert.IsTrue(OpLevelObjectMove.IsCarried(scope, GrandChildId, dragged));
            Assert.IsFalse(OpLevelObjectMove.IsCarried(scope, ParentId, dragged));
            Assert.IsFalse(OpLevelObjectMove.IsCarried(scope, StrangerId,
                new List<ObjectId> { ParentId, StrangerId }));
        }
    }
}