using System;
using System.Linq;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    /// <summary>
    /// Регрессионные тесты на баги, найденные в FixedBitArray8/16/32/64:
    /// 1) EnumerateFalse() был сломан во ВСЕХ четырёх структурах (условие остановки
    ///    EnumerateTrue скопировано без инверсии)
    /// 2) FixedBitArray8: ConstAllValue/ConstNoneValue использовали sbyte.MaxValue/MinValue,
    ///    что для знакового типа НЕ означает "все биты 1"/"все биты 0"
    /// 3) FixedBitArray8: EnumerateTrue/False могли зависнуть в бесконечном цикле
    ///    из-за арифметического (знакового) сдвига
    /// 4) Enumerator.MoveNext() в FixedBitArray32/16/8 использовал пост-инкремент
    ///    вместо пре-инкремента (как в FixedBitArray64) — лишняя итерация с
    ///    CurrentIndex == Length
    /// </summary>
    public class FixedBitArrayTests
    {
        #region FixedBitArray64

        public class FixedBitArray64Tests
        {
            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_OnAllZero_ReturnsAllIndices()
            {
                var bits = new FixedBitArray64(0);
                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray64.Length, result.Length);
                CollectionAssert.AreEqual(Enumerable.Range(0, FixedBitArray64.Length), result);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_WithOnlyLowBitSet_ReturnsRemainingIndices()
            {
                var bits = new FixedBitArray64(1UL); // только бит 0
                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray64.Length - 1, result.Length);
                CollectionAssert.AreEqual(Enumerable.Range(1, FixedBitArray64.Length - 1), result);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_WithOnlyHighBitSet_ReturnsAllOtherIndices()
            {
                var bits = new FixedBitArray64(1UL << 63);
                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray64.Length - 1, result.Length);
                CollectionAssert.DoesNotContain(result, 63);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateTrueAndFalse_TogetherCoverEveryIndexExactlyOnce()
            {
                var bits = new FixedBitArray64(0b1011010110101101UL);
                var trueIdx = bits.EnumerateTrue().ToArray();
                var falseIdx = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray64.Length, trueIdx.Length + falseIdx.Length);
                CollectionAssert.IsEmpty(trueIdx.Intersect(falseIdx));
                CollectionAssert.AreEquivalent(Enumerable.Range(0, FixedBitArray64.Length), trueIdx.Concat(falseIdx));
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void Enumerator_IteratesExactlyLengthTimes_AllIndicesInRange()
            {
                var bits = FixedBitArray64.ConstAll;
                var e = bits.GetEnumerator();
                var count = 0;
                while (e.MoveNext())
                {
                    Assert.GreaterOrEqual(e.CurrentIndex, 0);
                    Assert.Less(e.CurrentIndex, FixedBitArray64.Length);
                    count++;
                }
                Assert.AreEqual(FixedBitArray64.Length, count);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void Enumerator_CurrentBitMatchesGet_ForEveryIndex()
            {
                var bits = new FixedBitArray64(0xA5A5A5A5A5A5A5A5UL);
                var e = bits.GetEnumerator();
                while (e.MoveNext())
                    Assert.AreEqual(bits.Get(e.CurrentIndex), e.CurrentBit);
            }
        }

        #endregion

        #region FixedBitArray32

        public class FixedBitArray32Tests
        {
            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_OnAllZero_ReturnsAllIndices()
            {
                var bits = new FixedBitArray32(0);
                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray32.Length, result.Length);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_WithOnlyLowBitSet_ReturnsRemainingIndices()
            {
                var bits = new FixedBitArray32(1U);
                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray32.Length - 1, result.Length);
                CollectionAssert.DoesNotContain(result, 0);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateTrueAndFalse_TogetherCoverEveryIndexExactlyOnce()
            {
                var bits = new FixedBitArray32(0b1010_0110_1001_0110U);
                var trueIdx = bits.EnumerateTrue().ToArray();
                var falseIdx = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray32.Length, trueIdx.Length + falseIdx.Length);
                CollectionAssert.IsEmpty(trueIdx.Intersect(falseIdx));
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void Enumerator_DoesNotOverrun_LastValidIndexIsLengthMinusOne()
            {
                // Регрессия на off-by-one: раньше (_index++ < Length) отдавал
                // лишнюю итерацию с CurrentIndex == Length (вне диапазона).
                var bits = FixedBitArray32.ConstAll;
                var e = bits.GetEnumerator();

                var indices = new System.Collections.Generic.List<int>();
                while (e.MoveNext())
                    indices.Add(e.CurrentIndex);

                Assert.AreEqual(FixedBitArray32.Length, indices.Count);
                Assert.AreEqual(FixedBitArray32.Length - 1, indices[^1]);
                Assert.IsTrue(indices.All(i => i is >= 0 and < FixedBitArray32.Length));
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void Enumerator_DoesNotThrow_WhenChecksEnabled()
            {
                var bits = new FixedBitArray32(12345);
                var e = bits.GetEnumerator();
                Assert.DoesNotThrow(() =>
                {
                    while (e.MoveNext())
                        _ = e.CurrentBit;
                });
            }
        }

        #endregion

        #region FixedBitArray16

        public class FixedBitArray16Tests
        {
            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_OnAllZero_ReturnsAllIndices()
            {
                var bits = new FixedBitArray16(0);
                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray16.Length, result.Length);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_WithHighBitSet_ExcludesOnlyThatIndex()
            {
                var bits = new FixedBitArray16(1 << 15);
                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray16.Length, result.Length);
                CollectionAssert.DoesNotContain(result, 15);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void Enumerator_DoesNotOverrun_LastValidIndexIsLengthMinusOne()
            {
                var bits = FixedBitArray16.ConstAll;
                var e = bits.GetEnumerator();

                var indices = new System.Collections.Generic.List<int>();
                while (e.MoveNext())
                    indices.Add(e.CurrentIndex);

                Assert.AreEqual(FixedBitArray16.Length, indices.Count);
                Assert.AreEqual(FixedBitArray16.Length - 1, indices[^1]);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateTrueAndFalse_TogetherCoverEveryIndexExactlyOnce()
            {
                var bits = new FixedBitArray16(0b1010_0110_1001_0110);
                var trueIdx = bits.EnumerateTrue().ToArray();
                var falseIdx = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray16.Length, trueIdx.Length + falseIdx.Length);
            }
        }

        #endregion

        #region FixedBitArray8 — константы, инвертированный sbyte, зависание

        public class FixedBitArray8Tests
        {
            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void SetAllTrue_SetsBit7Too()
            {
                var bits = new FixedBitArray8(0);
                bits.SetAllTrue();

                for (var i = 0; i < FixedBitArray8.Length; i++)
                    Assert.IsTrue(bits.Get(i), $"bit {i} should be true after SetAllTrue()");
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void SetAllFalse_ClearsBit7Too()
            {
                var bits = FixedBitArray8.ConstAll;
                bits.SetAllFalse();

                for (var i = 0; i < FixedBitArray8.Length; i++)
                    Assert.IsFalse(bits.Get(i), $"bit {i} should be false after SetAllFalse()");
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void All_TrueOnlyWhenEveryBitIncludingHighestIsSet()
            {
                var bits = new FixedBitArray8(0);
                bits.SetAllTrue();
                Assert.IsTrue(bits.All());

                bits.SetFalse(7);
                Assert.IsFalse(bits.All(), "All() must be false if bit 7 is cleared");
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void Any_OnDefaultEmptyArray_ReturnsFalse()
            {
                var bits = default(FixedBitArray8); // _data == 0, действительно ни одного бита
                Assert.IsFalse(bits.Any());
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void None_OnDefaultEmptyArray_ReturnsTrue()
            {
                var bits = default(FixedBitArray8);
                Assert.IsTrue(bits.None());
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void Any_AfterSettingOnlyHighBit_ReturnsTrue()
            {
                var bits = new FixedBitArray8(0);
                bits.SetTrue(7);
                Assert.IsTrue(bits.Any());
                Assert.IsFalse(bits.None());
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void ConstAll_HasAllEightBitsSet()
            {
                for (var i = 0; i < FixedBitArray8.Length; i++)
                    Assert.IsTrue(FixedBitArray8.ConstAll.Get(i), $"ConstAll bit {i} should be true");
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void ConstNone_HasNoBitsSet()
            {
                for (var i = 0; i < FixedBitArray8.Length; i++)
                    Assert.IsFalse(FixedBitArray8.ConstNone.Get(i), $"ConstNone bit {i} should be false");
            }

            [Test]
            [Timeout(1000)] // если баг с бесконечным циклом вернётся — тест зависнет и упадёт по таймауту
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateTrue_WithHighBitSet_TerminatesAndIsCorrect()
            {
                var bits = new FixedBitArray8(0);
                bits.SetTrue(7);
                bits.SetTrue(0);

                var result = bits.EnumerateTrue().ToArray();

                CollectionAssert.AreEquivalent(new[] { 0, 7 }, result);
            }

            [Test]
            [Timeout(1000)]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_WithHighBitSet_TerminatesAndIsCorrect()
            {
                var bits = new FixedBitArray8(0);
                bits.SetTrue(7);

                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(FixedBitArray8.Length - 1, result.Length);
                CollectionAssert.DoesNotContain(result, 7);
            }

            [Test]
            [Timeout(1000)]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateFalse_OnAllZero_ReturnsAllEightIndices()
            {
                var bits = new FixedBitArray8(0);
                var result = bits.EnumerateFalse().ToArray();

                Assert.AreEqual(8, result.Length);
                CollectionAssert.AreEqual(Enumerable.Range(0, 8), result);
            }

            [Test]
            [Timeout(1000)]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void EnumerateTrue_OnNegativeData_AllBitsSet_TerminatesAndReturnsAll()
            {
                // _data = -1 (0xFF) — прежняя реализация здесь могла зависнуть навсегда
                // из-за знакового сдвига, никогда не достигающего "0".
                var bits = FixedBitArray8.ConstAll;
                var result = bits.EnumerateTrue().ToArray();

                Assert.AreEqual(8, result.Length);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Easy)]
            public void Enumerator_DoesNotOverrun_LastValidIndexIsSeven()
            {
                var bits = FixedBitArray8.ConstAll;
                var e = bits.GetEnumerator();

                var indices = new System.Collections.Generic.List<int>();
                while (e.MoveNext())
                    indices.Add(e.CurrentIndex);

                Assert.AreEqual(8, indices.Count);
                Assert.AreEqual(7, indices[^1]);
            }

            [Test]
            [Author(Metadata.Author.Vertoker)]
            [Category(Metadata.Category.Self)]
            [Category(Metadata.Category.Normal)]
            public void GetSet_StillCorrect_ForAllIndices_RegardlessOfSignedRepresentation()
            {
                // Get/Set сами по себе были бит-корректны и до фикса — проверяем,
                // что рефакторинг констант/Enumerate их не сломал.
                var bits = new FixedBitArray8(0);
                for (var i = 0; i < FixedBitArray8.Length; i++)
                {
                    bits.SetTrue(i);
                    Assert.IsTrue(bits.Get(i));
                    bits.SetFalse(i);
                    Assert.IsFalse(bits.Get(i));
                }
            }
        }

        #endregion

        #region Общая инвариантная проверка на всех четырёх типах

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AllFourTypes_EnumerateTrueAndFalse_AreComplementaryAndExhaustive()
        {
            {
                var b = new FixedBitArray8(0b0101_0101);
                Assert.AreEqual(FixedBitArray8.Length, b.EnumerateTrue().Count() + b.EnumerateFalse().Count());
            }
            {
                var b = new FixedBitArray16(0b0101_0101_0101_0101);
                Assert.AreEqual(FixedBitArray16.Length, b.EnumerateTrue().Count() + b.EnumerateFalse().Count());
            }
            {
                var b = new FixedBitArray32(0x55555555);
                Assert.AreEqual(FixedBitArray32.Length, b.EnumerateTrue().Count() + b.EnumerateFalse().Count());
            }
            {
                var b = new FixedBitArray64(0x5555555555555555UL);
                Assert.AreEqual(FixedBitArray64.Length, b.EnumerateTrue().Count() + b.EnumerateFalse().Count());
            }
        }

        #endregion
    }
}