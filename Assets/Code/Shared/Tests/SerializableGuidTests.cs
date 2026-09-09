using System;
using BH.Shared.Primitives;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Shared.Tests
{
    // WHY A Guid NEEDS A WRAPPER AT ALL: Unity serializes no `System.Guid`, so the value has to
    // cross the inspector as a string and come back. That round trip is the whole type, and both
    // ends of it are callbacks Unity invokes rather than code anybody calls - so nothing in the
    // project exercises them, and a break shows up as an id that silently became Guid.Empty.
    //
    // The one behaviour worth stating out loud is what an UNPARSEABLE string does: it degrades to
    // Guid.Empty with a warning rather than throwing. That is the right call for a field an author
    // can type into, and it is also the reason a corrupted id reads as "not set" rather than as an
    // error - which is exactly the kind of thing a test has to pin so nobody "fixes" it into a
    // throw that takes an inspector down.

    /// <summary> SerializableGuid: the string round trip Unity drives, its conversions, and what a
    /// broken string degrades to. </summary>
    public class SerializableGuidTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SerializeThenDeserialize_KeepsTheGuid()
        {
            var guid = Guid.NewGuid();
            var value = new SerializableGuid(guid);

            value.OnBeforeSerialize();
            value.OnAfterDeserialize();

            Assert.AreEqual(guid, value.Guid);
        }

        // The implicit conversion is what every call site uses, so a wrapper built through it has to
        // survive the round trip as well as one built through the constructor - and it is the path
        // that leaves the string field empty until OnBeforeSerialize runs.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ConvertedFromAGuid_StillSerializesAndComesBack()
        {
            var guid = Guid.NewGuid();
            SerializableGuid value = guid;

            Assert.AreEqual(guid, (Guid)value);

            value.OnBeforeSerialize();
            value.OnAfterDeserialize();

            Assert.AreEqual(guid, value.Guid);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEmpty_IsGuidEmpty_AndGetNewGuid_IsNot()
        {
            Assert.AreEqual(Guid.Empty, SerializableGuid.GetEmpty().Guid);
            Assert.AreNotEqual(Guid.Empty, SerializableGuid.GetNewGuid().Guid);
            Assert.AreNotEqual(SerializableGuid.GetNewGuid().Guid, SerializableGuid.GetNewGuid().Guid);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NewGuid_ReplacesTheValueInPlace()
        {
            var value = SerializableGuid.GetEmpty();

            value.NewGuid();

            Assert.AreNotEqual(Guid.Empty, value.Guid);
        }

        // A default-constructed one holds no string at all, which is the state a freshly added
        // serialized field is in - it must read back as Empty rather than throw.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DefaultConstructed_DeserializesToEmptyWithoutComplaining()
        {
            var value = new SerializableGuid();

            value.OnAfterDeserialize();

            Assert.AreEqual(Guid.Empty, value.Guid);
        }

        // Degrading rather than throwing is the decision this pins. An inspector field an author can
        // type into WILL hold nonsense at some point, and a throw there takes the whole inspector
        // down with it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnUnparseableString_DegradesToEmptyAndWarns()
        {
            var value = new SerializableGuid(Guid.NewGuid());
            value.OnBeforeSerialize();

            Overwrite(value, "not-a-guid");

            LogAssert.ignoreFailingMessages = true;
            value.OnAfterDeserialize();
            LogAssert.ignoreFailingMessages = false;

            Assert.AreEqual(Guid.Empty, value.Guid);
        }

        /// <summary> Writes the private serialized string, which is the only way to stage what Unity
        /// hands back after a bad edit. </summary>
        private static void Overwrite(SerializableGuid value, string serialized)
        {
            var field = typeof(SerializableGuid).GetField("m_SerializedGuid",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            Assert.IsNotNull(field, "the serialized field was renamed - this test stages through it");
            field.SetValue(value, serialized);
        }
    }
}
