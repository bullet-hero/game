using System.Collections.Generic;
using System.Linq;
using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelineOcclusion - which clips nothing would show, and the draw order that decides it.
    ///
    /// Two things are worth pinning beyond the arithmetic. The order puts a WIDER clip UNDER a
    /// narrower one, so a single occluder can never cover a wider candidate: everything culled here
    /// is either an exact-span duplicate or a clip paved over by several narrower ones above it.
    /// And the cover test is deliberately conservative - CornerClearancePx of slack at each end,
    /// because a clip's container is rounded - so several cases below assert that something is NOT
    /// culled although a perfect test would have culled it.
    /// </summary>
    [TestFixture]
    public class TimelineOcclusionTests
    {
        private const int Lane = 0;

        private static TimelineOcclusionItem Item(int id, float left, float right, int lane = Lane,
            bool isElement = true, bool pinned = false, bool occludes = true) => new()
        {
            Id = id,
            Lane = lane,
            LeftPx = left,
            RightPx = right,
            IsElement = isElement,
            Pinned = pinned,
            Occludes = occludes,
        };

        private static HashSet<int> Cull(params TimelineOcclusionItem[] items)
        {
            var list = new List<TimelineOcclusionItem>(items);
            var culled = new HashSet<int>();
            TimelineOcclusion.Cull(list, culled);
            return culled;
        }

        private static List<int> Order(params TimelineOcclusionItem[] items)
        {
            var list = new List<TimelineOcclusionItem>(items);
            TimelineOcclusion.Cull(list, new HashSet<int>());
            return list.Select(i => i.Id).ToList();
        }

        // An identical span hides its twin completely - the arcs of the two rounded corners land in
        // exactly the same places - and this is the case the whole sweep exists for.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IdenticalSpans_LeaveOnlyTheTopOne()
        {
            var items = Enumerable.Range(0, 10).Select(i => Item(i, 10f, 90f)).ToArray();

            var culled = Cull(items);

            Assert.That(culled.Count, Is.EqualTo(9));
            Assert.That(culled.Contains(9), Is.False, "the top of the pile must survive");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PavedByNarrowerClipsAbove_IsCulled()
        {
            // [20, 80] under [0, 55] and [45, 100]: the two solid interiors are [4, 51] and
            // [49, 96], which merge into one interval covering the candidate whole.
            var culled = Cull(Item(1, 20f, 80f), Item(2, 0f, 55f), Item(3, 45f, 100f));

            Assert.That(culled, Is.EquivalentTo(new[] { 1 }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PavedWithAGap_IsNotCulled()
        {
            var culled = Cull(Item(1, 20f, 80f), Item(2, 0f, 40f), Item(3, 60f, 100f));

            Assert.That(culled, Is.Empty);
        }

        // A narrower clip lies ABOVE a wider one, so the wider one is never the thing that
        // disappears behind a single neighbour - only a whole pavement can take it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OneNarrowerOccluder_CullsNothing()
        {
            var culled = Cull(Item(1, 10f, 90f), Item(2, 20f, 80f));

            Assert.That(culled, Is.Empty);
        }

        // Nearly identical is not identical: the corner arcs no longer coincide, so the clearance
        // rule applies and the candidate's own edges fall outside the occluder's solid interior.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AlmostIdenticalSpan_IsNotCulled()
        {
            var culled = Cull(Item(1, 10f, 90f), Item(2, 10f, 89.5f));

            Assert.That(culled, Is.Empty);
        }

        // An occluder narrower than its own two corners has no solid interior at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OccludersNarrowerThanTheirCorners_CoverNothing()
        {
            var culled = Cull(Item(1, 20f, 80f), Item(2, 20f, 26f), Item(3, 74f, 80f));

            Assert.That(culled, Is.Empty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void APinnedItem_IsNeverCulled()
        {
            var items = Enumerable.Range(0, 10)
                .Select(i => Item(i, 10f, 90f, pinned: i == 0))
                .ToArray();

            var culled = Cull(items);

            Assert.That(culled.Contains(0), Is.False);
            Assert.That(culled.Count, Is.EqualTo(9));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APinnedItem_SortsToTheTopOfItsLane()
        {
            var order = Order(Item(1, 0f, 100f), Item(2, 10f, 20f, pinned: true), Item(3, 30f, 40f));

            Assert.That(order.Last(), Is.EqualTo(2));
        }

        // A point marker is an icon, not a rectangle: it hides nothing, and nothing decides that it
        // is hidden.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APoint_NeitherOccludesNorIsCulled()
        {
            var culled = Cull(Item(1, 10f, 90f), Item(2, 10f, 90f, occludes: false));

            Assert.That(culled, Is.Empty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnElement_CullsAMeshItemUnderIt()
        {
            var culled = Cull(
                Item(1, 20f, 80f, isElement: false),
                Item(2, 0f, 55f),
                Item(3, 45f, 100f));

            Assert.That(culled, Is.EquivalentTo(new[] { 1 }));
        }

        // The mesh layer is registered UNDER the element layer, so a quad can never hide an element.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AMeshItem_CullsNoElement()
        {
            var culled = Cull(
                Item(1, 20f, 80f),
                Item(2, 0f, 55f, isElement: false),
                Item(3, 45f, 100f, isElement: false));

            Assert.That(culled, Is.Empty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LanesAreIndependent()
        {
            var culled = Cull(Item(1, 10f, 90f), Item(2, 10f, 90f, lane: 1));

            Assert.That(culled, Is.Empty);
        }

        // The comparison is total, so the sort cannot inherit the order the viewport query happened
        // to answer in - which is a HashSet's, i.e. none at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheOrderDoesNotDependOnInsertionOrder()
        {
            var forward = Order(Item(1, 0f, 100f), Item(2, 10f, 30f), Item(3, 10f, 30f, lane: 1));
            var backward = Order(Item(3, 10f, 30f, lane: 1), Item(2, 10f, 30f), Item(1, 0f, 100f));

            Assert.That(backward, Is.EqualTo(forward));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnEmptyInput_IsNotAnError()
        {
            var list = new List<TimelineOcclusionItem>();
            var culled = new HashSet<int> { 42 };

            TimelineOcclusion.Cull(list, culled);

            Assert.That(culled, Is.Empty, "the culled set is the caller's and is always cleared");
        }
    }
}
