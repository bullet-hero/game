using System;
using System.Linq;
using BH.Core.Utils;
using BH.SDK.Serialization.Serializers;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Dropdowns map through DropdownField.index, so the order of Choices IS the mapping: driven off
    // Enum.GetValues so a member appended without an entry fails here.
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
        // The invariant is the ORDER (every member indexed, 0..n-1, in enum order), not equality with the
        // enum's number, which stopped coinciding once a member was retired.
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
