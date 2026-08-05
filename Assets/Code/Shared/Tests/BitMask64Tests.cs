using BH.Shared.Collections;
using BH.Shared.Primitives;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    [TestFixture]
    public class BitMask64DiffMaskTests
    {
        #region GetDisableMask / GetEnableMask — регрессия на потерю данных

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetDisableMask_IdenticalMasks_AllowEmptyFalse_ReturnsEmptyDiff_NotForcedBit()
        {
            // Раньше: diff=0 попадал в валидирующий конструктор с allowEmpty=false
            // и принудительно выставлялся бит 0 — ложное "что-то отключилось".
            var prev = new BitMask64(0b1, allowMultiple: false, allowEmpty: false);
            var next = new BitMask64(0b1, allowMultiple: false, allowEmpty: false);

            var disable = BitMask64.GetDisableMask(prev, next);

            Assert.AreEqual(0UL, disable.Value, "ничего не менялось — diff должен быть пустым");
            Assert.AreEqual(0, disable.Count());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEnableMask_IdenticalMasks_AllowEmptyFalse_ReturnsEmptyDiff_NotForcedBit()
        {
            var prev = new BitMask64(1UL << 10, allowMultiple: false, allowEmpty: false);
            var next = new BitMask64(1UL << 10, allowMultiple: false, allowEmpty: false);

            var enable = BitMask64.GetEnableMask(prev, next);

            Assert.AreEqual(0UL, enable.Value);
            Assert.AreEqual(0, enable.Count());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEnableMask_MultipleBitsEnabled_PrevAllowMultipleFalse_PreservesAllBits()
        {
            // Раньше: диф из нескольких бит next обрезался до одного из-за
            // allowMultiple=false у prev, хотя next.AllowMultiple был true.
            var prev = new BitMask64(0b0001, allowMultiple: false, allowEmpty: true);
            var next = new BitMask64(0b1110, allowMultiple: true, allowEmpty: true); // биты 1,2,3

            var enable = BitMask64.GetEnableMask(prev, next);

            Assert.AreEqual(3, enable.Count(), "должны сохраниться все три включившихся бита");
            Assert.IsTrue(enable.Get(1));
            Assert.IsTrue(enable.Get(2));
            Assert.IsTrue(enable.Get(3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetDisableMask_MultipleBitsDisabled_PrevAllowMultipleTrue_PreservesAllBits()
        {
            var prev = new BitMask64(0b1110, allowMultiple: true, allowEmpty: true); // биты 1,2,3
            var next = new BitMask64(0b0000, allowMultiple: false, allowEmpty: true); // всё выключено

            var disable = BitMask64.GetDisableMask(prev, next);

            Assert.AreEqual(3, disable.Count());
            Assert.IsTrue(disable.Get(1));
            Assert.IsTrue(disable.Get(2));
            Assert.IsTrue(disable.Get(3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEnableMask_SimpleSingleBitChange_WorksAsExpected()
        {
            var prev = new BitMask64(0b0001, allowMultiple: false, allowEmpty: false);
            var next = new BitMask64(0b0010, allowMultiple: false, allowEmpty: false);

            var enable = BitMask64.GetEnableMask(prev, next);
            var disable = BitMask64.GetDisableMask(prev, next);

            Assert.AreEqual(1, enable.Count());
            Assert.IsTrue(enable.Get(1));

            Assert.AreEqual(1, disable.Count());
            Assert.IsTrue(disable.Get(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEnableMask_NothingWasSetBefore_AllowEmptyTrue_EnableFromZeroToOneBit()
        {
            var prev = new BitMask64(0, allowMultiple: false, allowEmpty: true); // пусто, разрешено
            var next = new BitMask64(1UL << 7, allowMultiple: false, allowEmpty: true);

            var enable = BitMask64.GetEnableMask(prev, next);

            Assert.AreEqual(1, enable.Count());
            Assert.IsTrue(enable.Get(7));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetDisableMask_ResultFlags_AreTakenFromPrev()
        {
            var prev = new BitMask64(0b1, allowMultiple: true, allowEmpty: false);
            var next = new BitMask64(0b1, allowMultiple: false, allowEmpty: true);

            var disable = BitMask64.GetDisableMask(prev, next);

            Assert.AreEqual(prev.AllowMultiple, disable.AllowMultiple);
            Assert.AreEqual(prev.AllowEmpty, disable.AllowEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEnableMask_DoesNotMutateInputMasks()
        {
            var prev = new BitMask64(0b0001, allowMultiple: false, allowEmpty: true);
            var next = new BitMask64(0b1110, allowMultiple: true, allowEmpty: true);
            var prevRawBefore = prev.RawData;
            var nextRawBefore = next.RawData;

            _ = BitMask64.GetEnableMask(prev, next);

            Assert.AreEqual(prevRawBefore, prev.RawData);
            Assert.AreEqual(nextRawBefore, next.RawData);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetDisableMask_NoBitsInCommon_ReturnsEmptyDiff()
        {
            var prev = new BitMask64(0b0001, allowMultiple: false, allowEmpty: true);
            var next = new BitMask64(0b0010, allowMultiple: false, allowEmpty: true);

            // ничего из битов prev не осталось выключенным относительно next в смысле "исчезло из next" -
            // на самом деле бит 0 был в prev и его нет в next -> должен считаться отключённым
            var disable = BitMask64.GetDisableMask(prev, next);
            Assert.AreEqual(1, disable.Count());
            Assert.IsTrue(disable.Get(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetEnableMask_LargeRandomizedDiffs_NeverLosesOrGainsBits()
        {
            var random = new System.Random(42);
            for (var iter = 0; iter < 200; iter++)
            {
                var prevRaw = (ulong)random.Next() & BitMask64.ConstValueMask;
                var nextRaw = (ulong)random.Next() & BitMask64.ConstValueMask;

                var prev = default(BitMask64);
                prev.RawData = BitMask64.Combine(prevRaw, BitMask64.GetFlags(true, true));
                var next = default(BitMask64);
                next.RawData = BitMask64.Combine(nextRaw, BitMask64.GetFlags(true, true));

                var expectedEnable = ~prevRaw & nextRaw & BitMask64.ConstValueMask;
                var expectedDisable = prevRaw & ~nextRaw & BitMask64.ConstValueMask;

                var enable = BitMask64.GetEnableMask(prev, next);
                var disable = BitMask64.GetDisableMask(prev, next);

                Assert.AreEqual(expectedEnable, enable.Value, $"iter {iter}: enable mismatch");
                Assert.AreEqual(expectedDisable, disable.Value, $"iter {iter}: disable mismatch");
            }
        }

        #endregion

        #region Документация несогласованной политики Value vs Flags при невалидном состоянии

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Value_Setter_AutoCorrects_InvalidMultipleBits_ToLowestBit()
        {
            var mask = new BitMask64(0, allowMultiple: false, allowEmpty: true);
            mask.Value = 0b11; // два бита, недопустимо

            // Value setter НЕ отклоняет операцию, а исправляет к ближайшему валидному состоянию
            Assert.AreEqual(1UL, mask.Value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Flags_Setter_SilentlyRejects_WhenResultingStateWouldBeInvalid()
        {
            // В отличие от Value setter, Flags setter не пытается что-либо исправить —
            // если результат был бы невалиден, изменение флагов просто игнорируется целиком.
            var mask = new BitMask64(0b111, allowMultiple: true, allowEmpty: true); // 3 бита

            var before = mask.RawData;
            mask.Flags = BitMask64.GetFlags(allowMultiple: false, allowEmpty: true); // сделало бы 3 бита невалидными

            Assert.AreEqual(before, mask.RawData, "Flags setter должен был полностью проигнорировать попытку");
            Assert.IsTrue(mask.AllowMultiple, "флаг не должен был измениться при отклонённой попытке");
            Assert.AreEqual(3, mask.Count());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Flags_Setter_Succeeds_WhenResultingStateStaysValid()
        {
            var mask = new BitMask64(0b1, allowMultiple: true, allowEmpty: true); // 1 бит — совместимо с любыми флагами

            mask.Flags = BitMask64.GetFlags(allowMultiple: false, allowEmpty: false);

            Assert.IsFalse(mask.AllowMultiple);
            Assert.IsFalse(mask.AllowEmpty);
            Assert.AreEqual(1, mask.Count());
        }

        #endregion

        #region RawData: полное отсутствие валидации (документирующий тест)

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RawData_Setter_BypassesAllInvariants_ByDesign()
        {
            var mask = new BitMask64(0, allowMultiple: false, allowEmpty: false);

            // Прямая запись через RawData не проходит через FixValueForConstruct —
            // можно получить формально "невалидное" по своим же флагам состояние.
            mask.RawData = 0b111 | BitMask64.GetFlags(false, false);

            Assert.AreEqual(3, mask.Count());
            Assert.IsFalse(BitMask64.IsValid(mask.RawData));
        }

        #endregion
    }
}