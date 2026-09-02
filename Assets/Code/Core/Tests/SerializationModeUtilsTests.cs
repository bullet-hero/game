using System;
using System.Linq;
using BH.Core.Utils;
using BH.SDK.Serialization.Serializers;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Every serialization-mode dropdown in the project maps through DropdownField.index, so the order
    // of Choices IS the mapping - a member appended to SerializationType without a matching entry
    // here, or an entry written in the wrong order, silently makes one mode select another. That is
    // what these tests exist to catch, which is why they are driven off Enum.GetValues rather than
    // restating the members.
    public class SerializationModeUtilsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Choices_CoverEveryModeExactlyOnce()
        {
            var declared = (SerializationType[])Enum.GetValues(typeof(SerializationType));

            Assert.AreEqual(declared.Length, SerializationModeUtils.Choices.Length);
            CollectionAssert.AllItemsAreUnique(SerializationModeUtils.Choices);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        // The invariant is the ORDER, not equality with the enum's number - those coincided only
        // while the members happened to be 0, 1, 2, and stopped the day one was retired rather than
        // reused. What a dropdown needs is that every member has an index, that the indices cover
        // 0..n-1, and that they follow the enum's own order, which is what a .uxml choices list has
        // to repeat.
        public void ToIndex_CoversEveryMemberInTheEnumsOrder()
        {
            var indices = Enum.GetValues(typeof(SerializationType))
                .Cast<SerializationType>()
                .OrderBy(type => (int)type)
                .Select(SerializationModeUtils.ToIndex)
                .ToArray();

            CollectionAssert.AreEqual(Enumerable.Range(0, indices.Length), indices);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromIndex_IsTheInverseOfToIndex()
        {
            foreach (SerializationType type in Enum.GetValues(typeof(SerializationType)))
                Assert.AreEqual(type, SerializationModeUtils.FromIndex(SerializationModeUtils.ToIndex(type)));
        }

        // A dropdown with nothing selected reports -1, and the default format is the right answer for
        // it - throwing there would take down a settings screen over an empty control.
        [TestCase(-1)]
        [TestCase(99)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromIndex_FallsBackToJsonOutsideTheRange(int index)
        {
            Assert.AreEqual(SerializationType.Json, SerializationModeUtils.FromIndex(index));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetDisplayName_AnswersForEveryMode()
        {
            foreach (SerializationType type in Enum.GetValues(typeof(SerializationType)))
                Assert.IsFalse(string.IsNullOrEmpty(SerializationModeUtils.GetDisplayName(type)));
        }
    }
}
