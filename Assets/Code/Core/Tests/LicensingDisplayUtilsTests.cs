using BH.Core.Utils;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Values;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary>
    /// LicensingDisplayUtils: the strings both the editor and the level preview show for a license,
    /// a rating and a descriptor set.
    /// </summary>
    public class LicensingDisplayUtilsTests
    {
        // The conversion has no lookup table - it undoes the enum's own underscore flattening, so a
        // license added tomorrow has to read correctly with no other change.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TestTypicalNameRestoresPunctuation()
        {
            Assert.AreEqual("CC BY-NC 4.0", LicensingDisplayUtils.GetTypicalName(TypicalLicenseType.CC_BY_NC_4_0));
            Assert.AreEqual("CC BY-NC-ND 4.0", LicensingDisplayUtils.GetTypicalName(TypicalLicenseType.CC_BY_NC_ND_4_0));
            Assert.AreEqual("CC0 1.0", LicensingDisplayUtils.GetTypicalName(TypicalLicenseType.CC0_1_0));
            Assert.AreEqual("GPL 3.0", LicensingDisplayUtils.GetTypicalName(TypicalLicenseType.GPL_3_0));
            Assert.AreEqual("SIL OFL 1.1", LicensingDisplayUtils.GetTypicalName(TypicalLicenseType.SIL_OFL_1_1));
            Assert.AreEqual("Apache 2.0", LicensingDisplayUtils.GetTypicalName(TypicalLicenseType.Apache_2_0));
            Assert.AreEqual("MIT", LicensingDisplayUtils.GetTypicalName(TypicalLicenseType.MIT));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TestShortNameFallsBackForUnspecified()
        {
            Assert.AreEqual(LicensingDisplayUtils.UnknownLicense,
                LicensingDisplayUtils.GetShortName(new NoSpecifiedLicense()));
            Assert.AreEqual(LicensingDisplayUtils.UnknownLicense,
                LicensingDisplayUtils.GetShortName(null));
        }

        // Naming the platform changes nothing about the terms - there are none either way - but it
        // is the difference between a row a moderator can act on and one they have to open.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TestShortNameNamesTheUnlicensedSource()
        {
            Assert.AreEqual($"{LicensingDisplayUtils.UnknownLicense} (YouTube)",
                LicensingDisplayUtils.GetShortName(new NoSpecifiedLicense(NoLicenseSourceType.YouTube)));
            Assert.AreEqual($"{LicensingDisplayUtils.UnknownLicense} (SoundCloud)",
                LicensingDisplayUtils.GetShortName(new NoSpecifiedLicense(NoLicenseSourceType.SoundCloud)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TestCustomLicenseUsesItsOwnName()
        {
            var named = new CustomLicense { LicenseName = "My Studio EULA v2" };
            Assert.AreEqual("My Studio EULA v2", LicensingDisplayUtils.GetShortName(named));
            Assert.AreEqual("Custom license", LicensingDisplayUtils.GetShortName(new CustomLicense()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TestAgeRatingLabel()
        {
            Assert.AreEqual("Not rated", LicensingDisplayUtils.GetAgeRatingLabel(AgeRating.Unrated));
            Assert.AreEqual("12+", LicensingDisplayUtils.GetAgeRatingLabel(AgeRating.Age12));
            Assert.AreEqual("3+", LicensingDisplayUtils.GetAgeRatingLabel(AgeRating.Everyone));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TestDescriptorsSummary()
        {
            Assert.AreEqual(string.Empty, LicensingDisplayUtils.GetDescriptorsSummary(ContentDescriptor.None));
            Assert.AreEqual("Violence, Flashing Lights", LicensingDisplayUtils.GetDescriptorsSummary(
                ContentDescriptor.Violence | ContentDescriptor.FlashingLights));
        }
    }
}
