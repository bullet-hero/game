using BH.SDK.Models.Primitives.Resources;
using BH.Services.Shared.Audio;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // THE TWO WAYS A ROLE GOES QUIET ARE DIFFERENT STATES AND BOTH ARE LEGAL: no clip at all
    // (Hover), and a clip at zero (a role dialled out of the mix). `IsAudible` is what every caller
    // asks instead of testing either half, so it has to answer both.

    /// <summary> One role's clip-and-level pair. </summary>
    public class UiSoundEntryTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnOrdinaryEntry_IsAudible()
        {
            var entry = new UiSoundEntry(7, 1f);

            Assert.IsTrue(entry.IsAudible);
            Assert.AreEqual(7, entry.Id.value);
            Assert.AreEqual(1f, entry.Gain);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Silent_HasNoClipAndNoLevel()
        {
            var entry = UiSoundEntry.Silent;

            Assert.IsFalse(entry.IsAudible);
            Assert.AreEqual(AudioResourceId.NullValue, entry.Id.value);
            Assert.AreEqual(0f, entry.Gain);
        }

        // A real clip dialled to zero is inaudible too - the caller must not have to test the id
        // and the level separately.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AClipAtZero_IsNotAudible()
        {
            Assert.IsFalse(new UiSoundEntry(7, 0f).IsAudible);
        }

        [TestCase(-1f, 0f)]
        [TestCase(0f, 0f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(1f, 1f)]
        [TestCase(2f, 1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheGain_IsClampedOnConstruction(float given, float expected)
        {
            Assert.AreEqual(expected, new UiSoundEntry(7, given).Gain);
        }
    }
}
