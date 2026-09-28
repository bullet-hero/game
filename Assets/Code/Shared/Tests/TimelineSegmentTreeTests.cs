using System;
using System.Collections.Generic;
using System.Linq;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    [TestFixture]
    public class TimelineSegmentTreeTests
    {
        private TimelineSegmentTree _tree;

        [SetUp]
        public void SetUp()
        {
            _tree = new TimelineSegmentTree(Allocator.Persistent);
        }

        [TearDown]
        public void TearDown()
        {
            _tree.Dispose();
        }

        #region 1. Исправленная версия RemoveAndReinsertSameId_WorksCorrectly

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveAndReinsertSameId_WorksCorrectly_Fixed()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(42, 5f, 2f, 2));
            tree.Remove(42);
            Assert.IsFalse(tree.IdToLane.ContainsKey(42));

            tree.Add(new TimelineItem(42, 15f, 3f, 3));
            Assert.IsTrue(tree.IdToLane.ContainsKey(42));

            using var results = new NativeList<int>(Allocator.Temp);

            // Height=1 действительно покрывает ТОЛЬКО лейн 2 (старое место item'а) -
            // корректная проверка, что старая позиция пуста
            tree.Query(new TimelineViewport(10f, 2, 20f, 1), results);
            Assert.AreEqual(0, results.Length);

            // Новое место (лейн 3) должно находиться
            tree.Query(new TimelineViewport(0f, 3, 30f, 1), results);
            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(42, results[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveAndReinsertSameId_WiderViewportCoveringBothLanes_FindsItemOnNewLane()
        {
            // Документирует реальную (корректную) семантику Height:
            // Height=2 от StartY=2 покрывает лейны 2 И 3, поэтому item на лейне 3 будет найден
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(42, 5f, 2f, 2));
            tree.Remove(42);
            tree.Add(new TimelineItem(42, 15f, 3f, 3));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(10f, 2, 20f, 2), results);

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(42, results[0]);
        }

        #endregion

        #region 2. Унифицированный бинарный поиск: дубли StartX и отрицательные координаты

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void InsertWithIdenticalStartX_AllPresentInQuery()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(101, 10f, 2f, 0));
            tree.Add(new TimelineItem(102, 10f, 1f, 0));
            tree.Add(new TimelineItem(103, 10f, 4f, 0));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(10f, 0, 1f, 1), results);

            Assert.AreEqual(3, results.Length);
            var arr = results.ToArray(Allocator.Temp);
            CollectionAssert.AreEquivalent(new[] { 101, 102, 103 }, arr);
            arr.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void NegativeCoordinates_ViewportAndItems()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, -50f, 10f, -2));
            tree.Add(new TimelineItem(2, -30f, 10f, -1));
            tree.Add(new TimelineItem(3, -20f, 10f, 0));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(-45f, -2, 30f, 2), results);

            Assert.AreEqual(2, results.Length);
            var arr = results.ToArray(Allocator.Temp);
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, arr);
            arr.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ManyIdenticalStartX_OnSameLane_AllRetrievableAndRemovable()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            const int count = 50;

            for (var i = 0; i < count; i++)
                tree.Add(new TimelineItem(i, 7f, 1f, 0));

            var sublistIdx = tree.LaneToSublist[0];
            Assert.AreEqual(count, tree.Items.GetLength(sublistIdx));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(7f, 0, 1f, 1), results);
            Assert.AreEqual(count, results.Length);

            // удаляем все по очереди - не должно падать/терять элементы
            for (var i = 0; i < count; i++)
                tree.Remove(i);

            Assert.IsFalse(tree.LaneToSublist.ContainsKey(0));
            Assert.AreEqual(0, tree.IdToLane.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void NegativeAndPositiveStartX_MixedOnSameLane_StaysQueryable()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            var startXs = new[] { -100f, -50f, -10f, 0f, 10f, 50f, 100f };

            for (var i = 0; i < startXs.Length; i++)
                tree.Add(new TimelineItem(i, startXs[i], 5f, 4));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(-60f, 4, 20f, 1), results); // [-60, -40]
            // должен захватить только item с StartX=-50 (EndX=-45) - пересекает [-60,-40]
            var arr = results.ToArray(Allocator.Temp);
            CollectionAssert.AreEquivalent(new[] { 1 }, arr);
            arr.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ManyNegativeLanes_QueriedCorrectly()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            for (var lane = -50; lane < 0; lane++)
                tree.Add(new TimelineItem(lane + 1000, 0f, 1f, lane));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(0f, -50, 1f, 10), results); // лейны [-50,-41]

            Assert.AreEqual(10, results.Length);
        }

        #endregion

        #region 3. Атомарность Add() при дублирующемся Id

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_DuplicateId_ThrowsWithoutCorruptingState()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 10f, 2f, 0));

            Assert.Throws<ArgumentException>(() =>
                tree.Add(new TimelineItem(1, 20f, 2f, 0)));

            // состояние не должно было измениться после неудачной попытки:
            // тот же лейн, та же длина, тот же единственный элемент
            var sublistIdx = tree.LaneToSublist[0];
            Assert.AreEqual(1, tree.Items.GetLength(sublistIdx));
            Assert.AreEqual(10f, tree.Items.GetSlice(sublistIdx)[0].StartX);

            Assert.AreEqual(1, tree.IdToLane.Count);
            Assert.AreEqual(1, tree.Lanes.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_DuplicateId_OnDifferentLane_DoesNotCreatePhantomLane()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 10f, 2f, 0));

            // дубликат Id, но на СОВЕРШЕННО НОВОМ лейне - если бы проверка выполнялась
            // после мутации (как раньше через Assert), для этого лейна могла бы успеть
            // создаться сироткая запись в LaneToSublist/Items до броска исключения
            Assert.Throws<ArgumentException>(() =>
                tree.Add(new TimelineItem(1, 5f, 1f, 99)));

            Assert.IsFalse(tree.LaneToSublist.ContainsKey(99));
            Assert.IsFalse(tree.Lanes.Contains(99));
            Assert.AreEqual(1, tree.Items.SubListsCount); // не должно было появиться новых сабсписков
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_DuplicateId_QueryStillWorksNormallyAfterFailedAdd()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 10f, 2f, 0));

            Assert.Throws<ArgumentException>(() =>
                tree.Add(new TimelineItem(1, 999f, 1f, 0)));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(0f, 0, 20f, 1), results);

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(1, results[0]);
        }

        #endregion

        #region 4. Комплексный стресс-тест: дубли + отрицательные лейны + удаления вперемешку

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Extreme)]
        public void StressTest_DuplicateStartXAndNegativeLanes_RemoveAllOneByOne()
        {
            using var tree = new TimelineSegmentTree(0, 0, Allocator.Persistent);
            var random = new System.Random(7);
            var ids = new List<int>(500);

            for (var i = 0; i < 500; i++)
            {
                var lane = random.Next(-10, 10);
                // намеренно частые повторы StartX, чтобы бить по тай-брейку бинарного поиска
                var startX = (float)(random.Next(0, 5) * 10);
                var width = (float)(random.NextDouble() * 5.0 + 0.1);
                tree.Add(new TimelineItem(i, startX, width, lane));
                ids.Add(i);
            }

            Shuffle(ids, random);
            foreach (var id in ids)
                tree.Remove(id);

            Assert.AreEqual(0, tree.Lanes.Count);
            Assert.AreEqual(0, tree.IdToLane.Count);
        }

        private static void Shuffle<T>(List<T> list, System.Random rng)
        {
            var n = list.Count;
            while (n > 1)
            {
                n--;
                var k = rng.Next(n + 1);
                (list[k], list[n]) = (list[n], list[k]);
            }
        }

        #endregion

        #region 1. Валидационные ассерты конструкторов (не покрыты, кроме одного NaN-теста на Width)

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TimelineItem_NegativeWidth_ThrowsAssertionException()
        {
            Assert.Throws<UnityEngine.Assertions.AssertionException>(() =>
                _ = new TimelineItem(1, 0f, -1f, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TimelineItem_InfiniteStartX_ThrowsAssertionException()
        {
            Assert.Throws<UnityEngine.Assertions.AssertionException>(() =>
                _ = new TimelineItem(1, float.PositiveInfinity, 1f, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TimelineItem_NegativeInfiniteStartX_ThrowsAssertionException()
        {
            Assert.Throws<UnityEngine.Assertions.AssertionException>(() =>
                _ = new TimelineItem(1, float.NegativeInfinity, 1f, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TimelineViewport_NegativeWidth_ThrowsAssertionException()
        {
            Assert.Throws<UnityEngine.Assertions.AssertionException>(() =>
                _ = new TimelineViewport(0f, 0, -1f, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TimelineViewport_NegativeHeight_ThrowsAssertionException()
        {
            Assert.Throws<UnityEngine.Assertions.AssertionException>(() =>
                _ = new TimelineViewport(0f, 0, 1f, -1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TimelineViewport_NaNStartX_ThrowsAssertionException()
        {
            Assert.Throws<UnityEngine.Assertions.AssertionException>(() =>
                _ = new TimelineViewport(float.NaN, 0, 1f, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TimelineItem_ZeroWidth_DoesNotThrow()
        {
            // Width == 0 разрешена явно (>= 0), только отрицательная запрещена
            Assert.DoesNotThrow(() => _ = new TimelineItem(1, 0f, 0f, 0));
        }

        #endregion

        #region 2. Обновлённый тест на дублирующийся Id (тип исключения поменялся)

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_DuplicateId_ThrowsArgumentException_NotAssertionException()
        {
            // ВАЖНО: после фикса атомарности Add() исключение изменилось с
            // UnityEngine.Assertions.AssertionException на System.ArgumentException.
            // Старый тест Add_DuplicateId_TriggersAssert (из исходного набора) нужно
            // обновить на этот вариант, иначе он будет падать после правки.
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 1f, 1f, 1));

            Assert.Throws<ArgumentException>(() =>
                tree.Add(new TimelineItem(1, 2f, 1f, 1)));
        }

        #endregion

        #region 3. Query: очистка results при повторном использовании одного NativeList

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_ReusedResultsList_ReplacesNotAppends()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 10f, 2f, 0));
            tree.Add(new TimelineItem(2, 100f, 2f, 5));

            using var results = new NativeList<int>(Allocator.Temp);

            tree.Query(new TimelineViewport(0f, 0, 20f, 1), results);
            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(1, results[0]);

            tree.Query(new TimelineViewport(90f, 5, 20f, 1), results);

            // если бы Query дописывал, а не заменял - тут было бы 2 элемента
            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(2, results[0]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_ResultsListPreFilledWithGarbage_IsFullyCleared()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 5f, 1f, 0));

            using var results = new NativeList<int>(Allocator.Temp);
            results.Add(999);
            results.Add(998);

            tree.Query(new TimelineViewport(0f, 0, 10f, 1), results);

            Assert.AreEqual(1, results.Length);
            Assert.AreEqual(1, results[0]);
        }

        #endregion

        #region 4. Регрессия на границы Capacity внутри TimelineSegmentTree

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ManyInsertsOnOneLane_AcrossCapacityBoundaries_DoesNotCorruptNeighborLane()
        {
            // Специально маленькая начальная capacity лейна (1), чтобы за 200 добавлений
            // пройти множество границ удвоения (1->2->4->8->...->256) - именно этот сценарий
            // изначально порождал баг с некорректным Lanes.Count в самом первом разборе.
            using var tree = new TimelineSegmentTree(4, 1, Allocator.Persistent);

            tree.Add(new TimelineItem(1, 0f, 1f, 0)); // лейн 0 создаётся первым
            tree.Add(new TimelineItem(9000, 111f, 2f, 1)); // лейн-сосед 1, сразу следом физически

            for (var i = 2; i <= 200; i++)
                tree.Add(new TimelineItem(i, i * 1f, 1f, 0)); // растим лейн 0 через много границ

            var sub0 = tree.LaneToSublist[0];
            Assert.AreEqual(200, tree.Items.GetLength(sub0));
            var slice0 = tree.Items.GetSlice(sub0);
            for (var i = 0; i < slice0.Length - 1; i++)
                Assert.LessOrEqual(slice0[i].StartX, slice0[i + 1].StartX);

            // сосед не должен быть затронут ни разу за все эти ресайзы
            var sub1 = tree.LaneToSublist[1];
            var slice1 = tree.Items.GetSlice(sub1);
            Assert.AreEqual(1, slice1.Length);
            Assert.AreEqual(9000, slice1[0].Id);
            Assert.AreEqual(111f, slice1[0].StartX);
            Assert.AreEqual(113f, slice1[0].EndX);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TwoLanesGrowingInterleaved_AcrossCapacityBoundaries_NoCrossContamination()
        {
            using var tree = new TimelineSegmentTree(4, 1, Allocator.Persistent);

            tree.Add(new TimelineItem(-1, 0f, 1f, 0)); // лейн 0
            tree.Add(new TimelineItem(-2, 0f, 1f, 1)); // лейн 1, сразу следом

            var nextId = 0;
            for (var round = 0; round < 100; round++)
            {
                tree.Add(new TimelineItem(nextId++, round * 2f, 1f, 0));
                tree.Add(new TimelineItem(nextId++, round * 3f, 1f, 1));
            }

            Assert.AreEqual(101, tree.Items.GetLength(tree.LaneToSublist[0]));
            Assert.AreEqual(101, tree.Items.GetLength(tree.LaneToSublist[1]));

            foreach (var laneIdx in new[] { 0, 1 })
            {
                var slice = tree.Items.GetSlice(tree.LaneToSublist[laneIdx]);
                for (var i = 0; i < slice.Length - 1; i++)
                    Assert.LessOrEqual(slice[i].StartX, slice[i + 1].StartX,
                        $"lane {laneIdx} lost sort order — possible cross-contamination");
            }
        }

        #endregion

        #region Build / Clear / the query's lower bound

        // By value, not by ref: `using var` cannot be passed by ref, and Query writes nothing to
        // the tree - the copy shares the same native containers.
        private static List<int> Query(TimelineSegmentTree tree, TimelineViewport viewport)
        {
            using var results = new NativeList<int>(16, Allocator.Temp);
            tree.Query(viewport, results);

            var ids = new List<int>(results.Length);
            for (var i = 0; i < results.Length; i++) ids.Add(results[i]);
            ids.Sort();
            return ids;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_UnsortedInput_IsIndexedTheSameAsAddWouldHave()
        {
            using var built = new TimelineSegmentTree(Allocator.Persistent);
            using var added = new TimelineSegmentTree(Allocator.Persistent);

            // Deliberately out of order in both axes - Build's whole job is to not care.
            var items = new List<TimelineItem>
            {
                new(3, 50f, 10f, 1),
                new(1, 10f, 5f, 0),
                new(4, 0f, 100f, 1),
                new(2, 30f, 5f, 0),
            };
            foreach (var item in items) added.Add(item);
            built.Build(items);

            var viewport = new TimelineViewport(0f, 0, 200f, 2);
            Assert.AreEqual(Query(added, viewport), Query(built, viewport));
            Assert.AreEqual(4, built.IdToLane.Count);
            Assert.AreEqual(2, built.Lanes.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_ReplacesWhatWasThereBefore()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(99, 0f, 5f, 0));

            tree.Build(new List<TimelineItem> { new(1, 0f, 5f, 0) });

            Assert.IsFalse(tree.IdToLane.ContainsKey(99));
            Assert.AreEqual(new List<int> { 1 }, Query(tree, new TimelineViewport(0f, 0, 10f, 1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Build_EmptyInput_LeavesAnEmptyIndex()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 0f, 5f, 0));

            tree.Build(new List<TimelineItem>());

            Assert.AreEqual(0, tree.Lanes.Count);
            Assert.AreEqual(0, tree.IdToLane.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_EmptiesTheIndexAndLeavesItUsable()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 0f, 5f, 0));

            tree.Clear();
            Assert.AreEqual(0, tree.Lanes.Count);

            tree.Add(new TimelineItem(1, 0f, 5f, 0)); // the same id again - nothing was left behind
            Assert.AreEqual(new List<int> { 1 }, Query(tree, new TimelineViewport(0f, 0, 10f, 1)));
        }

        // The query now starts its scan at (xMin - the lane's widest item) instead of at index 0.
        // These three are the cases where that could lose an item.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_LongItemStartingFarLeft_IsStillFound()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 0f, 1000f, 0));         // spans the whole lane
            for (var i = 0; i < 50; i++)
                tree.Add(new TimelineItem(100 + i, i * 2f, 1f, 0)); // short ones, all left of the viewport

            Assert.AreEqual(new List<int> { 1 }, Query(tree, new TimelineViewport(500f, 0, 10f, 1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_ItemEndingExactlyOnTheLeftEdge_IsStillFound()
        {
            // The off-by-one the lower bound has to get right: this item starts exactly on
            // (xMin - maxWidth) and ends exactly on xMin, which counts as inside.
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 90f, 10f, 0));

            Assert.AreEqual(new List<int> { 1 }, Query(tree, new TimelineViewport(100f, 0, 10f, 1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_AfterTheWidestItemWasRemoved_StillFindsEverything()
        {
            // LaneMaxWidth is deliberately not recomputed on removal, so it over-estimates here.
            // Over-estimating only widens the scan; the result must be unchanged.
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 0f, 1000f, 0));
            tree.Add(new TimelineItem(2, 495f, 10f, 0));

            tree.Remove(1);

            Assert.AreEqual(new List<int> { 2 }, Query(tree, new TimelineViewport(500f, 0, 10f, 1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_MoreLanesAskedForThanExist_TakesTheOtherLoopAndAgrees()
        {
            // Query picks between walking the asked-for lane range and walking the live lane set.
            // Both branches have to answer the same thing.
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 0f, 5f, 3));

            var narrow = Query(tree, new TimelineViewport(0f, 3, 10f, 1));   // 1 lane <= 1 live lane
            var wide = Query(tree, new TimelineViewport(0f, 0, 10f, 100));   // 100 lanes > 1 live lane

            Assert.AreEqual(new List<int> { 1 }, narrow);
            Assert.AreEqual(new List<int> { 1 }, wide);
        }

        #endregion

        #region 5. Remove: повторный вызов, чередование с добавлением

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_SameIdTwice_SecondCallIsNoOpAndDoesNotThrow()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 0f, 1f, 0));
            tree.Remove(1);

            Assert.DoesNotThrow(() => tree.Remove(1));
            Assert.IsFalse(tree.IdToLane.ContainsKey(1));
            Assert.AreEqual(0, tree.Lanes.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveMiddleItem_ThenAddNew_MaintainsSortedOrder()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            for (var i = 0; i < 10; i++)
                tree.Add(new TimelineItem(i, i * 10f, 1f, 0));

            tree.Remove(4); // startX = 40, из середины

            tree.Add(new TimelineItem(100, 45f, 1f, 0)); // вставка между 30 и 50

            var sub = tree.LaneToSublist[0];
            var slice = tree.Items.GetSlice(sub);
            Assert.AreEqual(10, slice.Length);
            for (var i = 0; i < slice.Length - 1; i++)
                Assert.LessOrEqual(slice[i].StartX, slice[i + 1].StartX);

            CollectionAssert.DoesNotContain(
                Enumerable.Range(0, slice.Length).Select(i => slice[i].Id).ToArray(), 4);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_InterleavedAcrossMultipleLanes_KeepsUntouchedLanesIntact()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            for (var lane = 0; lane < 5; lane++)
            for (var i = 0; i < 5; i++)
                tree.Add(new TimelineItem(lane * 10 + i, i * 2f, 1f, lane));

            // удаляем всё из лейнов 1 и 3
            for (var i = 0; i < 5; i++)
            {
                tree.Remove(1 * 10 + i);
                tree.Remove(3 * 10 + i);
            }

            Assert.IsFalse(tree.LaneToSublist.ContainsKey(1));
            Assert.IsFalse(tree.LaneToSublist.ContainsKey(3));

            foreach (var lane in new[] { 0, 2, 4 })
            {
                Assert.IsTrue(tree.LaneToSublist.ContainsKey(lane));
                var slice = tree.Items.GetSlice(tree.LaneToSublist[lane]);
                Assert.AreEqual(5, slice.Length);
            }

            Assert.AreEqual(15, tree.IdToLane.Count);
        }

        #endregion

        #region 6. Геометрия на стыках, включая отрицательные координаты

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_ItemEndXExactlyEqualsViewportStartX_NegativeCoords_Included()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, -10f, 5f, 0)); // EndX = -5

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(-5f, 0, 10f, 1), results); // начинается ровно в EndX

            Assert.AreEqual(1, results.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_ItemStartXExactlyEqualsViewportEndX_Included()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            tree.Add(new TimelineItem(1, 20f, 5f, 0));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(10f, 0, 10f, 1), results); // EndX виджета = 20 = StartX item'а

            Assert.AreEqual(1, results.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Query_ExtremeNegativeLaneNumber_WorksCorrectly()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            var lane = int.MinValue + 1;
            tree.Add(new TimelineItem(1, 0f, 1f, lane));

            using var results = new NativeList<int>(Allocator.Temp);
            tree.Query(new TimelineViewport(0f, lane, 1f, 1), results);

            Assert.AreEqual(1, results.Length);
        }

        #endregion

        #region 7. Инвариант согласованности после случайных операций

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Invariant_TotalElementsAndIdToLaneCount_StayConsistentAfterRandomOps()
        {
            using var tree = new TimelineSegmentTree(Allocator.Persistent);
            var random = new System.Random(99);
            var activeIds = new HashSet<int>();
            var nextId = 0;

            for (var op = 0; op < 300; op++)
            {
                if (activeIds.Count == 0 || random.NextDouble() < 0.6)
                {
                    var id = nextId++;
                    var lane = random.Next(-5, 5);
                    var startX = (float)(random.NextDouble() * 100);
                    var width = (float)(random.NextDouble() * 5 + 0.1);
                    tree.Add(new TimelineItem(id, startX, width, lane));
                    activeIds.Add(id);
                }
                else
                {
                    var id = activeIds.ElementAt(random.Next(activeIds.Count));
                    tree.Remove(id);
                    activeIds.Remove(id);
                }
            }

            Assert.AreEqual(activeIds.Count, tree.IdToLane.Count);
            Assert.AreEqual(activeIds.Count, tree.Items.TotalElements);

            // сумма длин всех активных лейнов должна совпадать с общим числом элементов
            var sumLengths = 0;
            using var laneEnumerator = tree.Lanes.GetEnumerator();
            while (laneEnumerator.MoveNext())
                sumLengths += tree.Items.GetLength(tree.LaneToSublist[laneEnumerator.Current]);

            Assert.AreEqual(activeIds.Count, sumLengths);
        }

        #endregion
    }
}