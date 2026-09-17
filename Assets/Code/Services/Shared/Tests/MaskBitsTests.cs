using System;
using BH.Services.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    /// <summary>
    /// MaskBits - the testable half of the shared mask editor. A Toggle on no panel dispatches no
    /// ChangeEvent, so the element that drives real controls is out of reach in EditMode; splitting
    /// the arithmetic and the spelling out is what leaves anything here to cover at all.
    /// </summary>
    public class MaskBitsTests
    {
        [Flags]
        public enum SmallMask : byte
        {
            None = 0,
            First = 1 << 0,
            Second = 1 << 1,
            Third = 1 << 2,

            Every = First | Second | Third,
        }

        [Flags]
        public enum WideMask : ushort
        {
            None = 0,
            A = 1 << 0,
            B = 1 << 5,
            C = 1 << 12,
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HasReadsOneBit()
        {
            Assert.IsTrue(MaskBits.Has(SmallMask.First | SmallMask.Third, SmallMask.Third));
            Assert.IsFalse(MaskBits.Has(SmallMask.First | SmallMask.Third, SmallMask.Second));
        }

        // The underlying type is whatever the enum needed, and Enum.ToObject is the one conversion
        // that answers all of them - which is the reason to test a ushort-backed one at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AddAndRemoveRoundTripOnBothUnderlyingTypes()
        {
            Assert.AreEqual(SmallMask.First | SmallMask.Second,
                MaskBits.Add(SmallMask.First, SmallMask.Second));
            Assert.AreEqual(SmallMask.First,
                MaskBits.Remove(SmallMask.First | SmallMask.Second, SmallMask.Second));

            Assert.AreEqual(WideMask.A | WideMask.C, MaskBits.Add(WideMask.A, WideMask.C));
            Assert.AreEqual(WideMask.A, MaskBits.Remove(WideMask.A | WideMask.C, WideMask.C));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RemovingABitThatIsNotThereChangesNothing()
            => Assert.AreEqual(SmallMask.First, MaskBits.Remove(SmallMask.First, SmallMask.Second));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsSingleBitRefusesNoneAndAggregates()
        {
            Assert.IsTrue(MaskBits.IsSingleBit(SmallMask.First));
            Assert.IsTrue(MaskBits.IsSingleBit(SmallMask.Third));
            Assert.IsFalse(MaskBits.IsSingleBit(SmallMask.None));
            Assert.IsFalse(MaskBits.IsSingleBit(SmallMask.Every));
        }

        // ONE DIGIT PER DECLARED SINGLE BIT, in declaration order. A byte-backed enum with three
        // members must not print five trailing zeroes nothing can ever set, and the aggregate must
        // not earn a column of its own.
        [TestCase(SmallMask.None, "000")]
        [TestCase(SmallMask.First, "100")]
        [TestCase(SmallMask.Second, "010")]
        [TestCase(SmallMask.Every, "111")]
        [TestCase(SmallMask.First | SmallMask.Third, "101")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatPrintsOneDigitPerDeclaredBit(SmallMask mask, string expected)
            => Assert.AreEqual(expected, MaskBits.Format(mask));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatIgnoresTheGapsInASparseMask()
            => Assert.AreEqual("101", MaskBits.Format(WideMask.A | WideMask.C));

        [TestCase("KeyboardMouse", "Keyboard Mouse")]
        [TestCase("Space", "Space")]
        [TestCase("RightShoulder", "Right Shoulder")]
        [TestCase("", "")]
        [TestCase(null, null)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HumanizeSplitsOnTheCaseChange(string value, string expected)
            => Assert.AreEqual(expected, MaskBits.Humanize(value));
    }
}
