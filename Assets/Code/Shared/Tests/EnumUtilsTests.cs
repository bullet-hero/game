using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    public class EnumUtilsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Contains_AllBitsOfBPresentInA_ReturnsTrue()
        {
            Assert.IsTrue(EnumUtils.Contains(0b111, 0b101));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Contains_MissingBit_ReturnsFalse()
        {
            Assert.IsFalse(EnumUtils.Contains(0b100, 0b101));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Contains_ZeroFlags_AlwaysContained()
        {
            Assert.IsTrue(EnumUtils.Contains(0b100, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Equals_SameValue_ReturnsTrue()
        {
            Assert.IsTrue(EnumUtils.Equals(5, 5));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Equals_DifferentValue_ReturnsFalse()
        {
            Assert.IsFalse(EnumUtils.Equals(5, 6));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Add_SetsBitsFromB()
        {
            Assert.AreEqual(0b111, EnumUtils.Add(0b101, 0b010));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Add_AlreadySetBits_StaysUnchanged()
        {
            Assert.AreEqual(0b101, EnumUtils.Add(0b101, 0b001));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Remove_ClearsBitsFromB()
        {
            Assert.AreEqual(0b100, EnumUtils.Remove(0b101, 0b001));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Remove_BitsNotSet_StaysUnchanged()
        {
            Assert.AreEqual(0b101, EnumUtils.Remove(0b101, 0b010));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void And_ReturnsIntersection()
        {
            Assert.AreEqual(0b100, EnumUtils.And(0b110, 0b101));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Or_ReturnsUnion()
        {
            Assert.AreEqual(0b111, EnumUtils.Or(0b110, 0b101));
        }
    }
}
