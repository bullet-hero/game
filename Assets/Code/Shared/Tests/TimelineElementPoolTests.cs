using System.Collections.Generic;
using BH.Shared.Collections;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Shared.Tests
{
    // THE POOL'S CLAIM IS THAT AN ORDINARY RELEASE DOES NOT LEAVE THE HIERARCHY, and that claim is
    // not checkable by reading the pool - it is a claim about what the FACTORY did and about what
    // "release" is allowed to mean. Add/Remove in UI Toolkit rebuilds the hierarchy and recomputes
    // styles and layout; toggling `display` does not, and every timeline drawer in this project
    // redraws its whole viewport each frame on that difference. So the two properties worth pinning
    // are the two that would be silently lost by a well-meaning edit: a released element is still
    // parented, and it is hidden rather than detached.
    //
    // PAST THE CAP IT IS THE OTHER WAY ROUND, and that is the second half of the fixture. A hidden
    // element is skipped by layout and by drawing but NOT by UI Toolkit's own per-frame panel walk,
    // so an uncapped pool turned one dense moment into a permanent cost (see the type's own header
    // for the measurement). What is pinned there: the overflow really leaves the tree, it comes back
    // into the same container, and coming back is a reuse rather than a creation.
    //
    // The other half is the counting. `TotalCreated` is what a drawer reads to decide it is leaking
    // elements, so it has to count CREATIONS and not rentals - a pool that answered with the rental
    // count would report a leak on every frame of ordinary reuse.

    /// <summary> TimelineElementPool: rent/release as a display toggle, reuse before creation, and
    /// what the two counters actually count. </summary>
    public class TimelineElementPoolTests
    {
        private static TimelineElementPool<VisualElement> Pool(VisualElement container, int warmup = 0)
            => new(() =>
            {
                var element = new VisualElement();
                container.Add(element); // the factory's own job, exactly as every drawer's does
                return element;
            }, warmup);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rent_OnAnEmptyPool_CreatesAndShows()
        {
            var container = new VisualElement();
            var pool = Pool(container);

            var element = pool.Rent();

            Assert.AreEqual(DisplayStyle.Flex, element.style.display.value);
            Assert.AreEqual(container, element.parent, "the factory did not put it in the container");
            Assert.AreEqual(1, pool.TotalCreated);
            Assert.AreEqual(0, pool.FreeCount);
        }

        // The one this type exists for: releasing hides, it does not detach.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Release_HidesTheElementAndLeavesItInTheHierarchy()
        {
            var container = new VisualElement();
            var pool = Pool(container);

            var element = pool.Rent();
            pool.Release(element);

            Assert.AreEqual(DisplayStyle.None, element.style.display.value);
            Assert.AreEqual(container, element.parent, "release detached the element");
            Assert.AreEqual(1, container.childCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rent_AfterRelease_ReusesTheSameElementRatherThanCreatingOne()
        {
            var container = new VisualElement();
            var pool = Pool(container);

            var first = pool.Rent();
            pool.Release(first);
            var second = pool.Rent();

            Assert.AreSame(first, second);
            Assert.AreEqual(1, pool.TotalCreated, "a reuse counted as a creation");
            Assert.AreEqual(DisplayStyle.Flex, second.style.display.value, "the reused element stayed hidden");
        }

        // A drawer rents its whole viewport every frame and releases what fell out of it, so the
        // steady state is N rentals against N creations forever. A pool that grew on reuse would
        // read as a leak in exactly the case it exists to serve.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SteadyState_RentAndReleaseTheSameCount_CreatesNothingFurther()
        {
            var container = new VisualElement();
            var pool = Pool(container);
            var rented = new List<VisualElement>();

            for (var frame = 0; frame < 5; frame++)
            {
                for (var i = 0; i < 4; i++) rented.Add(pool.Rent());
                foreach (var element in rented) pool.Release(element);
                rented.Clear();
            }

            Assert.AreEqual(4, pool.TotalCreated);
            Assert.AreEqual(4, pool.FreeCount);
            Assert.AreEqual(4, container.childCount, "the container grew across frames");
        }

        // Growth is what a peak frame costs, and it is paid once: renting more than were ever free
        // creates the difference and no more.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rent_BeyondTheFreeCount_CreatesExactlyTheShortfall()
        {
            var container = new VisualElement();
            var pool = Pool(container, warmup: 3);

            for (var i = 0; i < 5; i++) pool.Rent();

            Assert.AreEqual(5, pool.TotalCreated);
            Assert.AreEqual(0, pool.FreeCount);
        }

        // Warm-up is a pre-created, pre-HIDDEN set: an element warmed into view would be drawn as a
        // clip nobody asked for on the first frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Warmup_CreatesHiddenElementsUpFront()
        {
            var container = new VisualElement();
            var pool = Pool(container, warmup: 3);

            Assert.AreEqual(3, pool.TotalCreated);
            Assert.AreEqual(3, pool.FreeCount);
            Assert.AreEqual(3, container.childCount);

            foreach (var child in container.Children())
                Assert.AreEqual(DisplayStyle.None, child.style.display.value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Warmup_OfZero_CreatesNothing()
        {
            var container = new VisualElement();
            var pool = Pool(container);

            Assert.AreEqual(0, pool.TotalCreated);
            Assert.AreEqual(0, pool.FreeCount);
            Assert.AreEqual(0, container.childCount);
        }

        // Rentals are handed out in LIFO order, which is not a promise anybody should depend on -
        // it is stated here so a change to it is a deliberate one rather than a surprise to whoever
        // was depending on it anyway.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Release_ThenRent_HandsBackTheMostRecentlyReleased()
        {
            var container = new VisualElement();
            var pool = Pool(container);

            var first = pool.Rent();
            var second = pool.Rent();
            pool.Release(first);
            pool.Release(second);

            Assert.AreSame(second, pool.Rent());
            Assert.AreSame(first, pool.Rent());
        }

        // ==================== The cap ====================

        private static TimelineElementPool<VisualElement> CappedPool(VisualElement container, int cap)
            => new(() =>
            {
                var element = new VisualElement();
                container.Add(element);
                return element;
            }, 0, cap);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Release_PastTheCap_TakesTheElementOutOfTheTree()
        {
            var container = new VisualElement();
            var pool = CappedPool(container, cap: 1);

            var first = pool.Rent();
            var second = pool.Rent();
            pool.Release(first);
            pool.Release(second);

            Assert.AreEqual(1, pool.AttachedFreeCount);
            Assert.AreEqual(1, pool.DetachedFreeCount);
            Assert.AreEqual(2, pool.FreeCount, "a detached element is still a free one");
            Assert.AreEqual(1, container.childCount, "the overflow stayed in the container");
        }

        // The point of detaching is that the element comes BACK - to the same container, without
        // the pool having been told which one that is.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Rent_AfterTheCapDetached_ReattachesToTheSameContainer()
        {
            var container = new VisualElement();
            var pool = CappedPool(container, cap: 1);

            var first = pool.Rent();
            var second = pool.Rent();
            pool.Release(first);
            pool.Release(second);

            var a = pool.Rent();
            var b = pool.Rent();

            Assert.AreEqual(2, pool.TotalCreated, "a reattach counted as a creation");
            Assert.AreEqual(2, container.childCount);
            Assert.AreEqual(container, a.parent);
            Assert.AreEqual(container, b.parent);
            Assert.AreEqual(DisplayStyle.Flex, a.style.display.value);
            Assert.AreEqual(DisplayStyle.Flex, b.style.display.value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DetachAllFree_EmptiesTheContainerOfEverythingNotRented()
        {
            var container = new VisualElement();
            var pool = CappedPool(container, cap: 8);

            var kept = pool.Rent();
            var released = new List<VisualElement>();
            for (var i = 0; i < 4; i++) released.Add(pool.Rent());
            foreach (var element in released) pool.Release(element);

            pool.DetachAllFree();

            Assert.AreEqual(0, pool.AttachedFreeCount);
            Assert.AreEqual(4, pool.DetachedFreeCount);
            Assert.AreEqual(1, container.childCount, "only the rented element may stay");
            Assert.AreEqual(container, kept.parent);
        }

        // A pool whose factory never parents anything has no container to come back to. It must go
        // on working rather than throwing - which is what every test above builds on, and what a
        // drawer that parents its elements later would rely on.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void APoolWhoseElementsWereNeverParented_SurvivesTheCap()
        {
            var pool = new TimelineElementPool<VisualElement>(() => new VisualElement(), 0, 1);

            var first = pool.Rent();
            var second = pool.Rent();
            pool.Release(first);
            pool.Release(second);
            pool.DetachAllFree();

            Assert.AreEqual(2, pool.FreeCount);
            Assert.AreEqual(0, pool.DetachedFreeCount);
            Assert.AreSame(second, pool.Rent());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TheCap_DefaultsToAtLeastTheWarmupCount()
        {
            var container = new VisualElement();
            var pool = Pool(container, warmup: 64);

            Assert.AreEqual(64, pool.MaxAttachedFree);
            Assert.AreEqual(64, pool.AttachedFreeCount, "warming an element up must not detach it");
            Assert.AreEqual(64, container.childCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TheCap_DefaultsToTheFloorWhenNothingWasWarmed()
        {
            var container = new VisualElement();
            var pool = Pool(container);

            Assert.AreEqual(TimelineElementPool<VisualElement>.DefaultMaxAttachedFree,
                pool.MaxAttachedFree);
        }
    }
}