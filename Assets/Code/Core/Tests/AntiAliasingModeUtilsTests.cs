using System;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Settings;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Same hazard as SerializationModeUtils, one step worse: the MSAA dropdown deliberately does not
    // offer MsaaType.None, so its index is NOT its enum value and nothing about a wrong mapping
    // looks wrong - picking x4 would just quietly set x2. These tests are what pins the two lists to
    // their round trip.
    public class AntiAliasingModeUtilsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TypeChoices_CoverEveryTypeExactlyOnce()
        {
            var declared = (AntiAliasingType[])Enum.GetValues(typeof(AntiAliasingType));

            Assert.AreEqual(declared.Length, AntiAliasingModeUtils.TypeChoices.Length);
            CollectionAssert.AllItemsAreUnique(AntiAliasingModeUtils.TypeChoices);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Type_RoundTripsThroughItsIndex()
        {
            foreach (AntiAliasingType type in Enum.GetValues(typeof(AntiAliasingType)))
            {
                var index = AntiAliasingModeUtils.TypeToIndex(type);
                Assert.AreEqual(type, AntiAliasingModeUtils.TypeFromIndex(index));
            }
        }

        // A dropdown with no selection reports -1, which every consumer here has to survive.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromIndex_OutOfRange_FallsBackInsteadOfThrowing()
        {
            Assert.AreEqual(AntiAliasingType.None, AntiAliasingModeUtils.TypeFromIndex(-1));
            Assert.AreEqual(AntiAliasingType.None, AntiAliasingModeUtils.TypeFromIndex(17));

            Assert.AreEqual(MsaaType.X2, AntiAliasingModeUtils.MsaaFromIndex(-1));
            Assert.AreEqual(MsaaType.X2, AntiAliasingModeUtils.MsaaFromIndex(17));
        }

        // Every rung the UI offers must survive the trip out and back; None is the one that cannot,
        // by design, and is covered on its own below.
        [TestCase(MsaaType.X2)]
        [TestCase(MsaaType.X4)]
        [TestCase(MsaaType.X8)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Msaa_RoundTripsThroughItsIndex(MsaaType type)
        {
            var index = AntiAliasingModeUtils.MsaaToIndex(type);
            Assert.AreEqual(type, AntiAliasingModeUtils.MsaaFromIndex(index));
        }

        // A hand-edited file can hold None. It has no rung of its own, so it displays as the default
        // x2 - and the point of the test is that this is a DISPLAY fallback: nothing here writes the
        // model, so the stored value stays None until the player picks something.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MsaaNone_DisplaysAsTheDefaultRung()
        {
            Assert.AreEqual(AntiAliasingModeUtils.MsaaToIndex(MsaaType.X2),
                AntiAliasingModeUtils.MsaaToIndex(MsaaType.None));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MsaaChoices_HoldEveryRungTheUIOffers()
        {
            var declared = (MsaaType[])Enum.GetValues(typeof(MsaaType));

            // Every rung but None.
            Assert.AreEqual(declared.Length - 1, AntiAliasingModeUtils.MsaaChoices.Length);
            CollectionAssert.AllItemsAreUnique(AntiAliasingModeUtils.MsaaChoices);
        }
    }
}
