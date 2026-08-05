using BH.Shared.Extensions;
using NUnit.Framework;
using Unity.Collections;
using AssertionException = UnityEngine.Assertions.AssertionException;

namespace BH.Shared.Tests
{
    public class FixedStringExtensionsTests
    {
        // ==================== TruncateToFixedString ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TruncateToFixedString_NullString_ReturnsEmptyFixedString()
        {
            string s = null;
            var fs = s.TruncateToFixedString<FixedString32Bytes>();
            Assert.AreEqual(0, fs.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TruncateToFixedString_EmptyString_ReturnsEmptyFixedString()
        {
            var fs = string.Empty.TruncateToFixedString<FixedString32Bytes>();
            Assert.AreEqual(0, fs.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TruncateToFixedString_ShortString_RoundTripsExactly()
        {
            var fs = "Hello".TruncateToFixedString<FixedString32Bytes>();
            Assert.AreEqual("Hello", fs.ToString());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TruncateToFixedString_StringLongerThanCapacity_TruncatesWithoutThrowing()
        {
            var longString = new string('a', 200);

            FixedString32Bytes fs = default;
            Assert.DoesNotThrow(() => fs = longString.TruncateToFixedString<FixedString32Bytes>());

            Assert.Less(fs.Length, longString.Length);
            Assert.IsTrue(longString.StartsWith(fs.ToString()));
        }

        // ==================== FillBuffer ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FillBuffer_CopiesUtf16CharsAtGivenOffset()
        {
            var fs = new FixedString32Bytes("Hi");
            var buffer = new char[10];

            var length = fs.FillBuffer(buffer, 2);

            Assert.AreEqual('H', buffer[2]);
            Assert.AreEqual('i', buffer[3]);
            Assert.AreEqual(2, length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FillBuffer_BufferTooSmallForOffsetAndContent_Throws()
        {
            var fs = new FixedString32Bytes("Hello");
            var buffer = new char[3];

            Assert.Throws<AssertionException>(() => fs.FillBuffer(buffer, 0));
        }
    }
}
