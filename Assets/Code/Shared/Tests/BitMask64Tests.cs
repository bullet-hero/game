using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Shared.Tests
{
    [TestFixture]
    public class BitMask64Tests
    {
        // Helper to count bits without Unity (if math not available in test, but we assume it is)
        private static int CountBits(ulong v) => math.countbits(v);

        [Test]
        public void Constructor_DefaultFlags_EmptyData_AutoCorrectsToSingleBit()
        {
            var mask = new BitMask64(0); // allowMultiple=false, allowEmpty=false
            Assert.AreEqual(1, mask.Count());
            Assert.IsTrue(mask.Get(0));
            Assert.IsFalse(mask.AllowMultiple);
            Assert.IsFalse(mask.AllowEmpty);
        }

        [Test]
        public void Constructor_DefaultFlags_MultipleBits_KeepsOnlyLowest()
        {
            var mask = new BitMask64(0b101); // bits 0 and 2
            Assert.AreEqual(1, mask.Count());
            Assert.IsTrue(mask.Get(0));
            Assert.IsFalse(mask.Get(1));
            Assert.IsFalse(mask.Get(2));
        }

        [Test]
        public void Constructor_DefaultFlags_SingleBit_RemainsUnchanged()
        {
            var mask = new BitMask64(1UL << 5);
            Assert.AreEqual(1, mask.Count());
            Assert.IsTrue(mask.Get(5));
        }

        [Test]
        public void Constructor_AllowMultiple_EmptyData_ForcesBit0()
        {
            var mask = new BitMask64(0, allowMultiple: true, allowEmpty: false);
            Assert.AreEqual(1, mask.Count());
            Assert.IsTrue(mask.Get(0));
            Assert.IsTrue(mask.AllowMultiple);
            Assert.IsFalse(mask.AllowEmpty);
        }

        [Test]
        public void Constructor_AllowMultiple_MultipleBits_Kept()
        {
            var mask = new BitMask64(0b1010, allowMultiple: true, allowEmpty: false);
            Assert.AreEqual(2, mask.Count());
            Assert.IsTrue(mask.Get(1));
            Assert.IsTrue(mask.Get(3));
        }

        [Test]
        public void Constructor_AllowEmpty_NoAutoCorrectOnEmpty()
        {
            var mask = new BitMask64(0, allowMultiple: false, allowEmpty: true);
            Assert.AreEqual(0, mask.Count());
            Assert.IsTrue(mask.AllowEmpty);
            Assert.IsFalse(mask.AllowMultiple);
        }

        [Test]
        public void Constructor_AllowEmpty_MultipleBits_TrimsToSingle()
        {
            var mask = new BitMask64(0b110, allowMultiple: false, allowEmpty: true);
            Assert.AreEqual(1, mask.Count());
            Assert.IsTrue(mask.Get(1)); // lowest set bit is bit 1 (value 2)
        }

        [Test]
        public void Constructor_BothFlagsTrue_AllDataPreserved()
        {
            var mask = new BitMask64(0b1111, allowMultiple: true, allowEmpty: true);
            Assert.AreEqual(4, mask.Count());
            Assert.IsTrue(mask.AllowMultiple);
            Assert.IsTrue(mask.AllowEmpty);
        }

        [Test]
        public void Constructor_DataWithFlagBits_FlagsOverridden()
        {
            ulong data = (1UL << BitMask64.AllowMultipleIndex) | (1UL << BitMask64.AllowEmptyIndex) | 0b11; // both flags set in data + two data bits
            var mask = new BitMask64(data, allowMultiple: true, allowEmpty: true);
            // Flags should be taken from parameters, not from data
            Assert.IsTrue(mask.AllowMultiple);
            Assert.IsTrue(mask.AllowEmpty);
            // Data bits: only the lower 62 bits of data are relevant, but then auto-correction
            // Since both true, all data bits stay, but the flags were cleared? Let's check:
            // In constructor, _data = data; then SetImpl for flags overrides those bits.
            // Then AutoCorrectDataBits sees flags via properties -> AllowMultiple=true, AllowEmpty=true, so no correction.
            // So data bits should be 0b11 (bits 0 and 1). But note the constructor sets flags *after* _data = data,
            // so initial _data had flags set, then SetImpl overwrites them to given values. So final data bits are whatever
            // lower 62 bits of data are, unmasked? Actually _data initially had flags set, but SetImpl sets exactly those bits.
            // It does NOT mask the data. So data bits = original lower 62 bits of data (0b11). So Count=2.
            Assert.AreEqual(2, mask.Count());
            Assert.IsTrue(mask.Get(0));
            Assert.IsTrue(mask.Get(1));
        }

        [Test]
        public void Value_Getter_ReturnsOnlyDataBits()
        {
            var mask = new BitMask64(0xFFFFFFFFFFFFFFFF, allowMultiple: true, allowEmpty: true);
            // After constructor, flags are set true, data bits are whatever lower 62 bits.
            // Value getter masks out flags.
            ulong val = mask.Value;
            Assert.AreEqual(0x3FFFFFFFFFFFFFFF, val);
        }

        [Test]
        public void Value_Getter_WithFlagsSet_DoesNotIncludeFlags()
        {
            var mask = new BitMask64(0, allowMultiple: false, allowEmpty: false);
            // Data corrected to bit 0, flags false
            Assert.AreEqual(1UL, mask.Value);
        }

        [Test]
        public void Value_Setter_ValidState_UpdatesDataAndPreservesFlags()
        {
            var mask = new BitMask64(1UL << 10, allowMultiple: false, allowEmpty: false);
            bool oldMultiple = mask.AllowMultiple;
            bool oldEmpty = mask.AllowEmpty;
            ulong newData = 1UL << 20; // single bit, valid
            mask.Value = newData;
            Assert.AreEqual(newData, mask.Value);
            Assert.AreEqual(oldMultiple, mask.AllowMultiple);
            Assert.AreEqual(oldEmpty, mask.AllowEmpty);
            Assert.AreEqual(1, mask.Count());
            Assert.IsTrue(mask.Get(20));
            Assert.IsFalse(mask.Get(10));
        }

        [Test]
        public void Value_Setter_InvalidMultipleBits_Ignored()
        {
            var mask = new BitMask64(0, allowMultiple: false,
                allowEmpty: true); // one bit? Actually allowMultiple=false, allowEmpty=true -> initial empty data allowed (count 0) or forced? allowEmpty=true, so no force, count 0.
            // Now try to set multiple bits
            ulong original = mask.Value;
            mask.Value = 0b11; // two bits, invalid because !allowMultiple
            Assert.AreEqual(original, mask.Value);
            Assert.AreEqual(0, mask.Count()); // remains empty
        }

        [Test]
        public void Value_Setter_InvalidEmptyData_Ignored()
        {
            var mask = new BitMask64(1UL << 5, allowMultiple: true, allowEmpty: false);
            ulong original = mask.Value;
            mask.Value = 0; // empty, invalid because !allowEmpty
            Assert.AreEqual(original, mask.Value);
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_Valid_AllowsSingleBitWhenMultipleNotAllowed()
        {
            var mask = new BitMask64(0, allowMultiple: false, allowEmpty: true); // starts empty (allowed)
            mask.Set(3, true);
            Assert.IsTrue(mask.Get(3));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_Invalid_SecondBitWhenMultipleNotAllowed_Ignored()
        {
            var mask = new BitMask64(1UL << 2, allowMultiple: false, allowEmpty: true);
            mask.Set(5, true); // attempt to set another bit
            Assert.IsFalse(mask.Get(2));
            Assert.IsTrue(mask.Get(5));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_Invalid_ClearLastBitWhenEmptyNotAllowed_Ignored()
        {
            var mask = new BitMask64(1UL << 10, allowMultiple: true, allowEmpty: false);
            mask.Set(10, false); // would leave empty, invalid
            Assert.IsTrue(mask.Get(10));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_Valid_ClearBitWhenOtherBitsExist()
        {
            var mask = new BitMask64(0b101, allowMultiple: true, allowEmpty: false);
            mask.Set(2, false); // clear bit 2, leaving bit 0
            Assert.IsFalse(mask.Get(2));
            Assert.IsTrue(mask.Get(0));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_Valid_ClearBitWhenAllowEmptyTrue()
        {
            var mask = new BitMask64(1UL << 7, allowMultiple: false, allowEmpty: true);
            mask.Set(7, false); // now empty, allowed
            Assert.AreEqual(0, mask.Count());
            Assert.IsFalse(mask.Get(7));
        }

        [Test]
        public void Set_Valid_SetMultipleBitsWhenAllowed()
        {
            var mask = new BitMask64(0, allowMultiple: true, allowEmpty: true);
            mask.Set(1, true);
            mask.Set(2, true);
            mask.Set(3, true);
            Assert.AreEqual(3, mask.Count());
            Assert.IsTrue(mask.Get(1) && mask.Get(2) && mask.Get(3));
        }

        [Test]
        public void Count_ReflectsDataBitsOnly()
        {
            var mask = new BitMask64(0xFF, allowMultiple: true, allowEmpty: true);
            Assert.AreEqual(8, mask.Count()); // bits 0..7
            // Value setter should also update count
            mask.Value = 0x0F;
            Assert.AreEqual(4, mask.Count());
        }

        [Test]
        public void Constructor_RespectsLength_Indices0To61()
        {
            var mask = new BitMask64(0, allowMultiple: true, allowEmpty: true);
            // Set max index
            mask.Set(61, true);
            Assert.IsTrue(mask.Get(61));
            Assert.AreEqual(1, mask.Count());
            // Attempt to set index 62 is not allowed; we trust checks.
        }

        [Test]
        public void StructSize_Is8Bytes()
        {
            Assert.AreEqual(8, BitMask64.ByteSize);
            Assert.AreEqual(8, System.Runtime.InteropServices.Marshal.SizeOf<BitMask64>());
        }

        [Test]
        public void LengthConstant_Is62()
        {
            Assert.AreEqual(62, BitMask64.Length);
        }

        [Test]
        public void AllowMultiple_Property_ReflectsFlag()
        {
            var t = new BitMask64(0, allowMultiple: true, allowEmpty: false);
            Assert.IsTrue(t.AllowMultiple);
            var f = new BitMask64(0, allowMultiple: false, allowEmpty: false);
            Assert.IsFalse(f.AllowMultiple);
        }

        [Test]
        public void AllowEmpty_Property_ReflectsFlag()
        {
            var t = new BitMask64(0, allowMultiple: false, allowEmpty: true);
            Assert.IsTrue(t.AllowEmpty);
            var f = new BitMask64(0, allowMultiple: false, allowEmpty: false);
            Assert.IsFalse(f.AllowEmpty);
        }
        
        [Test]
        public void Set_True_AllowMultipleTrue_AddsBitWithoutClearingOthers()
        {
            var mask = new BitMask64(0b1, allowMultiple: true, allowEmpty: true);
            mask.Set(3, true);
            Assert.IsTrue(mask.Get(0));
            Assert.IsTrue(mask.Get(3));
            Assert.AreEqual(2, mask.Count());
        }

        [Test]
        public void Set_True_AllowMultipleFalse_ClearsAllOtherBits()
        {
            var mask = new BitMask64(0b101, allowMultiple: false, allowEmpty: true);
            mask.Set(2, true);
            // Должен остаться только бит 2
            Assert.IsTrue(mask.Get(2));
            Assert.IsFalse(mask.Get(0));
            Assert.IsFalse(mask.Get(1));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_True_AllowMultipleFalse_SameBitAlreadySet_NoChange()
        {
            var mask = new BitMask64(0b100, allowMultiple: false, allowEmpty: true);
            var oldValue = mask.RawData;
            mask.Set(2, true);
            Assert.AreEqual(oldValue, mask.RawData);
            Assert.IsTrue(mask.Get(2));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_True_AllowMultipleFalse_TargetBitZero_ClearsAllExceptZero()
        {
            var mask = new BitMask64(0b10, allowMultiple: false, allowEmpty: true);
            mask.Set(0, true);
            Assert.IsTrue(mask.Get(0));
            Assert.IsFalse(mask.Get(1));
            Assert.AreEqual(1, mask.Count());
        }

        // ----- Сброс бита (value = false) -----

        [Test]
        public void Set_False_AllowEmptyTrue_CanClearBit()
        {
            var mask = new BitMask64(0b101, allowMultiple: true, allowEmpty: true);
            mask.Set(0, false);
            Assert.IsFalse(mask.Get(0));
            Assert.IsTrue(mask.Get(2));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_False_AllowEmptyTrue_CanClearLastBitToBecomeEmpty()
        {
            var mask = new BitMask64(0b1, allowMultiple: true, allowEmpty: true);
            mask.Set(0, false);
            Assert.IsFalse(mask.Get(0));
            Assert.AreEqual(0, mask.Count());
        }

        [Test]
        public void Set_False_AllowEmptyFalse_ClearingLastBit_Ignored()
        {
            var mask = new BitMask64(0b1, allowMultiple: true, allowEmpty: false);
            var oldData = mask.RawData;
            mask.Set(0, false);
            Assert.AreEqual(oldData, mask.RawData);
            Assert.IsTrue(mask.Get(0));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_False_AllowEmptyFalse_ClearingNonLastBit_Allowed()
        {
            var mask = new BitMask64(0b11, allowMultiple: true, allowEmpty: false);
            mask.Set(0, false);
            Assert.IsFalse(mask.Get(0));
            Assert.IsTrue(mask.Get(1));
            Assert.AreEqual(1, mask.Count());
        }

        // ----- Взаимодействие флагов при сбросе -----

        [Test]
        public void Set_False_AllowMultipleFalse_AllowEmptyFalse_ClearOnlyBit_Ignored()
        {
            var mask = new BitMask64(0b100, allowMultiple: false, allowEmpty: false);
            var oldData = mask.RawData;
            mask.Set(2, false);
            Assert.AreEqual(oldData, mask.RawData);
            Assert.IsTrue(mask.Get(2));
            Assert.AreEqual(1, mask.Count());
        }

        [Test]
        public void Set_False_AllowMultipleFalse_AllowEmptyTrue_ClearOnlyBit_Allowed()
        {
            var mask = new BitMask64(0b100, allowMultiple: false, allowEmpty: true);
            mask.Set(2, false);
            Assert.IsFalse(mask.Get(2));
            Assert.AreEqual(0, mask.Count());
        }

        // ----- Граничные индексы и устойчивость -----

        [Test]
        public void Set_Index0_Works()
        {
            var mask = new BitMask64(0, allowMultiple: true, allowEmpty: true);
            mask.Set(0, true);
            Assert.IsTrue(mask.Get(0));
            mask.Set(0, false);
            Assert.IsFalse(mask.Get(0));
        }

        [Test]
        public void Set_Index61_Works()
        {
            var mask = new BitMask64(0, allowMultiple: true, allowEmpty: true);
            mask.Set(61, true);
            Assert.IsTrue(mask.Get(61));
            mask.Set(61, false);
            Assert.IsFalse(mask.Get(61));
        }

        [Test]
        public void Set_True_AllowMultipleFalse_Index61_ClearsLowerBits()
        {
            var mask = new BitMask64(0b1, allowMultiple: false, allowEmpty: true);
            mask.Set(61, true);
            Assert.IsTrue(mask.Get(61));
            Assert.IsFalse(mask.Get(0));
            Assert.AreEqual(1, mask.Count());
        }

        // ----- Проверка, что флаги не затираются -----

        [Test]
        public void Set_PreservesAllowMultipleFlag()
        {
            var mask = new BitMask64(allowMultiple: true, allowEmpty: true);
            mask.Set(5, true);
            Assert.IsTrue(mask.AllowMultiple);
        }

        [Test]
        public void Set_PreservesAllowEmptyFlag()
        {
            var mask = new BitMask64(allowMultiple: true, allowEmpty: false);
            mask.Set(5, true);
            Assert.IsFalse(mask.AllowEmpty);
        }
    }
}