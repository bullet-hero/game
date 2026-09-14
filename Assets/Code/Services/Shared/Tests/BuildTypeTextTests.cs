using BH.Services.Shared.Build;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // THE TAIL OF THE VERSION LINE IS READ THE SAME WAY ITS NUMBERS ARE - by position, once the
    // three words stop being obviously distinguishable. `Windows, Steam, Release` and
    // `Steam, Windows, Release` both look plausible to someone reading a report, so the order is
    // what is pinned here, along with the deliberate absence of translation: these are enum members
    // and a variant name, not UI copy.

    /// <summary> That a build names itself platform, channel, variant, in that order. </summary>
    public class BuildTypeTextTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Of_NamesThePlatformThenTheChannelThenTheVariant()
        {
            Assert.AreEqual("Windows, Steam, Release",
                BuildTypeText.Of(GamePlatform.Windows, GameDistributionChannel.Steam, false));
            Assert.AreEqual("Android, RuStore, Debug",
                BuildTypeText.Of(GamePlatform.Android, GameDistributionChannel.RuStore, true));
        }

        // The two zeroes of the two enums, which is what an unconfigured build reports - and it has
        // to report SOMETHING rather than an empty tail, since "this build knows neither" is itself
        // the answer a report needs.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Of_NamesTheUnconfiguredBuildToo()
        {
            Assert.AreEqual("Undefined, Independent, Release",
                BuildTypeText.Of(GamePlatform.Undefined, GameDistributionChannel.Independent, false));
        }
    }
}
