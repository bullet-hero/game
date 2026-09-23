using System.Collections.Generic;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // The index is the linear scan answered in O(1), so the scan is the oracle: every id in a scope,
    // and one that is in no scope at all, must get the same owner from both. A disagreement is not a
    // slow path - it is an override recorded on, or a tint drawn for, the wrong placement.

    public class PlacementOwnerIndexTests
    {
        private sealed class TestScope : IObjectScope
        {
            public Dictionary<ObjectId, RectObject> Objects { get; set; } = new();
        }

        private static void AddPlain(TestScope scope, int id) =>
            scope.Objects.Add(new ObjectId(id), new RectObject { ObjectId = new ObjectId(id) });

        private static void AddPlacement(TestScope scope, int id, params int[] copyIds)
        {
            var placement = new PrefabObject { ObjectId = new ObjectId(id) };
            for (var i = 0; i < copyIds.Length; i++)
                placement.ObjectIds[new ObjectId(i + 1)] = new ObjectId(copyIds[i]);
            scope.Objects.Add(placement.ObjectId, placement);
        }

        // Plain objects, two placements with their copies, and a NESTED placement that is itself a
        // copy of the first one while owning copies of its own - the case where both lookups have to
        // agree on which placement answers.
        private static TestScope BuildScope()
        {
            var scope = new TestScope();
            AddPlain(scope, 1);
            AddPlain(scope, 2);

            AddPlacement(scope, 10, 11, 12, 13);
            AddPlain(scope, 11);
            AddPlain(scope, 12);
            AddPlacement(scope, 13, 14);
            AddPlain(scope, 14);

            AddPlacement(scope, 20, 21);
            AddPlain(scope, 21);
            return scope;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryGetOwner_AgreesWithTheLinearScan_ForEveryId()
        {
            var scope = BuildScope();
            var index = new PlacementOwnerIndex();
            index.Build(scope);

            var ids = new List<ObjectId>(scope.Objects.Keys) { new(999) };
            foreach (var id in ids)
            {
                var scanned = PrefabMaterializer.TryFindOwningPlacement(scope, id, null, out var scanOwner);
                var indexed = index.TryGetOwner(id, out var indexOwner);

                Assert.AreEqual(scanned, indexed, $"found/not found differs for {id.value}");
                Assert.AreSame(scanOwner, indexOwner, $"owner differs for {id.value}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryFindOwningPlacement_WithAnIndexOfAnotherScope_FallsBackToTheScan()
        {
            var scope = BuildScope();
            var other = new PlacementOwnerIndex();
            other.Build(new TestScope());

            Assert.IsTrue(PrefabMaterializer.TryFindOwningPlacement(scope, new ObjectId(21), other, out var owner),
                "an index built for a different scope must not answer for this one");
            Assert.AreEqual(new ObjectId(20), owner.ObjectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_OnANullScope_IsEmpty()
        {
            var index = new PlacementOwnerIndex();
            index.Build(null);

            Assert.IsFalse(index.TryGetOwner(new ObjectId(1), out _));
            Assert.IsNull(index.Scope);
        }
    }
}
